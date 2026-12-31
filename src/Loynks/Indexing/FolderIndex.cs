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
   /// <summary>
   /// Null once the index is disposed. A client can reference a context or a link for much longer, and would otherwise keep
   /// everything that was read in memory.
   /// </summary>
   volatile IndexedSources? _current = IndexedSources.Empty;

   public IReadOnlyCollection<WatchFolderConfig> Folders => _config.Folders;
   public LinkSubscriptions Subscriptions { get; } = new();

   public override SnameFilterConfig SnameFilter
   {
      get;
      set
      {
         ThrowIfDisposed();
         if (Interlocked.Exchange(ref field, value) != value) Subscriptions.NotifySymbolContexts();
      }
   }

   public ExternalFiles ExternalFiles { get; }

   public static Task<SourceIndex> StartAsync(SourceIndexConfig config, string temporaryFolder, CancellationToken cancellationToken = default) =>
      Task.Run<SourceIndex>(async () =>
      {
         foreach (var folder in config.Folders)
         {
            cancellationToken.ThrowIfCancellationRequested();
            using var entries = Directory.EnumerateFileSystemEntries(folder.FullPath).GetEnumerator();
            entries.MoveNext();
         }

         cancellationToken.ThrowIfCancellationRequested();
         var index = new FolderIndex(config, temporaryFolder);
         try
         {
            await index._watcher.StartAsync(config, index.RecordChange, index._stopping).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _ = index.RequestFullScan();
            _ = index.ScanAfterChangesAsync();
            return index;
         }
         catch
         {
            index.Dispose();
            throw;
         }
      }, cancellationToken);

   FolderIndex(SourceIndexConfig config, string temporaryFolder)
   {
      _config = config;
      _cache = new DeclarationCache(config, temporaryFolder);
      _stopping = _lifetime.Token;
      ExternalFiles = new ExternalFiles(Subscriptions, _stopping);
      SnameFilter = config.SnameFilter;
   }

   void RecordChange(string path) => _scans.Update(it => it.Include(path));

   /// <summary>The first change starts the wait. One scan then covers everything that changed meanwhile.</summary>
   async Task ScanAfterChangesAsync()
   {
      while (!_stopping.IsCancellationRequested)
      {
         await _scans.AwaitAsync(it => it.CanStartWait, _stopping).ConfigureAwait(false);
         await Task.Delay(_config.UpdateInterval, _stopping).ConfigureAwait(false);
         _ = _scans.Update(RequestScan); // A scan that fails must not end the loop.
      }
   }

   Task<IndexedSources> RequestFullScan() =>
      _scans.Update(it =>
      {
         it.IncludeEverything();
         return RequestScan(it);
      });

   /// <summary>
   /// Callers can share a pending scan. A scan already reading files might have passed the caller's edit.
   /// </summary>
   Task<IndexedSources> RequestScan(ScanSchedule schedule) => schedule.Pending ??= Task.Run(ScanAsync, _stopping);

   async Task<IndexedSources> ScanAsync()
   {
      var edits = await _scans.UpdateWhenAsync(it => !it.Running, it => it.Start(), _stopping).ConfigureAwait(false);
      IndexedSources snapshot;
      Action? notify;
      try
      {
         var previous = _current ?? throw new OperationCanceledException(_stopping);
         var update = edits == null ? null : await edits.ApplyAsync(previous, _config, _stopping).ConfigureAwait(false);
         snapshot = update?.Complete() ?? ReadFolders(previous);
         Publish(snapshot, previous);
         notify = Subscriptions.ForChanges(previous, snapshot, update?.ChangedPaths);
      }
      finally
      {
         _scans.Update(it => it.Running = false);
      }

      notify?.Invoke();
      return snapshot;
   }

   /// <summary>Scans run one at a time, so only <see cref="Dispose"/> can have replaced <paramref name="previous"/> meanwhile.</summary>
   void Publish(IndexedSources snapshot, IndexedSources previous)
   {
      if (Interlocked.CompareExchange(ref _current, snapshot, previous) != previous) throw new OperationCanceledException(_stopping);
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
      SourceEdits? _edits = new();

      /// <summary>
      /// True once changes came in while no scan is pending or running. A wait that starts only then keeps the scans
      /// apart, even when they take longer than the interval.
      /// </summary>
      public bool CanStartWait => Pending == null && !Running && _edits is { IsEmpty: false };

      public void Include(string changedPath) => _edits?.Include(changedPath);
      public void IncludeEverything() => _edits = null;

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
         var snapshot = _current;
         ObjectDisposedException.ThrowIf(snapshot == null, this);
         return snapshot;
      }
   }

   public override IReadOnlyList<IndexingIssue> GetDiagnostics() =>
      _cache.Issue is { } issue ? [.. Current.Issues, issue] : Current.Issues;

   public override async Task CatchUpAsync(CancellationToken cancellationToken = default)
   {
      ThrowIfDisposed();
      cancellationToken.ThrowIfCancellationRequested();
      var checks = ExternalFiles.CatchUpAsync();
      var snapshot = await RequestFullScan().WaitAsync(cancellationToken).ConfigureAwait(false);
      await checks.WaitAsync(cancellationToken).ConfigureAwait(false);
      if (snapshot.Issues.FirstOrDefault() is { } issue)
         throw new IOException($"Could not index {issue.Path}. {issue.Reason}");
   }

   public override ILinkContext ForDirectory(string workingDirectory, IReadOnlyDictionary<string, string>? variables = null)
   {
      ThrowIfDisposed();
      if (!Path.IsPathFullyQualified(workingDirectory))
         throw new ArgumentException("Expected an absolute working directory.", nameof(workingDirectory));

      var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingDirectory));
      if (!_config.Folders.Any(it => IndexedSources.ContainsPath(it.FullPath, directory)))
         throw new ArgumentOutOfRangeException(nameof(workingDirectory), "The directory must be within a watched folder.");

      return new LinkContext(this, directory, variables);
   }

   public override ILinkContext ForAbsolutePaths(IReadOnlyDictionary<string, string>? variables = null)
   {
      ThrowIfDisposed();
      return new LinkContext(this, null, variables);
   }

   void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_current == null, this);

   public override void Dispose()
   {
      if (Interlocked.Exchange(ref _current, null) == null) return;
      _lifetime.Cancel();
      Subscriptions.Clear();
      _cache.Release();
      _watcher.Dispose();
      _lifetime.Dispose();
   }
}
