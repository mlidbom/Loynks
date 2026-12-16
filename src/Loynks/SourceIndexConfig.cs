using System.Collections.Immutable;

namespace Loynks;

/// <summary>Settings for one <see cref="SourceIndex"/>. Folder order and duplicates have no effect.</summary>
public sealed record SourceIndexConfig
{
   /// <summary>Captures the folder settings so later edits to the input collection have no effect.</summary>
   public SourceIndexConfig(IEnumerable<WatchFolderConfig> folders) => Folders = folders.ToImmutableHashSet();

   /// <summary>Independent folders to watch. Each can be on a different drive.</summary>
   public IReadOnlySet<WatchFolderConfig> Folders { get; }

   /// <inheritdoc/>
   public bool Equals(SourceIndexConfig? other) => other is not null && Folders.SetEquals(other.Folders);

   /// <inheritdoc/>
   public override int GetHashCode() => Folders.Aggregate(0, (hash, folder) => hash ^ folder.GetHashCode());
}
