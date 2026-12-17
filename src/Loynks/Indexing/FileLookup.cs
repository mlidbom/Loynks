using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups files by their last path component. Adding or removing a path changes just one group.</summary>
sealed class FileLookup
{
   readonly ImmutableDictionary<string, Destination[]> _groups;

   public FileLookup(IEnumerable<string> paths) =>
      _groups = paths.GroupBy(it => Path.GetFileName(it), StringComparer.OrdinalIgnoreCase)
         .ToImmutableDictionary(it => it.Key, it => it.Select(DestinationOf).ToArray(), StringComparer.OrdinalIgnoreCase);

   FileLookup(ImmutableDictionary<string, Destination[]> groups) => _groups = groups;

   public IEnumerable<Destination> this[string filename] => _groups.GetValueOrDefault(filename, []);

   public FileLookup Adding(string path)
   {
      var filename = Path.GetFileName(path);
      return new FileLookup(_groups.SetItem(filename, [.. this[filename], DestinationOf(path)]));
   }

   public FileLookup Removing(string path)
   {
      var filename = Path.GetFileName(path);
      var remaining = this[filename].Where(it => it.FilePath != path).ToArray();
      return new FileLookup(remaining.Length == 0 ? _groups.Remove(filename) : _groups.SetItem(filename, remaining));
   }

   static Destination DestinationOf(string path) => new(new LinkKind.File(), path, null, null);
}
