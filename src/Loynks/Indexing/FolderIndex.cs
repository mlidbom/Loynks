using Compze.Threading.ResourceAccess;
using Loynks.Indexing.Watching;

namespace Loynks.Indexing;

/// <summary>Publishes each completed scan to all link contexts at once. Clicks can keep using the previous scan.</summary>
sealed class FolderIndex : SourceIndex
{
   readonly SourceIndexConfig _config;
   readonly CancellationTokenSource _lifetime = new();
   readonly CancellationToken _stopping;
   readonly SourceFileWatcher _watcher = new();
   readonly IAwaitableThreadShared<ScanSchedule> _scans = IAwaitableThreadShared.New(new ScanSchedule());
   volatile IndexedSources _current = IndexedSources.Empty;

   internal LinkSubscriptions Subscriptions { get; } = new();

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
      try
      {
         _watcher.Start(config, InWatchedFolder, paths => _ = RequestScan(paths), () => _ = RequestScan(), _stopping);
         _ = RequestScan();
      }
      catch
      {
         Dispose();
         throw;
      }
   }

   // wip: Changes to directories and Git ignore rules still require a folder scan.
   bool InWatchedFolder(string path)
   {
      if (Path.GetFileName(path).Equals(".git", StringComparison.OrdinalIgnoreCase)) return false;
      var snapshot = _current;
      return snapshot == IndexedSources.Empty || snapshot.Sources.CoversFolder(Path.GetDirectoryName(path)!);
   }

   /// <summary>
   /// Callers can share a pending scan. A scan already reading files might have passed the caller's edit.
   /// </summary>
   Task<IndexedSources> RequestScan(IReadOnlySet<string>? editedPaths = null) =>
      _scans.Update(it =>
      {
         it.Include(editedPaths);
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
            ? new FolderScan(previous).Read(_config, _stopping)
            : await edits.ApplyAsync(previous, _stopping).ConfigureAwait(false);
         _stopping.ThrowIfCancellationRequested();
         _current = snapshot;
         notify = Subscriptions.ForChanges(previous, snapshot, edits?.Paths);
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
      SourceEdits? _edits = new();

      public void Include(IReadOnlySet<string>? paths)
      {
         if (paths == null) _edits = null;
         else _edits?.Include(paths);
      }

      public SourceEdits? Start()
      {
         Pending = null;
         Running = true;
         var edits = _edits;
         _edits = new SourceEdits();
         return edits;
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
      _watcher.Dispose();
      _lifetime.Dispose();
   }
}
