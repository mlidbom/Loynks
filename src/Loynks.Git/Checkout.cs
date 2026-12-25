using LibGit2Sharp;

namespace Loynks.Git;

/// <summary>One worktree's tracked paths and ignore rules, held open for a single walk.</summary>
sealed class Checkout : IDisposable
{
   readonly Repository _repository;
   readonly Lazy<HashSet<string>> _tracked;
   readonly string _root;

   Checkout(Repository repository)
   {
      _repository = repository;
      _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repository.Info.WorkingDirectory));
      _tracked = new Lazy<HashSet<string>>(TrackedFilesAndFolders);
   }

   HashSet<string> TrackedFilesAndFolders()
   {
      var tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (var entry in _repository.Index)
      {
         var path = entry.Path;
         tracked.Add(path);
         // Every ancestor of a tracked file must be visited, even inside an ignored folder.
         var parent = path.LastIndexOf('/', StringComparison.Ordinal);
         while (parent > 0 && tracked.Add(path[..parent]))
            parent = path.LastIndexOf('/', parent - 1, StringComparison.Ordinal);
      }
      return tracked;
   }

   /// <summary>The checkout around <paramref name="directory"/>, or null outside one.</summary>
   /// <exception cref="LibGit2SharpException">Git could not open the repository.</exception>
   public static Checkout? Containing(string directory)
   {
      if (Repository.Discover(directory) is not { } path) return null;
      var repository = new Repository(path);
      if (!repository.Info.IsBare) return new Checkout(repository);
      repository.Dispose(); // A bare repository has no working files.
      return null;
   }

   public static bool StartsAt(string directory) => Path.Exists(Path.Combine(directory, ".git"));

   /// <summary>Checks an individual path without collecting every tracked ancestor as a full walk does.</summary>
   public bool IncludesFile(FileInfo file)
   {
      var relative = RelativePath(file);
      return !_repository.Ignore.IsPathIgnored(relative) || _repository.Index[relative] != null;
   }

   /// <summary>Where <paramref name="directory"/> belongs in the repository, the same in all of its worktrees.</summary>
   public string RepositoryPathOf(DirectoryInfo directory) =>
      Path.TrimEndingDirectorySeparator(Path.GetFullPath(RelativePath(directory), _repository.Info.CommonDirectory));

   public bool Includes(FileSystemInfo entry)
   {
      var relative = RelativePath(entry);
      return _tracked.Value.Contains(relative) || !_repository.Ignore.IsPathIgnored(entry is DirectoryInfo ? relative + "/" : relative);
   }

   string RelativePath(FileSystemInfo entry) => Path.GetRelativePath(_root, entry.FullName).Replace('\\', '/');

   public void Dispose() => _repository.Dispose();
}
