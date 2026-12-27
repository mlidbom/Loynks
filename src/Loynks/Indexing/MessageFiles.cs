namespace Loynks.Indexing;

/// <summary>
/// A bare filename can refer to a sibling of a full path anywhere in this message. Collect both
/// before matching so their order is irrelevant. No folder is listed or shared with another message.
/// </summary>
sealed class MessageFiles(ILinkSource source, PathVariables variables)
{
   static readonly char[] InvalidFilenameCharacters = Path.GetInvalidFileNameChars();
   readonly ILinkSource _source = source;
   readonly PathVariables _variables = variables;
   readonly HashSet<string> _mentions = new(StringComparer.Ordinal);
   readonly HashSet<string> _unmatched = new(StringComparer.Ordinal);

   public void Consider(string reference, bool hasMatch)
   {
      if (reference.Length == 0) return;
      if (Path.IsPathFullyQualified(reference) || reference[0] is '$' or '%' or '/' or '~' ||
          reference.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
         _mentions.Add(reference);
      else if (!hasMatch && reference.Contains('.', StringComparison.Ordinal) &&
               !reference.AsSpan().ContainsAny('/', '\\'))
         _unmatched.Add(reference);
   }

   public Dictionary<string, ILink>? Find(IndexedSources snapshot, CancellationToken cancellationToken)
   {
      if (_mentions.Count == 0 || _unmatched.Count == 0) return null;
      var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var possible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var explicitFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (var mention in _mentions)
      {
         cancellationToken.ThrowIfCancellationRequested();
         PositionSuffix.Read(mention, out var path);
         var expansion = _variables.Expand(path) ?? new PathVariables.Expansion([path]);
         foreach (var full in expansion.Paths)
         {
            if (!Path.IsPathFullyQualified(full) || full is ['/' or '\\', '/' or '\\', ..] || full.Contains('\0', StringComparison.Ordinal)) continue;
            var parent = Path.GetDirectoryName(full);
            if (snapshot.FilesMatching(full, null, _source.ExternalFiles).Any())
            {
               explicitFiles.Add(Path.GetFullPath(full));
               if (parent != null) folders.Add(parent);
               if (expansion.Resolution == VariableResolution.FirstExisting) break;
            }
            // What may be prose after a path names no folder until the file is found. Otherwise every filename in a long
            // message would be checked in each of the folders that its prose seems to name.
            else if (!PathGaps.MayEndPathIn(path))
            {
               // A directory mention is confirmed by the exact child itself. If the file
               // check is still pending, queue its possible sibling now for the same catch-up.
               folders.Add(full);
               if (parent != null) possible.Add(parent);
            }
         }
      }

      //performance: Checks every unmatched filename in every folder. 400 full paths whose files are missing, or not checked yet,
      //             beside 400 unmatched filenames cost 160,000 disk checks: 4 to 14 s in the background, measured 2026-12-27.
      possible.ExceptWith(folders);
      Dictionary<string, ILink>? found = null;
      foreach (var reference in _unmatched)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var position = PositionSuffix.Read(reference, out var filename);
         var extension = Path.GetExtension(filename);
         if (extension.Length is < 2 or > 11 || filename.IndexOfAny(InvalidFilenameCharacters) >= 0 ||
             extension.Skip(1).Any(it => !char.IsAsciiLetterOrDigit(it))) continue;

         foreach (var parent in possible)
         {
            cancellationToken.ThrowIfCancellationRequested();
            _source.ExternalFiles?.Lookup(Path.GetFullPath(Path.Combine(parent, filename)));
         }
         var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
         var any = false;
         foreach (var folder in folders)
         {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.GetFullPath(Path.Combine(folder, filename));
            // A full path does not make that very file searchable by its bare filename.
            if (explicitFiles.Contains(path)) continue;
            if (paths.Add(path)) any |= snapshot.FilesMatching(path, null, _source.ExternalFiles).Any();
         }
         if (any)
            (found ??= new(StringComparer.Ordinal)).Add(reference, new Sibling(_source, reference, paths.ToArray(), position));
      }
      return found;
   }

   internal sealed class Sibling(ILinkSource source, string text, string[] paths, FilePosition? position) : ILink
   {
      readonly ILinkSource _source = source;
      readonly string[] _paths = paths;
      readonly FilePosition? _position = position;
      public string Text { get; } = text;
      public IReadOnlyList<LinkKind> Kinds { get; } = [new LinkKind.File()];

      public IReadOnlyList<Destination> Resolve() => Resolve(_source.Current);

      internal IReadOnlyList<Destination> Resolve(IndexedSources snapshot)
      {
         return _paths.SelectMany(path => snapshot.FilesMatching(path, null, _source.ExternalFiles))
                      .Select(it => it with { Position = _position }).ToArray();
      }
   }
}
