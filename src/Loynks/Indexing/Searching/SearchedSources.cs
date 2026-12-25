namespace Loynks.Indexing.Searching;

/// <summary>One snapshot, as a search from one context sees it.</summary>
sealed class SearchedSources(IndexedSources snapshot, SearchScope scope, IReadOnlyCollection<WatchFolderConfig> folders)
{
   public IndexedSources Snapshot { get; } = snapshot;
   public SearchScope Scope { get; } = scope;
   public Origins Origins { get; } = new(snapshot, scope, folders);

   /// <summary>The files in all the watched folders that <paramref name="reference"/> links to.</summary>
   public IEnumerable<Destination> FilesMatching(string reference) => Snapshot.FilesMatching(reference, Scope.Everywhere, externalFiles: null);

   /// <summary>The symbols in all the watched folders that <paramref name="reference"/> links to.</summary>
   public IEnumerable<DeclaredSymbol> SymbolsMatching(string reference) => Snapshot.SymbolsMatching(reference, Scope.Everywhere);

   /// <summary>
   /// Starts at the root of the scope for a local file, and at the outermost checkout for others, so that the folder of a nested
   /// checkout is part of the path.
   /// </summary>
   public string PathInCheckout(string filePath)
   {
      var root = Scope.IsLocal(filePath)
         ? Scope.Root
         : Snapshot.Checkouts.OutermostRootOf(Path.GetDirectoryName(filePath.AsSpan())) ?? Origins.Of(filePath).Root!;
      return Path.GetRelativePath(root, filePath);
   }
}
