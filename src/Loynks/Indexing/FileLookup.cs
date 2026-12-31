using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups files by their last path component. Adding or removing a path changes just one group.</summary>
sealed class FileLookup
{
   /// <summary>One instance for all files. One for each would take 15 MB for 670,000 files.</summary>
   static readonly LinkKind FileKind = new LinkKind.File();

   readonly ImmutableDictionary<string, Destination[]> _groups;
   readonly NamesBeforeGaps _namesBeforeGaps;

   public FileLookup(IEnumerable<string> paths)
   {
      _groups = paths.GroupBy(it => Path.GetFileName(it), StringComparer.OrdinalIgnoreCase)
         .ToImmutableDictionary(it => it.Key, it => it.Select(DestinationOf).ToArray(), StringComparer.OrdinalIgnoreCase);
      _namesBeforeGaps = new NamesBeforeGaps(paths);
   }

   FileLookup(ImmutableDictionary<string, Destination[]> groups, NamesBeforeGaps namesBeforeGaps)
   {
      _groups = groups;
      _namesBeforeGaps = namesBeforeGaps;
   }

   /// <summary>Whether a file or folder has <paramref name="component"/> before a gap in its name. See <see cref="PathGaps"/>.</summary>
   public bool CanContinue(string component) => _namesBeforeGaps.Contains(component);

   public IEnumerable<Destination> this[string filename] => _groups.GetValueOrDefault(filename, []);

   public IEnumerable<IReadOnlyList<Destination>> ByFilename => _groups.Values;

   public IEnumerable<string> SpellingsOf(string path) =>
      this[Path.GetFileName(path)].Select(it => it.FilePath).Where(it => it.Equals(path, StringComparison.OrdinalIgnoreCase));

   /// <summary>Only a path rooted explicitly or containing a dot segment is anchored to a single location.</summary>
   public IEnumerable<Destination> MatchingPath(string reference, SearchScope? scope, ExternalFiles? externalFiles)
   {
      if (!FilePathCandidate.IsValid(reference)) yield break;
      var files = this[Path.GetFileName(reference)];
      var relative = reference.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
      if (scope is { } search && !Path.IsPathRooted(relative) && !relative.Split(Path.DirectorySeparatorChar).Any(part => part is "." or ".."))
      {
         var suffix = Path.DirectorySeparatorChar + relative;
         foreach (var file in files)
            if (file.FilePath.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && search.Contains(file.FilePath))
               yield return file;
         yield break;
      }

      var absolute = Path.IsPathFullyQualified(reference);
      string path;
      if (absolute) path = Path.GetFullPath(reference);
      else
      {
         if (scope is not { } anchored) yield break;
         path = Path.GetFullPath(reference, anchored.Directory);
         if (!anchored.IsLocal(path) || !anchored.Contains(path)) yield break;
      }
      var found = false;
      foreach (var file in files)
      {
         if (!string.Equals(file.FilePath, path, StringComparison.OrdinalIgnoreCase)) continue;
         found = true;
         yield return file;
      }
      if (!found && absolute && externalFiles?.Lookup(path) is { } external) yield return external;
   }

   public FileLookup Adding(string path)
   {
      var filename = Path.GetFileName(path);
      return new FileLookup(_groups.SetItem(filename, [.. this[filename], DestinationOf(path)]), _namesBeforeGaps.Adding(path));
   }

   public FileLookup Removing(string path)
   {
      var filename = Path.GetFileName(path);
      var remaining = this[filename].Where(it => it.FilePath != path).ToArray();
      return new FileLookup(remaining.Length == 0 ? _groups.Remove(filename) : _groups.SetItem(filename, remaining),
                            _namesBeforeGaps.Removing(path));
   }

   static Destination DestinationOf(string path) => new(FileKind, path, null, null);
}
