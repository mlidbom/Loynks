using System.Runtime.Versioning;

namespace Loynks.Indexing.Watching;

/// <summary>
/// Reports each path that appears or disappears and each edit to a C# file or Git ignore rules.
/// Where notifications were lost, it reports the watched folder itself.
/// </summary>
sealed class SourceFileWatcher : IDisposable
{
   readonly List<FileSystemWatcher> _watchers = [];
   readonly List<Task> _readers = [];

   public async Task StartAsync(SourceIndexConfig config, Action<string> changed, CancellationToken stopping)
   {
      foreach (var folder in config.Folders)
      {
         if (OperatingSystem.IsWindows()) await StartReaderAsync(folder.FullPath, changed, stopping).ConfigureAwait(false);
         else StartWatcher(folder.FullPath, changed);
      }
   }

   [SupportedOSPlatform("windows")]
   async Task StartReaderAsync(string folder, Action<string> changed, CancellationToken stopping)
   {
      var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var reader = WindowsDirectoryChanges.Start(folder, changed, ready, stopping);
      _readers.Add(reader);
      // The first scan must not get ahead of the first notification request.
      var first = await Task.WhenAny(ready.Task, reader).ConfigureAwait(false);
      await first.ConfigureAwait(false);
   }

   void StartWatcher(string folder, Action<string> changed)
   {
      var watcher = new FileSystemWatcher(folder)
      {
         IncludeSubdirectories = true,
         NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
      };
      _watchers.Add(watcher);
      watcher.Changed += OnChange;
      watcher.Created += OnChange;
      watcher.Deleted += OnChange;
      watcher.Renamed += OnChange;
      watcher.Error += (_, _) => changed(folder);
      watcher.EnableRaisingEvents = true;

      void OnChange(object sender, FileSystemEventArgs change)
      {
         if (change.ChangeType == WatcherChangeTypes.Changed && !ContentsMatter(change.FullPath)) return;
         if (change is RenamedEventArgs renamed) changed(renamed.OldFullPath);
         changed(change.FullPath);
      }
   }

   internal static bool ContentsMatter(ReadOnlySpan<char> path) =>
      path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).Equals(".gitignore", StringComparison.OrdinalIgnoreCase);

   public void Dispose()
   {
      foreach (var watcher in _watchers) watcher.Dispose();
      foreach (var reader in _readers) reader.GetAwaiter().GetResult();
   }
}
