using Loynks.Git;

namespace Loynks.Indexing.Watching;

/// <summary>Reconciles both ends of a rename and any other saves in the same batch before publishing.</summary>
sealed class SourceEdits
{
   readonly HashSet<string> _paths = new(StringComparer.Ordinal);

   public IEnumerable<string> Paths => _paths;

   public void Include(IReadOnlySet<string> paths) => _paths.UnionWith(paths);

   public async Task<IndexedSources> ApplyAsync(IndexedSources snapshot, CancellationToken cancellationToken)
   {
      foreach (var folder in _paths.GroupBy(it => Path.GetDirectoryName(it)!, StringComparer.OrdinalIgnoreCase))
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (!snapshot.Sources.CoversFolder(folder.Key)) continue;
         var files = folder.Select(it => new FileInfo(it)).ToArray();
         var added = files.Any(it => snapshot.Sources.At(it.FullName) == null && it.Exists);
         using var checkout = added ? Checkout.Containing(folder.Key) : null;

         foreach (var file in files)
         {
            cancellationToken.ThrowIfCancellationRequested();
            snapshot = await ApplyFileAsync(snapshot, file, checkout, cancellationToken).ConfigureAwait(false);
         }
      }

      return snapshot;
   }

   static async Task<IndexedSources> ApplyFileAsync(IndexedSources snapshot, FileInfo file, Checkout? checkout,
                                                    CancellationToken cancellationToken)
   {
      var path = file.FullName;
      if (!file.Exists) return snapshot.AfterEdit(path, null);
      var before = snapshot.Sources.At(path);
      if (before == null)
      {
         // FileInfo.Exists can be true for both spellings of a case-only rename.
         var spellings = snapshot.SpellingsOf(path).ToArray();
         if (spellings.Length > 0)
         {
            var actual = Directory.GetFiles(file.DirectoryName!).ToHashSet(StringComparer.Ordinal);
            if (!actual.Contains(path)) return snapshot;
            foreach (var old in spellings.Where(it => !actual.Contains(it))) snapshot = snapshot.AfterEdit(old, null);
         }
         if (checkout != null && !checkout.IncludesFile(file)) return snapshot;
      }
      if (!file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase))
         return snapshot.AfterEdit(path, CSharpDeclarations.Empty);

      try
      {
         var declarations = await ReadAsync(path, before ?? CSharpDeclarations.Empty, cancellationToken).ConfigureAwait(false);
         return snapshot.AfterEdit(path, declarations);
      }
      catch (FileNotFoundException)
      {
         return snapshot.AfterEdit(path, null);
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         return snapshot.AfterEdit(path, CSharpDeclarations.Empty, new IndexingIssue(path, error.Message));
      }
   }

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
