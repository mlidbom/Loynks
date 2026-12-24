using Compze.Threading.ResourceAccess;
using Loynks.Indexing.Watching;

namespace Loynks.Indexing;

/// <summary>Publishes each completed scan to all link contexts at once. Clicks can keep using the previous scan.</summary>
sealed class FolderIndex : SourceIndex, ILinkSource
{
   readonly SourceIndexConfig _config;
   readonly DeclarationCache _cache;
   readonly CancellationTokenSource _lifetime = new();
   readonly CancellationToken _stopping;
   readonly SourceFileWatcher _watcher = new();
   readonly IAwaitableThreadShared<ScanSchedule> _scans = IAwaitableThreadShared.New(new ScanSchedule());
   volatile IndexedSources _current = IndexedSources.Empty;

   public IReadOnlyCollection<WatchFolderConfig> Folders => _config.Folders;
   public LinkSubscriptions Subscriptions { get; } = new();
   public ExternalFiles ExternalFiles { get; }

   public static Task<SourceIndex> StartAsync(SourceIndexConfig config, CancellationToken cancellationToken) =>
      Task.Run<SourceIndex>(async () =>
      {
         foreach (var folder in config.Folders)
         {
            cancellationToken.ThrowIfCancellationRequested();
            using var entries = Directory.EnumerateFileSystemEntries(folder.FullPath).GetEnumerator();
            entries.MoveNext();
         }

         cancellationToken.ThrowIfCancellationRequested();
         var index = new FolderIndex(config);
         try
         {
            await index._watcher.StartAsync(config, index.ScanLater, index._stopping).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _ = index.RequestFullScan();
            return index;
         }
         catch
         {
            index.Dispose();
            throw;
         }
      }, cancellationToken);

   FolderIndex(SourceIndexConfig config)
   {
      _config = config;
      _cache = new DeclarationCache(config);
      _stopping = _lifetime.Token;
      ExternalFiles = new ExternalFiles(Subscriptions, _stopping);
   }

   /// <summary>The first change starts the wait. One scan then covers everything that changed meanwhile.</summary>
   void ScanLater(string changedPath)
   {
      var started = _scans.Update(it =>
      {
         it.Include(changedPath);
         return it.TryStartWait();
      });
      if (started) _ = ScanAfterIntervalAsync();
   }

   async Task ScanAfterIntervalAsync()
   {
      await Task.Delay(_config.UpdateInterval, _stopping).ConfigureAwait(false);
      _ = RequestScan(it => it.EndWait());
   }

   Task<IndexedSources> RequestFullScan() => RequestScan(it => it.IncludeEverything());

   /// <summary>
   /// Callers can share a pending scan. A scan already reading files might have passed the caller's edit.
   /// </summary>
   Task<IndexedSources> RequestScan(Action<ScanSchedule> prepare) =>
      _scans.Update(it =>
      {
         prepare(it);
         return it.Pending ??= Task.Run(ScanAsync, _stopping);
      });

   async Task<IndexedSources> ScanAsync()
   {
      var edits = await _scans.UpdateWhenAsync(it => !it.Running, it => it.Start(), _stopping).ConfigureAwait(false);
      IndexedSources snapshot;
      Action? notify;
      try
      {
         var previous = _current;
         snapshot = edits == null
            ? ReadFolders(previous)
            : await edits.ApplyAsync(previous, _config, _stopping).ConfigureAwait(false);
         _stopping.ThrowIfCancellationRequested();
         _current = snapshot;
         notify = Subscriptions.ForChanges(previous, snapshot, edits?.EditedFiles);
      }
      finally
      {
         _scans.Update(it => it.Running = false);
      }

      notify?.Invoke();
      return snapshot;
   }

   IndexedSources ReadFolders(IndexedSources previous)
   {
      var restored = previous == IndexedSources.Empty ? _cache.Restore(_stopping) : null;
      var snapshot = new FolderScan(previous, restored).Read(_config, _stopping);
      if (snapshot.Issues.Count == 0) _cache.Save(snapshot.Sources, _stopping);
      return snapshot;
   }

   sealed class ScanSchedule
   {
      public Task<IndexedSources>? Pending { get; set; }
      public bool Running { get; set; }
      bool _waiting;
      SourceEdits? _edits = new();

      public void Include(string changedPath) => _edits?.Include(changedPath);
      public void IncludeEverything() => _edits = null;

      /// <summary>Only one wait runs at a time, and an explicit catch-up leaves it running. That keeps the other scans an interval apart.</summary>
      public bool TryStartWait()
      {
         if (_waiting) return false;
         _waiting = true;
         return true;
      }

      public void EndWait() => _waiting = false;

      public SourceEdits? Start()
      {
         Pending = null;
         Running = true;
         var edits = _edits;
         _edits = new SourceEdits();
         return edits;
      }
   }

   public IndexedSources Current
   {
      get
      {
         ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
         return _current;
      }
   }

   public override IReadOnlyList<IndexingIssue> GetDiagnostics() =>
      _cache.Issue is { } issue ? [.. Current.Issues, issue] : Current.Issues;

   public override async Task CatchUpAsync(CancellationToken cancellationToken = default)
   {
      ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
      cancellationToken.ThrowIfCancellationRequested();
      var checks = ExternalFiles.CatchUpAsync();
      var snapshot = await RequestFullScan().WaitAsync(cancellationToken).ConfigureAwait(false);
      await checks.WaitAsync(cancellationToken).ConfigureAwait(false);
      if (snapshot.Issues.FirstOrDefault() is { } issue)
         throw new IOException($"Could not index {issue.Path}. {issue.Reason}");
   }

   public override ILinkContext ForDirectory(string workingDirectory, IReadOnlyDictionary<string, string>? variables = null)
   {
      ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
      if (!Path.IsPathFullyQualified(workingDirectory))
         throw new ArgumentException("Expected an absolute working directory.", nameof(workingDirectory));

      var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingDirectory));
      if (!_config.Folders.Any(it => IndexedSources.ContainsPath(it.FullPath, directory)))
         throw new ArgumentOutOfRangeException(nameof(workingDirectory), "The directory must be within a watched folder.");

      return new LinkContext(this, directory, variables);
   }

   public override ILinkContext ForAbsolutePaths(IReadOnlyDictionary<string, string>? variables = null)
   {
      ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
      return new LinkContext(this, null, variables);
   }

   public override void Dispose()
   {
      if (_stopping.IsCancellationRequested) return;
      _lifetime.Cancel();
      _watcher.Dispose();
      _lifetime.Dispose();
   }
}
