namespace Loynks.Indexing.Watching;

/// <summary>One read per changed path in a batch. Only a folder scan decides which paths are in scope.</summary>
sealed class SourceEdits
{
   readonly HashSet<string> _paths = new(StringComparer.Ordinal);

   public void Include(IReadOnlySet<string> paths) => _paths.UnionWith(paths);

   public async Task<IndexedSources> ApplyAsync(IndexedSources snapshot, CancellationToken cancellationToken)
   {
      foreach (var path in _paths)
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (snapshot.Sources.At(path) is not { } before) continue;

         try
         {
            var declarations = await ReadAsync(path, before, cancellationToken).ConfigureAwait(false);
            snapshot = snapshot.AfterEdit(path, declarations, null);
         }
         catch (Exception error) when (error is IOException or UnauthorizedAccessException)
         {
            snapshot = snapshot.AfterEdit(path, CSharpDeclarations.Empty, new IndexingIssue(path, error.Message));
         }
      }

      return snapshot;
   }

   public IEnumerable<string> Paths => _paths;

   static async Task<CSharpDeclarations> ReadAsync(string path, CSharpDeclarations before, CancellationToken cancellationToken)
   {
      // Windows can notify us while the editor still has the file open for writing.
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
