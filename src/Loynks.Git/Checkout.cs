using LibGit2Sharp;

namespace Loynks.Git;

/// <summary>One worktree's tracked paths and ignore rules, held open for a single walk.</summary>
internal sealed class Checkout : IDisposable
{
   readonly Repository _repository;
   readonly Lazy<HashSet<string>> _tracked;

   Checkout(Repository repository)
   {
      _repository = repository;
      Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repository.Info.WorkingDirectory));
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

   public string Root { get; }

   public static Checkout? Containing(string directory)
   {
      var repository = Repository.Discover(directory);
      return repository is null ? null : new Checkout(new Repository(repository));
   }

   public static bool StartsAt(string directory) => Path.Exists(Path.Combine(directory, ".git"));

   /// <summary>Checks an individual path without collecting every tracked ancestor as a full walk does.</summary>
   public bool IncludesFile(FileInfo file)
   {
      var relative = RelativePath(file);
      return !_repository.Ignore.IsPathIgnored(relative) || _repository.Index[relative] != null;
   }

   public bool Includes(FileSystemInfo entry)
   {
      var relative = RelativePath(entry);
      return _tracked.Value.Contains(relative) || !_repository.Ignore.IsPathIgnored(entry is DirectoryInfo ? relative + "/" : relative);
   }

   string RelativePath(FileSystemInfo entry) => Path.GetRelativePath(Root, entry.FullName).Replace('\\', '/');

   public void Dispose() => _repository.Dispose();
}
