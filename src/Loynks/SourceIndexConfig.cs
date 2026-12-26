using System.Collections.Immutable;

namespace Loynks;

/// <summary>Settings for one <see cref="SourceIndex"/>. Folder order and duplicates have no effect.</summary>
public sealed record SourceIndexConfig
{
   static readonly TimeSpan _longestTimer = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

   /// <summary>Captures the folder settings so later edits to the input collection have no effect.</summary>
   public SourceIndexConfig(IEnumerable<WatchFolderConfig> folders) => Folders = folders.ToImmutableHashSet();

   /// <summary>Independent folders to watch. Each can be on a different drive.</summary>
   public IReadOnlySet<WatchFolderConfig> Folders { get; }

   /// <summary>
   /// How long the index waits after a change in the watched folders before it updates, 60 seconds by default.
   /// One update then covers everything that changed meanwhile. A change during an update waits from its end,
   /// so updates are at least this far apart.
   /// </summary>
   /// <remarks>
   /// Until the update, a new file or declaration doesn't link, and a link can open at a symbol's old line.<br/>
   /// The first scan and <see cref="SourceIndex.CatchUpAsync"/> don't wait.
   /// </remarks>
   /// <exception cref="ArgumentOutOfRangeException">The value is negative, or longer than the 49 days a timer can wait.</exception>
   public TimeSpan UpdateInterval
   {
      get;
      init
      {
         ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
         ArgumentOutOfRangeException.ThrowIfGreaterThan(value, _longestTimer);
         field = value;
      }
   } = TimeSpan.FromSeconds(60);

   /// <summary>Which snames in a text don't link. By default every sname links.</summary>
   /// <remarks><see cref="SourceIndex.SnameFilter"/> replaces it while the index runs.</remarks>
   public SnameFilterConfig SnameFilter { get; init; } = new();

   /// <inheritdoc/>
   public bool Equals(SourceIndexConfig? other) =>
      other is not null && UpdateInterval == other.UpdateInterval && SnameFilter == other.SnameFilter && Folders.SetEquals(other.Folders);

   /// <inheritdoc/>
   public override int GetHashCode() =>
      Folders.Aggregate(HashCode.Combine(UpdateInterval, SnameFilter), (hash, folder) => hash ^ folder.GetHashCode());
}
