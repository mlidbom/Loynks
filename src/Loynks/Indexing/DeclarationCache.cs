using System.Security.Cryptography;
using System.Text;

namespace Loynks.Indexing;

/// <summary>
/// A disposable snapshot for one set of roots. Only full scans read or replace it.
/// Misses, including changes made while Loynks was stopped, go through the normal parser.
/// </summary>
sealed class DeclarationCache
{
   readonly string? _file;
   HashSet<string>? _saved;
   volatile IndexingIssue? _issue;

   public IndexingIssue? Issue => _issue;

   public DeclarationCache(SourceIndexConfig config)
   {
      var directory = Path.Combine(Path.GetTempPath(), "Loynks");
      // Writing a cache within the watched folders would itself generate file links and notifications.
      if (config.Folders.Any(it => IndexedSources.ContainsPath(it.FullPath, directory))) return;

      var roots = config.Folders.Select(it => it.FullPath.ToUpperInvariant()).Order(StringComparer.Ordinal);
      var key = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', roots)));
      _file = Path.Combine(directory, Convert.ToHexString(key) + ".bin");
   }

   public Dictionary<string, CSharpDeclarations>? Restore(CancellationToken stopping)
   {
      if (_file == null || !File.Exists(_file)) return null;
      try
      {
         var stored = CachedDeclarations.Read(File.ReadAllBytes(_file), stopping);
         _saved = stored?.Keys.ToHashSet(StringComparer.Ordinal);
         return stored;
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         _issue = new IndexingIssue(_file, error.Message);
         return null;
      }
   }

   public void Save(SourceFiles files, CancellationToken stopping)
   {
      if (_file == null) return;
      var current = files.DeclarationsByContent();
      if (_saved != null && _saved.SetEquals(current.Keys)) return;
      if (_saved == null && current.Count == 0) return;

      try
      {
         Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
         var temporary = _file + "." + Guid.NewGuid().ToString("N");
         try
         {
            CachedDeclarations.Write(temporary, current, stopping);
            stopping.ThrowIfCancellationRequested();
            File.Move(temporary, _file, overwrite: true);
         }
         finally
         {
            File.Delete(temporary);
         }
         _saved = current.Keys.ToHashSet(StringComparer.Ordinal);
         _issue = null;
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         // The source scan succeeded. Report the cache failure separately from any missing coverage.
         _issue = new IndexingIssue(_file, error.Message);
      }
   }
}
