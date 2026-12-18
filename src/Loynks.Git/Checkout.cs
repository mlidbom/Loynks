namespace Loynks.Git;

/// <summary>One worktree's tracked paths and ignore rules, held open for a single walk.</summary>
internal sealed class Checkout : IDisposable
{
   readonly GitRepository _repository;
   readonly Lazy<HashSet<string>> _tracked;
   readonly string _root;

   Checkout(GitRepository repository, string root)
   {
      _repository = repository;
      _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
      _tracked = new Lazy<HashSet<string>>(TrackedFilesAndFolders);
   }

   HashSet<string> TrackedFilesAndFolders()
   {
      var tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (var path in _repository.TrackedPaths())
      {
         tracked.Add(path);
         // Every ancestor of a tracked file must be visited, even inside an ignored folder.
         var parent = path.LastIndexOf('/', StringComparison.Ordinal);
         while (parent > 0 && tracked.Add(path[..parent]))
            parent = path.LastIndexOf('/', parent - 1, StringComparison.Ordinal);
      }
      return tracked;
   }

   public static Checkout? Containing(string directory)
   {
      var repository = new GitRepository();
      try
      {
         var root = repository.OpenWorkingDirectory(directory);
         if (root == null) return null;
         var checkout = new Checkout(repository, root);
         repository = null;
         return checkout;
      }
      finally
      {
         repository?.Dispose();
      }
   }

   public static bool StartsAt(string directory) => Path.Exists(Path.Combine(directory, ".git"));

   /// <summary>Checks an individual path without collecting every tracked ancestor as a full walk does.</summary>
   public bool IncludesFile(FileInfo file)
   {
      var relative = RelativePath(file);
      return !_repository.Ignores(relative) || _repository.Tracks(relative);
   }

   public bool Includes(FileSystemInfo entry)
   {
      var relative = RelativePath(entry);
      return _tracked.Value.Contains(relative) || !_repository.Ignores(entry is DirectoryInfo ? relative + "/" : relative);
   }

   string RelativePath(FileSystemInfo entry) => Path.GetRelativePath(_root, entry.FullName).Replace('\\', '/');

   public void Dispose() => _repository.Dispose();
}
