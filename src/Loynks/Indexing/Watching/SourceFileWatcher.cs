using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing.Watching;

/// <summary>Collects path changes and edits to C# files and Git ignore rules.</summary>
sealed class SourceFileWatcher : IDisposable
{
   readonly List<FileSystemWatcher> _watchers = [];
   readonly IThreadShared<Saves> _saves = IThreadShared.New(new Saves());

   public void Start(SourceIndexConfig config, Action<IReadOnlySet<string>> edited,
                     Action rescan, CancellationToken stopping)
   {
      foreach (var folder in config.Folders)
      {
         var watcher = new FileSystemWatcher(folder.FullPath)
         {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size
         };
         _watchers.Add(watcher);
         watcher.Changed += OnSave;
         watcher.Created += OnSave;
         watcher.Deleted += OnSave;
         watcher.Renamed += OnSave;
         watcher.Error += (_, _) => rescan();
         watcher.EnableRaisingEvents = true;
      }

      void OnSave(object sender, FileSystemEventArgs change)
      {
         if (stopping.IsCancellationRequested) return;
         if (change.ChangeType == WatcherChangeTypes.Changed && !ContentsMatter(change.FullPath)) return;

         var oldPath = (change as RenamedEventArgs)?.OldFullPath;
         if (_saves.Locked(it => it.Record(change.FullPath, oldPath))) _ = CollectSavesAsync();
      }

      static bool ContentsMatter(string path) =>
         path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).Equals(".gitignore", StringComparison.OrdinalIgnoreCase);

      async Task CollectSavesAsync()
      {
         while (true)
         {
            await Task.Delay(TimeSpan.FromMilliseconds(10), stopping).ConfigureAwait(false);
            var (ready, more) = _saves.Locked(it => it.TakeReady());
            if (ready.Count > 0) edited(ready);
            if (!more) return;
         }
      }
   }

   /// <summary>
   /// An in-place save can notify us when the editor truncates the file. Wait for one quiet interval
   /// per path so a busy file never delays another one. The first save starts the collector.
   /// </summary>
   sealed class Saves
   {
      HashSet<string> _writing = new(StringComparer.Ordinal);
      HashSet<string> _settling = new(StringComparer.Ordinal);

      public bool Record(string path, string? oldPath)
      {
         var start = _writing.Count == 0 && _settling.Count == 0;
         if (oldPath != null) Record(oldPath);
         Record(path);
         return start;
      }

      void Record(string path)
      {
         _settling.Remove(path);
         _writing.Add(path);
      }

      public (IReadOnlySet<string> Ready, bool More) TakeReady()
      {
         var ready = _settling;
         _settling = _writing;
         _writing = new(StringComparer.Ordinal);
         return (ready, _settling.Count != 0);
      }
   }

   public void Dispose()
   {
      foreach (var watcher in _watchers) watcher.Dispose();
   }
}
