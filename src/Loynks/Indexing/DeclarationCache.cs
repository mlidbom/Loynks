using System.Security.Cryptography;
using System.Text;

namespace Loynks.Indexing;

/// <summary>
/// A disposable snapshot for one set of roots. Only full scans read or replace it.
/// Misses, including changes made while Loynks was stopped, go through the normal parser.
/// </summary>
sealed class DeclarationCache
{
   readonly string _temporaryFolder;
   readonly string _folder;
   readonly string _file;
   HashSet<string>? _saved;
   volatile IndexingIssue? _issue;

   public IndexingIssue? Issue => _issue;

   public DeclarationCache(SourceIndexConfig config, string temporaryFolder)
   {
      _temporaryFolder = Path.TrimEndingDirectorySeparator(temporaryFolder);
      _folder = Path.Combine(_temporaryFolder, "Loynks");
      var roots = config.Folders.Select(it => it.FullPath.ToUpperInvariant()).Order(StringComparer.Ordinal);
      var key = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', roots)));
      _file = Path.Combine(_folder, Convert.ToHexString(key) + ".bin");
   }

   public Dictionary<string, CSharpDeclarations>? Restore(CancellationToken stopping)
   {
      if (!File.Exists(_file)) return null;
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
      _issue = null;
      if (!CanSave(files)) return;
      var current = files.DeclarationsByContent();
      if (_saved != null && _saved.SetEquals(current.Keys)) return;
      if (_saved == null && current.Count == 0) return;

      try
      {
         Directory.CreateDirectory(_folder);
         ReplaceFile(current, stopping);
         _saved = current.Keys.ToHashSet(StringComparer.Ordinal);
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         // The source scan succeeded. Report the cache failure separately from any missing coverage.
         _issue = new IndexingIssue(_file, error.Message);
      }
   }

   /// <summary>
   /// False where a scan covers the saved file, since the file would then itself generate links and notifications.<br/>
   /// A scan skips a folder that Git ignores, so the cache can be saved there even inside a watched folder.
   /// </summary>
   /// <remarks>
   /// A scan does cover an ignored folder that is itself watched, is a checkout of its own or contains a tracked file.<br/>
   /// The first <see cref="Save"/> creates <see cref="_folder"/>. Until then only <see cref="_temporaryFolder"/> tells
   /// whether a scan would cover it, and only if <see cref="_temporaryFolder"/> exists.
   /// </remarks>
   bool CanSave(SourceFiles files) =>
      Directory.Exists(_temporaryFolder) && !files.CoversFolder(_temporaryFolder) && !files.CoversFolder(_folder);

   /// <summary>Moves a finished file into place, so that <see cref="_file"/> is never half written.</summary>
   void ReplaceFile(Dictionary<string, CSharpDeclarations> declarations, CancellationToken stopping)
   {
      var unfinished = _file + "." + Guid.NewGuid().ToString("N");
      try
      {
         CachedDeclarations.Write(unfinished, declarations, stopping);
         stopping.ThrowIfCancellationRequested();
         File.Move(unfinished, _file, overwrite: true);
      }
      finally
      {
         File.Delete(unfinished);
      }
   }
}
