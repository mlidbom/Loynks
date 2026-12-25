using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups files by their last path component. Adding or removing a path changes just one group.</summary>
sealed class FileLookup
{
   readonly ImmutableDictionary<string, Destination[]> _groups;
   readonly ImmutableDictionary<string, int> _beforeSpaces;

   public FileLookup(IEnumerable<string> paths)
   {
      _groups = paths.GroupBy(it => Path.GetFileName(it), StringComparer.OrdinalIgnoreCase)
         .ToImmutableDictionary(it => it.Key, it => it.Select(DestinationOf).ToArray(), StringComparer.OrdinalIgnoreCase);
      _beforeSpaces = paths.SelectMany(Prefixes).CountBy(it => it, StringComparer.OrdinalIgnoreCase)
         .ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);
   }

   FileLookup(ImmutableDictionary<string, Destination[]> groups, ImmutableDictionary<string, int> beforeSpaces)
   {
      _groups = groups;
      _beforeSpaces = beforeSpaces;
   }

   // Only try joining words where a file or folder component can continue past a space.
   public bool CanContinue(string component) => _beforeSpaces.ContainsKey(component);

   static IEnumerable<string> Prefixes(string path)
   {
      for (var space = path.IndexOf(' ', StringComparison.Ordinal); space >= 0; space = path.IndexOf(' ', space + 1, StringComparison.Ordinal))
         yield return Path.GetFileName(path[..space]);
   }

   ImmutableDictionary<string, int> AdjustPrefixes(string path, int adjustment)
   {
      var counts = _beforeSpaces;
      foreach (var prefix in Prefixes(path))
      {
         var count = counts.GetValueOrDefault(prefix) + adjustment;
         counts = count == 0 ? counts.Remove(prefix) : counts.SetItem(prefix, count);
      }
      return counts;
   }

   public IEnumerable<Destination> this[string filename] => _groups.GetValueOrDefault(filename, []);

   public IEnumerable<Destination> Where(Func<string, bool> includesFilename) =>
      _groups.Where(it => includesFilename(it.Key)).SelectMany(it => it.Value);

   public IEnumerable<string> SpellingsOf(string path) =>
      this[Path.GetFileName(path)].Select(it => it.FilePath).Where(it => it.Equals(path, StringComparison.OrdinalIgnoreCase));

   /// <summary>Only a path rooted explicitly or containing a dot segment is anchored to a single location.</summary>
   public IEnumerable<Destination> MatchingPath(string reference, SearchScope? scope, ExternalFiles? externalFiles)
   {
      if (reference is ['/' or '\\', '/' or '\\', ..] || reference.Contains('\0', StringComparison.Ordinal)) yield break;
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
      return new FileLookup(_groups.SetItem(filename, [.. this[filename], DestinationOf(path)]), AdjustPrefixes(path, 1));
   }

   public FileLookup Removing(string path)
   {
      var filename = Path.GetFileName(path);
      var remaining = this[filename].Where(it => it.FilePath != path).ToArray();
      return new FileLookup(remaining.Length == 0 ? _groups.Remove(filename) : _groups.SetItem(filename, remaining),
                            AdjustPrefixes(path, -1));
   }

   static Destination DestinationOf(string path) => new(new LinkKind.File(), path, null, null);
}
