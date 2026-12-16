namespace Loynks;

/// <summary>Settings for one folder and its descendants in a <see cref="SourceIndexConfig"/>.</summary>
public sealed record WatchFolderConfig
{
   /// <param name="fullPath">An absolute path, independent of the application's working directory.</param>
   public WatchFolderConfig(string fullPath)
   {
      if (!Path.IsPathFullyQualified(fullPath))
         throw new ArgumentException("A watched folder requires an absolute path.", nameof(fullPath));

      FullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
   }

   /// <summary>The absolute path of the folder, compared without regard to case.</summary>
   public string FullPath { get; }

   /// <inheritdoc/>
   public bool Equals(WatchFolderConfig? other) =>
      other is not null && StringComparer.OrdinalIgnoreCase.Equals(FullPath, other.FullPath);

   /// <inheritdoc/>
   public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(FullPath);
}
