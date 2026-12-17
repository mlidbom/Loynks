namespace Loynks.Indexing;

/// <summary>Publishes the first complete view of the configured folders to all their link contexts.</summary>
sealed class FolderIndex : SourceIndex
{
   readonly SourceIndexConfig _config;
   readonly CancellationTokenSource _lifetime = new();
   readonly Task<IndexedSources> _scan;
   readonly Task _published;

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
      var token = _lifetime.Token;
      _scan = Task.Run(() => new FolderScan().Read(config, token), token);
      _published = PublishAsync();
   }

   async Task PublishAsync()
   {
      await _scan.ConfigureAwait(false);
      Changed?.Invoke();
   }

   internal IndexedSources Current
   {
      get
      {
         ObjectDisposedException.ThrowIf(_lifetime.IsCancellationRequested, this);
         return _scan.IsCompletedSuccessfully ? _scan.Result : IndexedSources.Empty;
      }
   }

   public override IReadOnlyList<IndexingIssue> GetDiagnostics() => Current.Issues;

   // wip: The first iteration indexes a stationary tree. Later edits need change tracking.
   public override async Task CatchUpAsync(CancellationToken cancellationToken = default)
   {
      await _published.WaitAsync(cancellationToken).ConfigureAwait(false);
      if (GetDiagnostics().FirstOrDefault() is { } issue)
         throw new IOException($"Could not index {issue.Path}. {issue.Reason}");
   }

   public override ILinkContext ForDirectory(string workingDirectory, IReadOnlyDictionary<string, string>? variables = null)
   {
      ObjectDisposedException.ThrowIf(_lifetime.IsCancellationRequested, this);
      if (!Path.IsPathFullyQualified(workingDirectory))
         throw new ArgumentException("Expected an absolute working directory.", nameof(workingDirectory));

      var directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workingDirectory));
      if (!_config.Folders.Any(it => IndexedSources.ContainsPath(it.FullPath, directory)))
         throw new ArgumentOutOfRangeException(nameof(workingDirectory), "The directory must be within a watched folder.");

      return new LinkContext(this, directory, variables);
   }

   public override void Dispose()
   {
      if (_lifetime.IsCancellationRequested) return;
      _lifetime.Cancel();
      _lifetime.Dispose();
   }
}
