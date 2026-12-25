namespace Loynks.Indexing;

/// <summary>Where a file is, as seen from one context.</summary>
/// <param name="Root">The innermost checkout or watched folder that contains it, or null for a file that isn't indexed.</param>
/// <param name="IsLocal">Whether it is in the scope of the context.</param>
readonly record struct Origin(string? Root, bool IsLocal);

/// <summary>Finds the <see cref="Origin"/> of each indexed file in one snapshot.</summary>
sealed class Origins(IndexedSources snapshot, SearchScope? local, IReadOnlyCollection<WatchFolderConfig> folders)
{
   readonly IndexedSources _snapshot = snapshot;
   readonly SearchScope? _local = local;
   readonly IReadOnlyCollection<WatchFolderConfig> _folders = folders;
   readonly Dictionary<string, Origin> _known = new(StringComparer.Ordinal);

   /// <remarks>An ambiguous symbol can occur in thousands of files. Those in one directory share an origin, which is remembered.</remarks>
   public Origin Of(string path)
   {
      var directory = Path.GetDirectoryName(path.AsSpan());
      var known = _known.GetAlternateLookup<ReadOnlySpan<char>>();
      if (known.TryGetValue(directory, out var origin)) return origin;
      origin = new Origin(RootOf(directory, path), IsLocal(path));
      // Bound the scratch space of a click or search even when every file has a different directory.
      const int maxDirectories = 64;
      if (_known.Count < maxDirectories) known[directory] = origin;
      return origin;
   }

   public bool IsLocal(string path) => _local?.IsLocal(path) == true;

   string? RootOf(ReadOnlySpan<char> directory, string path)
   {
      if (_snapshot.Checkouts.RootOf(directory) is { } checkout) return checkout;
      string? root = null;
      foreach (var folder in _folders)
         if ((root == null || folder.FullPath.Length > root.Length) && IndexedSources.ContainsPath(folder.FullPath, path))
            root = folder.FullPath;
      // The in-memory double has no configured roots. A supplied file still belongs to a folder.
      return root ?? (_local is { } scope && scope.IsLocal(path) ? scope.Root : Path.GetDirectoryName(path));
   }
}
