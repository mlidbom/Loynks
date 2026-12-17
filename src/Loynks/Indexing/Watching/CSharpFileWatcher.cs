using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing.Watching;

/// <summary>Editors can write an existing file in place or rename a replacement over it.</summary>
sealed class CSharpFileWatcher : IDisposable
{
   readonly List<FileSystemWatcher> _watchers = [];
   readonly IThreadShared<Saves> _saves = IThreadShared.New(new Saves());

   public void Start(SourceIndexConfig config, Func<string, bool> indexed, Action<IReadOnlySet<string>> edited,
                     Action rescan, CancellationToken stopping)
   {
      foreach (var folder in config.Folders)
      {
         var watcher = new FileSystemWatcher(folder.FullPath, "*.cs")
         {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
         };
         _watchers.Add(watcher);
         watcher.Changed += OnSave;
         watcher.Created += OnSave;
         watcher.Renamed += OnSave;
         watcher.Error += (_, _) => rescan();
         watcher.EnableRaisingEvents = true;
      }

      void OnSave(object sender, FileSystemEventArgs change)
      {
         if (stopping.IsCancellationRequested || !indexed(change.FullPath)) return;
         if (_saves.Locked(it => it.Record(change.FullPath))) _ = CollectSavesAsync();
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

   /// <summary>
   /// An in-place save can notify us when the editor truncates the file. Wait for one quiet interval
   /// per path so a busy file never delays another one. The first save starts the collector.
   /// </summary>
   sealed class Saves
   {
      HashSet<string> _writing = new(StringComparer.Ordinal);
      HashSet<string> _settling = new(StringComparer.Ordinal);

      public bool Record(string path)
      {
         var start = _writing.Count == 0 && _settling.Count == 0;
         _settling.Remove(path);
         _writing.Add(path);
         return start;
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
