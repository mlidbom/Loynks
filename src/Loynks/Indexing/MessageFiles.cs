namespace Loynks.Indexing;

/// <summary>
/// A bare filename can refer to a sibling of a full path anywhere in this message. Collect both
/// before matching so their order is irrelevant. No folder is listed or shared with another message.
/// </summary>
sealed class MessageFiles(ILinkSource source, PathVariables variables)
{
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
      var filenames = _unmatched.Select(BareFilename.Read).OfType<BareFilename>().ToArray();
      if (filenames.Length == 0) return null;

      var folders = FindFolders(snapshot, cancellationToken);
      var files = folders.FindFiles(filenames.Select(it => it.Filename).ToHashSet(StringComparer.OrdinalIgnoreCase), snapshot, cancellationToken);
      return files.Count == 0
         ? null
         : filenames.Where(it => files.Contains(it.Filename))
                    .ToDictionary(it => it.Reference, ILink (it) => new Sibling(_source, folders, it), StringComparer.Ordinal);
   }

   MentionedFolders FindFolders(IndexedSources snapshot, CancellationToken cancellationToken)
   {
      var paths = new List<(string Spelling, string Path, bool IsFile)>();
      foreach (var mention in _mentions)
      {
         cancellationToken.ThrowIfCancellationRequested();
         PositionSuffix.Read(mention, out var spelling);
         var expansion = _variables.Expand(spelling) ?? new PathVariables.Expansion([spelling]);
         foreach (var full in expansion.Paths)
         {
            if (!Path.IsPathFullyQualified(full) || full is ['/' or '\\', '/' or '\\', ..] || full.Contains('\0', StringComparison.Ordinal)) continue;
            var isFile = snapshot.FilesMatching(full, null, _source.ExternalFiles).Any();
            paths.Add((spelling, Path.GetFullPath(full), isFile));
            if (isFile && expansion.Resolution == VariableResolution.FirstExisting) break;
         }
      }

      var folders = new MentionedFolders(_source);
      var files = paths.Where(it => it.IsFile).Select(it => it.Spelling).ToHashSet(StringComparer.Ordinal);
      foreach (var (spelling, path, isFile) in paths)
      {
         if (isFile) folders.AddFile(path);
         // What follows a file's path is prose, not the rest of a folder's name.
         else if (!PathGaps.ExtendsAny(files, spelling)) folders.AddUnmatched(path);
      }
      return folders;
   }

   /// <summary>A reference to a file by its name without the folder, with or without a position in the file.</summary>
   internal sealed class BareFilename
   {
      static readonly char[] InvalidCharacters = Path.GetInvalidFileNameChars();

      BareFilename(string reference, string filename, FilePosition? position)
      {
         Reference = reference;
         Filename = filename;
         Position = position;
      }

      /// <summary>Null when <paramref name="reference"/> can't be a filename with a usual extension.</summary>
      public static BareFilename? Read(string reference)
      {
         var position = PositionSuffix.Read(reference, out var filename);
         return HasUsualExtension(filename) && filename.IndexOfAny(InvalidCharacters) < 0 ? new(reference, filename, position) : null;
      }

      public string Reference { get; }
      public string Filename { get; }
      public FilePosition? Position { get; }

      static bool HasUsualExtension(string filename) =>
         Path.GetExtension(filename) is { Length: >= 2 and <= 11 } extension && extension.Skip(1).All(char.IsAsciiLetterOrDigit);
   }

   internal sealed class Sibling(ILinkSource source, MentionedFolders folders, BareFilename filename) : ILink
   {
      readonly ILinkSource _source = source;
      readonly MentionedFolders _folders = folders;
      readonly BareFilename _filename = filename;
      public string Text { get; } = filename.Reference;
      public IReadOnlyList<LinkKind> Kinds { get; } = [new LinkKind.File()];

      public IReadOnlyList<Destination> Resolve() => Resolve(_source.Current);

      internal IReadOnlyList<Destination> Resolve(IndexedSources snapshot) =>
         _folders.FindFiles([_filename.Filename], snapshot, CancellationToken.None)[_filename.Filename]
                 .Select(it => it with { Position = _filename.Position }).ToArray();
   }
}
