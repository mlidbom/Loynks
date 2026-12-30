using System.Buffers;
using Loynks.Indexing.Diffs;

namespace Loynks.Indexing;

/// <summary>Resolves one occurrence on one snapshot. A longer spelling wins only within its own checkout.</summary>
sealed class ReferenceResolution(LinkContext context, IndexedSources snapshot, IReadOnlyCollection<WatchFolderConfig> folders,
                                 SnameFilter snameFilter)
{
   readonly LinkContext _context = context;
   readonly IndexedSources _snapshot = snapshot;
   readonly SnameFilter _snameFilter = snameFilter;
   readonly SearchScope? _local = context.ScopeIn(snapshot);
   readonly List<ReferenceMatch> _matches = [];
   readonly Origins _origins = new(snapshot, context.ScopeIn(snapshot), folders);

   public IReadOnlyList<ReferenceMatch> Resolve(Reference reference)
   {
      if (reference.Link is FileInDiff file) AddMatches(reference.Range, file.DestinationsIn(_snapshot, _local?.Everywhere, _origins));
      else ResolveSpan(reference.Text, reference.Range.Start.Value, _local?.Everywhere, reference.LocalLinks);
      return _matches;
   }

   void AddMatches(Range range, IEnumerable<Destination> destinations)
   {
      foreach (var group in destinations.GroupBy(OriginOf))
         _matches.Add(new ReferenceMatch(range, group.Key.Root, group.Key.IsLocal, group.ToArray()));
   }

   void ResolveSpan(string text, int start, SearchScope? scope, IReadOnlyList<LinkSpan> localLinks)
   {
      var range = start..(start + text.Length);
      var destinations = _context.MatchesInText(_snapshot, scope, text, _snameFilter).Destinations(path => _origins.Of(path).Root);
      foreach (var span in localLinks)
      {
         if (span.Range.Equals(range) && span.Link is MessageFiles.Sibling sibling)
            destinations = destinations.Union(sibling.Resolve(_snapshot));
      }

      var first = _matches.Count;
      AddMatches(range, destinations);

      if (scope == null || !CanSplit(text)) return;

      // Repeat the normal spelling rules only for the remaining roots, on this short span alone.
      var limit = _matches.Count;
      var remaining = scope.Value with { Filter = InRemainingRoots };
      var parts = TextReferences.Find(text, LinkFor, _snapshot, remaining, _snameFilter.ForPartAt(start), CancellationToken.None);
      foreach (var part in parts)
         ResolveSpan(part.Link.Text, start + part.Range.Start.Value, remaining, localLinks);

      ILink? LinkFor(string spelling) =>
         spelling == text ? null : _context.LinkFor(_snapshot, remaining, spelling, _snameFilter);

      bool InRemainingRoots(string path)
      {
         if (!scope.Value.Contains(path)) return false;
         var origin = _origins.Of(path);
         for (var i = first; i < limit; i++)
            if (_matches[i].Root == origin.Root && _matches[i].IsLocal == origin.IsLocal) return false;
         return true;
      }
   }

   static readonly SearchValues<char> Separators = SearchValues.Create(".-/ ([");

   static bool CanSplit(string text) =>
      !Path.IsPathRooted(text) && text[0] is not ('$' or '%') && !text.StartsWith("~/", StringComparison.Ordinal) &&
      !text.StartsWith("file:///", StringComparison.OrdinalIgnoreCase) &&
      (text.AsSpan().ContainsAny(Separators) || PathGaps.AreIn(text));

   // Symbol matches and candidates for a shorter spelling already came from the index.
   // Only an explicit file or its sibling could have been found by an external check.
   Origin OriginOf(Destination destination) =>
      destination.Kind is LinkKind.File && _snapshot.Sources.At(destination.FilePath) == null
         ? new Origin(null, _origins.IsLocal(destination.FilePath))
         : _origins.Of(destination.FilePath);
}
