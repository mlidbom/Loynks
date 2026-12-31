using LibGit2Sharp;
using Loynks.Git;

namespace Loynks.Indexing;

/// <summary>Walks the actual files. Git decides which entries can be skipped.</summary>
sealed class FolderScan(SourceIndexConfig config, IndexedSources previous, Dictionary<string, CSharpDeclarations>? restored = null)
{
   readonly SourceIndexConfig _config = config;
   readonly IndexedSources _previous = previous;
   readonly HashSet<string> _visited = new(StringComparer.OrdinalIgnoreCase);
   readonly Dictionary<string, string> _checkouts = new(StringComparer.OrdinalIgnoreCase);
   readonly List<IndexingIssue> _issues = [];
   readonly SourceFiles.Builder _files = new(previous.Sources, restored);

   public IndexedSources Read(CancellationToken cancellationToken)
   {
      foreach (var folder in _config.Folders)
         ReadRoot(new DirectoryInfo(folder.FullPath), cancellationToken);

      return _previous.UpdatedWith(_files.Build(_visited), new Checkouts(_checkouts), _issues.AsReadOnly());
   }

   public void ReadChanges(ChangedFolders changes, IndexedSources.Update update, CancellationToken cancellationToken)
   {
      var children = changes.Roots.Except(_config.Folders.Select(it => it.FullPath), StringComparer.OrdinalIgnoreCase);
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
            foreach (var path in wanted) ReportUnlessDeleted(path, error);
         }
      }

      foreach (var root in _config.Folders)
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
         ReportUnlessDeleted(directory.FullName, error);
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
         ReportUnlessDeleted(directory.FullName, error);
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
         if (WasDeleted(file.FullName)) _files.Remove(file);
         else _issues.Add(new(file.FullName, error.Message));
      }
   }

   void ReportUnlessDeleted(string path, Exception error)
   {
      if (!WasDeleted(path)) _issues.Add(new(path, error.Message));
   }

   /// <summary>
   /// Whether <paramref name="path"/> was deleted after the scan found it. When a watched folder is missing, that is an issue, for
   /// everything in it too: the drive or the network that it's on may have gone away.
   /// </summary>
   bool WasDeleted(string path) =>
      !Path.Exists(path) &&
      _config.Folders.All(it => !IndexedSources.ContainsPath(it.FullPath, path) || Directory.Exists(it.FullPath));
}
