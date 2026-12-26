namespace Loynks.Indexing;

/// <summary>What a link context reads. Only a live index can request additional checks on disk.</summary>
interface ILinkSource
{
   IReadOnlyCollection<WatchFolderConfig> Folders { get; }
   IndexedSources Current { get; }
   SnameFilterConfig SnameFilter { get; }
   LinkSubscriptions Subscriptions { get; }
   ExternalFiles? ExternalFiles { get; }
}
