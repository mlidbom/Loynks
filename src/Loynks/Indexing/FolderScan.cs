using Loynks.Git;

namespace Loynks.Indexing;

/// <summary>Walks the actual files. Git decides which entries can be skipped.</summary>
sealed class FolderScan(IndexedSources previous)
{
   readonly IndexedSources _previous = previous;
   readonly HashSet<string> _visited = new(StringComparer.OrdinalIgnoreCase);
   readonly HashSet<string> _checkouts = new(StringComparer.OrdinalIgnoreCase);
   readonly List<IndexingIssue> _issues = [];
   readonly SourceFiles.Builder _files = new(previous.Sources);

   public IndexedSources Read(SourceIndexConfig config, CancellationToken cancellationToken)
   {
      foreach (var folder in config.Folders)
         ReadRoot(new DirectoryInfo(folder.FullPath), cancellationToken);

      return _previous.UpdatedWith(_files.Build(_visited), _checkouts, _issues.AsReadOnly());
   }

   void ReadRoot(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      using var checkout = Checkout.Containing(directory.FullName);
      if (checkout != null) _checkouts.Add(checkout.Root);
      ReadDirectory(directory, checkout, cancellationToken);
   }

   void ReadDirectory(DirectoryInfo directory, Checkout? checkout, CancellationToken cancellationToken)
   {
      if (!_visited.Add(directory.FullName)) return;
      FileSystemInfo[] entries;
      try
      {
         entries = directory.GetFileSystemInfos();
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         _issues.Add(new(directory.FullName, error.Message));
         return;
      }

      foreach (var entry in entries)
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (entry.Name == ".git") continue;
         if (entry is DirectoryInfo child)
         {
            if (child.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            if (Checkout.StartsAt(child.FullName)) ReadRoot(child, cancellationToken);
            else if (checkout == null || checkout.Includes(child)) ReadDirectory(child, checkout, cancellationToken);
         }
         else if (checkout == null || checkout.Includes(entry)) ReadFile(entry, cancellationToken);
      }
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
