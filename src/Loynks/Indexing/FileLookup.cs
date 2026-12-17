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
