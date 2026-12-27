using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>The names that the indexed paths have before their <see cref="PathGaps"/>, with how many times each occurs.</summary>
sealed class NamesBeforeGaps
{
   readonly ImmutableDictionary<string, int> _counts;

   public NamesBeforeGaps(IEnumerable<string> paths) =>
      _counts = paths.SelectMany(PathGaps.NamesBeforeGapsIn).CountBy(it => it, StringComparer.OrdinalIgnoreCase)
         .ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);

   NamesBeforeGaps(ImmutableDictionary<string, int> counts) => _counts = counts;

   public bool Contains(string name) => _counts.ContainsKey(name);

   public NamesBeforeGaps Adding(string path) => Adjusting(path, 1);

   public NamesBeforeGaps Removing(string path) => Adjusting(path, -1);

   NamesBeforeGaps Adjusting(string path, int adjustment)
   {
      var counts = _counts;
      foreach (var name in PathGaps.NamesBeforeGapsIn(path))
      {
         var count = counts.GetValueOrDefault(name) + adjustment;
         counts = count == 0 ? counts.Remove(name) : counts.SetItem(name, count);
      }
      return new NamesBeforeGaps(counts);
   }
}
