using LibGit2Sharp;
using Loynks.Git;

namespace Loynks.Indexing.Watching;

/// <summary>
/// The paths that changed since the last update. Rechecks changed folders and applies individual saves
/// outside them before publishing one snapshot.
/// </summary>
sealed class SourceEdits
{
   readonly HashSet<string> _paths = new(StringComparer.Ordinal);

   /// <summary>Paths to compare for view refreshes. A folder walk can change other paths, so it leaves this null.</summary>
   public IEnumerable<string>? EditedFiles { get; private set; }

   public bool IsEmpty => _paths.Count == 0;
   public void Include(string path) => _paths.Add(path);

   public async Task<IndexedSources> ApplyAsync(IndexedSources snapshot, SourceIndexConfig config, CancellationToken cancellationToken)
   {
      var folders = new ChangedFolders();
      var files = new List<string>();
      foreach (var path in _paths)
      {
         cancellationToken.ThrowIfCancellationRequested();
         // A watcher that lost notifications contributed its own root for reconciliation.
         if (config.Folders.Any(it => it.FullPath.Equals(path, StringComparison.OrdinalIgnoreCase)))
         {
            folders.Include(path);
            continue;
         }
         var parent = Path.GetDirectoryName(path)!;
         var filename = Path.GetFileName(path);
         if (filename.Equals(".git", StringComparison.OrdinalIgnoreCase))
         {
            // A direct child that Git ignores becomes visible when it gains a checkout of its own.
            if (snapshot.Sources.CoversFolder(parent) ||
                Path.GetDirectoryName(parent) is { } outer && snapshot.Sources.CoversFolder(outer))
               folders.Include(parent);
            continue;
         }
         if (!snapshot.Sources.CoversFolder(parent)) continue;
         if (filename.Equals(".gitignore", StringComparison.OrdinalIgnoreCase)) folders.Include(parent);
         else if (snapshot.Sources.CoversFolder(path) || Directory.Exists(path)) folders.Include(path);
         else files.Add(path);
      }

      var update = new IndexedSources.Update(snapshot);
      if (folders.Roots.Any())
      {
         new FolderScan(snapshot).ReadChanges(folders, config, update, cancellationToken);
         files.RemoveAll(folders.Covers);
      }
      else EditedFiles = files;

      await ApplyFilesAsync(update, files, cancellationToken).ConfigureAwait(false);
      return update.Complete();
   }

   static async Task ApplyFilesAsync(IndexedSources.Update update, IEnumerable<string> paths,
                                     CancellationToken cancellationToken)
   {
      foreach (var folder in paths.GroupBy(it => Path.GetDirectoryName(it)!, StringComparer.OrdinalIgnoreCase))
      {
         cancellationToken.ThrowIfCancellationRequested();
         var files = folder.Select(it => new FileInfo(it)).ToArray();
         var added = files.Any(it => update.At(it.FullName) == null && it.Exists);
         try
         {
            using var checkout = added ? Checkout.Containing(folder.Key) : null;
            foreach (var file in files)
            {
               cancellationToken.ThrowIfCancellationRequested();
               await ApplyFileAsync(update, file, checkout, cancellationToken).ConfigureAwait(false);
            }
         }
         catch (LibGit2SharpException error)
         {
            foreach (var file in files)
               update.SetFile(file.FullName, update.At(file.FullName), new IndexingIssue(file.FullName, error.Message));
         }
      }
   }

   static async Task ApplyFileAsync(IndexedSources.Update update, FileInfo file, Checkout? checkout,
                                    CancellationToken cancellationToken)
   {
      var path = file.FullName;
      if (!file.Exists)
      {
         update.SetFile(path, null);
         return;
      }
      try
      {
         var before = update.At(path);
         if (before == null)
         {
            // FileInfo.Exists can be true for both spellings of a case-only rename.
            var spellings = update.SpellingsOf(path).ToArray();
            if (spellings.Length > 0)
            {
               var actual = Directory.GetFiles(file.DirectoryName!).ToHashSet(StringComparer.Ordinal);
               if (!actual.Contains(path)) return;
               foreach (var old in spellings.Where(it => !actual.Contains(it))) update.SetFile(old, null);
            }
            if (checkout != null && !checkout.IncludesFile(file)) return;
         }
         if (!file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
         {
            update.SetFile(path, CSharpDeclarations.Empty);
            return;
         }

         var declarations = await ReadAsync(path, before ?? CSharpDeclarations.Empty, cancellationToken).ConfigureAwait(false);
         update.SetFile(path, declarations);
      }
      catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
      {
         // The file, or its folder, went away since we saw that it exists.
         update.SetFile(path, null);
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         update.SetFile(path, CSharpDeclarations.Empty, new IndexingIssue(path, error.Message));
      }
   }

   static async Task<CSharpDeclarations> ReadAsync(string path, CSharpDeclarations before, CancellationToken cancellationToken)
   {
      // The update can come just when an editor has the file open for writing.
      const int sharingViolation = unchecked((int)0x80070020);
      for (var attempt = 0; ; attempt++)
      {
         try
         {
            return CSharpDeclarations.Read(path, hash => hash == before.ContentHash ? before : null, cancellationToken);
         }
         catch (IOException error) when (error.HResult == sharingViolation && attempt < 5)
         {
            await Task.Delay(TimeSpan.FromMilliseconds(10 << attempt), cancellationToken).ConfigureAwait(false);
         }
      }
   }
}
