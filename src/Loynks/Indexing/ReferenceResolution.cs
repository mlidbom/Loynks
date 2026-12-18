using System.Buffers;

namespace Loynks.Indexing;

/// <summary>Resolves one occurrence on one snapshot. A longer spelling wins only within its own checkout.</summary>
sealed class ReferenceResolution(LinkContext context, IndexedSources snapshot, IReadOnlyCollection<WatchFolderConfig> folders)
{
   readonly LinkContext _context = context;
   readonly IndexedSources _snapshot = snapshot;
   readonly IReadOnlyCollection<WatchFolderConfig> _folders = folders;
   readonly SearchScope? _local = context.ScopeIn(snapshot);
   readonly List<ReferenceMatch> _matches = [];

   public IReadOnlyList<ReferenceMatch> Resolve(IReference reference)
   {
      ResolveSpan(reference.Text, reference.Range.Start.Value, _local?.Everywhere, reference.LocalLinks);
      return _matches;
   }

   void ResolveSpan(string text, int start, SearchScope? scope, IReadOnlyList<LinkSpan> localLinks)
   {
      var range = start..(start + text.Length);
      var destinations = _context.Matches(_snapshot, scope, text).Destinations(RootOf);
      foreach (var span in localLinks)
      {
         if (span.Range.Equals(range) && span.Link is MessageFiles.Sibling sibling)
            destinations = destinations.Union(sibling.Resolve(_snapshot)).ToArray();
      }

      var first = _matches.Count;
      foreach (var group in destinations.GroupBy(it => OriginOf(it.FilePath)))
         _matches.Add(new ReferenceMatch(range, group.Key.Root, group.Key.IsLocal, group.ToArray()));

      if (scope == null || !CanSplit(text)) return;

      // Repeat the normal spelling rules only for the remaining roots, on this short span alone.
      var limit = _matches.Count;
      var remaining = scope.Value with { Filter = InRemainingRoots };
      var parts = TextReferences.Find(text, LinkFor, _snapshot, remaining, CancellationToken.None);
      foreach (var part in parts)
         ResolveSpan(part.Link.Text, start + part.Range.Start.Value, remaining, localLinks);

      ILink? LinkFor(string spelling) =>
         spelling == text ? null : _context.LinkFor(_snapshot, remaining, spelling);

      bool InRemainingRoots(string path)
      {
         if (!scope.Value.Contains(path)) return false;
         var origin = OriginOf(path);
         for (var i = first; i < limit; i++)
            if (_matches[i].Root == origin.Root && _matches[i].IsLocal == origin.IsLocal) return false;
         return true;
      }
   }

   static readonly SearchValues<char> Separators = SearchValues.Create(".-/ ([");

   static bool CanSplit(string text) =>
      !Path.IsPathRooted(text) && text[0] is not ('$' or '%') && !text.StartsWith("~/", StringComparison.Ordinal) &&
      !text.StartsWith("file:///", StringComparison.OrdinalIgnoreCase) &&
      text.AsSpan().ContainsAny(Separators);

   (string? Root, bool IsLocal) OriginOf(string path) => (RootOf(path), _local?.IsLocal(path) == true);

   string? RootOf(string path)
   {
      if (_snapshot.Sources.At(path) == null) return null;
      if (_snapshot.CheckoutOf(path) is { } checkout) return checkout;
      string? root = null;
      foreach (var folder in _folders)
         if ((root == null || folder.FullPath.Length > root.Length) && IndexedSources.ContainsPath(folder.FullPath, path))
            root = folder.FullPath;
      // The in-memory double has no configured roots. A supplied file still belongs to a folder.
      return root ?? (_local is { } scope && scope.IsLocal(path) ? scope.Root : Path.GetDirectoryName(path));
   }
}
