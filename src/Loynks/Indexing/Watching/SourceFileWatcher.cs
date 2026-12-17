using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing.Watching;

/// <summary>Collects path changes and edits to C# files and Git ignore rules.</summary>
sealed class SourceFileWatcher : IDisposable
{
   readonly List<FileSystemWatcher> _watchers = [];
   readonly List<Task> _readers = [];
   readonly IThreadShared<Saves> _saves = IThreadShared.New(new Saves());

   public async Task StartAsync(SourceIndexConfig config, Action<IReadOnlySet<string>> edited, CancellationToken stopping)
   {
      foreach (var folder in config.Folders)
      {
         void LostChanges()
         {
            if (_saves.Locked(it => it.LostChanges(folder.FullPath))) _ = CollectSavesAsync();
         }

         if (OperatingSystem.IsWindows())
         {
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var reader = WindowsDirectoryChanges.Start(folder.FullPath, Record, LostChanges, ready, stopping);
            _readers.Add(reader);
            // The first scan must not get ahead of the first notification request.
            var first = await Task.WhenAny(ready.Task, reader).ConfigureAwait(false);
            await first.ConfigureAwait(false);
            continue;
         }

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
         watcher.Error += (_, _) => LostChanges();
         watcher.EnableRaisingEvents = true;
      }

      void OnSave(object sender, FileSystemEventArgs change)
      {
         if (stopping.IsCancellationRequested) return;
         if (change.ChangeType == WatcherChangeTypes.Changed && !ContentsMatter(change.FullPath)) return;

         var oldPath = (change as RenamedEventArgs)?.OldFullPath;
         Record(change.FullPath, oldPath);
      }

      void Record(string path, string? oldPath)
      {
         if (_saves.Locked(it => it.Record(path, oldPath))) _ = CollectSavesAsync();
      }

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

   internal static bool ContentsMatter(ReadOnlySpan<char> path) =>
      path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).Equals(".gitignore", StringComparison.OrdinalIgnoreCase);

   /// <summary>
   /// An in-place save can notify us when the editor truncates the file. Wait for one quiet interval
   /// per path so a busy file never delays another one. The first save starts the collector.
   /// </summary>
   sealed class Saves
   {
      HashSet<string> _writing = new(StringComparer.Ordinal);
      HashSet<string> _settling = new(StringComparer.Ordinal);
      readonly Dictionary<string, (long First, long Last)> _overflows = new(StringComparer.OrdinalIgnoreCase);
      bool Idle => _writing.Count == 0 && _settling.Count == 0 && _overflows.Count == 0;

      public bool LostChanges(string root)
      {
         var start = Idle;
         var now = Environment.TickCount64;
         _overflows[root] = (_overflows.TryGetValue(root, out var previous) ? previous.First : now, now);
         return start;
      }

      public bool Record(string path, string? oldPath)
      {
         var start = Idle;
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
         // Combine a burst of overflows into one repair per affected root. A continuous
         // build cannot postpone recovery forever. Explicit catch-up bypasses this queue.
         var now = Environment.TickCount64;
         foreach (var (root, loss) in _overflows)
         {
            if (now - loss.Last < 1000 && now - loss.First < 10000) continue;
            ready.Add(root);
            _overflows.Remove(root);
         }
         return (ready, !Idle);
      }
   }

   public void Dispose()
   {
      foreach (var watcher in _watchers) watcher.Dispose();
      foreach (var reader in _readers) reader.GetAwaiter().GetResult();
   }
}
