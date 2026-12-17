using Compze.Threading.ResourceAccess;

namespace Loynks.Indexing;

/// <summary>Publishes each completed scan to all link contexts at once. Clicks can keep using the previous scan.</summary>
sealed class FolderIndex : SourceIndex
{
   readonly SourceIndexConfig _config;
   readonly CancellationTokenSource _lifetime = new();
   readonly CancellationToken _stopping;
   readonly IAwaitableThreadShared<ScanSchedule> _scans = IAwaitableThreadShared.New(new ScanSchedule());
   volatile IndexedSources _current = IndexedSources.Empty;

   internal event Action? Changed;

   public static Task<SourceIndex> StartAsync(SourceIndexConfig config, CancellationToken cancellationToken) =>
      Task.Run<SourceIndex>(() =>
      {
         foreach (var folder in config.Folders)
         {
            cancellationToken.ThrowIfCancellationRequested();
            using var entries = Directory.EnumerateFileSystemEntries(folder.FullPath).GetEnumerator();
            entries.MoveNext();
         }

         cancellationToken.ThrowIfCancellationRequested();
         return new FolderIndex(config);
      }, cancellationToken);

   FolderIndex(SourceIndexConfig config)
   {
      _config = config;
      _stopping = _lifetime.Token;
      // wip: After startup, only CatchUpAsync requests a scan. Automatic updates on file changes are still to come.
      _ = RequestScan();
   }

   /// <summary>
   /// Callers can share a pending scan. A scan already reading files might have passed the caller's edit.
   /// </summary>
   Task<IndexedSources> RequestScan() =>
      _scans.Update(it => it.Pending ??= Task.Run(ScanAsync, _stopping));

   async Task<IndexedSources> ScanAsync()
   {
      await _scans.UpdateWhenAsync(it => !it.Running, it => it.Start(), _stopping).ConfigureAwait(false);
      IndexedSources snapshot;
      Action? notify;
      try
      {
         var previous = _current;
         snapshot = new FolderScan(previous).Read(_config, _stopping);
         _stopping.ThrowIfCancellationRequested();
         _current = snapshot;
         notify = snapshot.MatchesSameReferencesAs(previous) ? null : Changed;
      }
      finally
      {
         _scans.Update(it => it.Running = false);
      }

      notify?.Invoke();
      return snapshot;
   }

   sealed class ScanSchedule
   {
      public Task<IndexedSources>? Pending { get; set; }
      public bool Running { get; set; }

      public void Start()
      {
         Pending = null;
         Running = true;
      }
   }

   internal IndexedSources Current
   {
      get
      {
         ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
         return _current;
      }
   }

   public override IReadOnlyList<IndexingIssue> GetDiagnostics() => Current.Issues;

   public override async Task CatchUpAsync(CancellationToken cancellationToken = default)
   {
      ObjectDisposedException.ThrowIf(_stopping.IsCancellationRequested, this);
      cancellationToken.ThrowIfCancellationRequested();
      var snapshot = await RequestScan().WaitAsync(cancellationToken).ConfigureAwait(false);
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

   public override void Dispose()
   {
      if (_stopping.IsCancellationRequested) return;
      _lifetime.Cancel();
      _lifetime.Dispose();
   }
}
