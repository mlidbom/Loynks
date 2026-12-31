using LibGit2Sharp;
using Loynks.Git;

namespace Loynks.Indexing;

/// <summary>Walks the actual files. Git decides which entries can be skipped.</summary>
sealed class FolderScan(IndexedSources previous, Dictionary<string, CSharpDeclarations>? restored = null)
{
   readonly IndexedSources _previous = previous;
   readonly HashSet<string> _visited = new(StringComparer.OrdinalIgnoreCase);
   readonly Dictionary<string, string> _checkouts = new(StringComparer.OrdinalIgnoreCase);
   readonly List<IndexingIssue> _issues = [];
   readonly SourceFiles.Builder _files = new(previous.Sources, restored);

   public IndexedSources Read(SourceIndexConfig config, CancellationToken cancellationToken)
   {
      foreach (var folder in config.Folders)
         ReadRoot(new DirectoryInfo(folder.FullPath), cancellationToken);

      return _previous.UpdatedWith(_files.Build(_visited), new Checkouts(_checkouts), _issues.AsReadOnly());
   }

   public void ReadChanges(ChangedFolders changes, SourceIndexConfig config, IndexedSources.Update update,
                           CancellationToken cancellationToken)
   {
      var children = changes.Roots.Except(config.Folders.Select(it => it.FullPath), StringComparer.OrdinalIgnoreCase);
      foreach (var siblings in children.GroupBy(it => Path.GetDirectoryName(it)!, StringComparer.OrdinalIgnoreCase))
      {
         cancellationToken.ThrowIfCancellationRequested();
         var parent = new DirectoryInfo(siblings.Key);
         if (!parent.Exists) continue;
         var wanted = siblings.ToHashSet(StringComparer.OrdinalIgnoreCase);
         try
         {
            using var checkout = Checkout.Containing(parent.FullName);
            foreach (var entry in EntriesIn(parent))
               if (wanted.Contains(entry.FullName)) ReadEntry(entry, checkout, cancellationToken);
         }
         catch (LibGit2SharpException error)
         {
            foreach (var path in wanted) _issues.Add(new(path, error.Message));
         }
      }

      foreach (var root in config.Folders)
         if (changes.Covers(root.FullPath)) ReadRoot(new DirectoryInfo(root.FullPath), cancellationToken);

      update.ReplaceFolders(changes, _files.Build(_visited), new Checkouts(_checkouts), _issues);
   }

   void ReadRoot(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      try
      {
         using var checkout = Checkout.Containing(directory.FullName);
         // Git rules can come from an ancestor above the watched root. That ancestor
         // must not widen a view's scope to include an independently watched sibling.
         if (checkout != null) _checkouts[directory.FullName] = checkout.RepositoryPathOf(directory);
         ReadDirectory(directory, checkout, cancellationToken);
      }
      catch (LibGit2SharpException error)
      {
         // An unsupported repository format affects just this walk. Never treat a
         // failed open as an ordinary folder and publish its ignored files.
         _issues.Add(new(directory.FullName, error.Message));
      }
   }

   void ReadDirectory(DirectoryInfo directory, Checkout? checkout, CancellationToken cancellationToken)
   {
      if (!_visited.Add(directory.FullName)) return;
      foreach (var entry in EntriesIn(directory))
         ReadEntry(entry, checkout, cancellationToken);
   }

   FileSystemInfo[] EntriesIn(DirectoryInfo directory)
   {
      try
      {
         return directory.GetFileSystemInfos();
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         //bug: A folder that is deleted after its parent was listed is reported as unreadable, until the next update. A
         //     SourceIndex.CatchUpAsync at that moment throws. Watching.SourceEdits treats a file that went away as gone instead.
         //     Worktrees.When_a_worktree_is_created_after_startup fails now and then because of it.
         _issues.Add(new(directory.FullName, error.Message));
         return [];
      }
   }

   void ReadEntry(FileSystemInfo entry, Checkout? checkout, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      if (entry.Name == ".git") return;
      if (entry is DirectoryInfo child)
      {
         if (child.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
         if (Checkout.StartsAt(child.FullName)) ReadRoot(child, cancellationToken);
         else if (checkout == null || checkout.Includes(child)) ReadDirectory(child, checkout, cancellationToken);
      }
      else if (checkout == null || checkout.Includes(entry)) ReadFile(entry, cancellationToken);
   }

   void ReadFile(FileSystemInfo file, CancellationToken cancellationToken)
   {
      try
      {
         _files.Read(file, cancellationToken);
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         _issues.Add(new(file.FullName, error.Message));
      }
   }
}
