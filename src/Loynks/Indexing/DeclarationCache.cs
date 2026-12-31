using System.Security.Cryptography;
using System.Text;

namespace Loynks.Indexing;

/// <summary>
/// A disposable snapshot for one set of roots. Only full scans read or replace it.
/// Misses, including changes made while Loynks was stopped, go through the normal parser.
/// </summary>
sealed class DeclarationCache
{
   /// <summary>How long a cache is kept after a program last saved or restored it.</summary>
   static readonly TimeSpan UnusedCacheLifetime = TimeSpan.FromDays(14);

   readonly string _temporaryFolder;
   readonly string _folder;
   readonly string _file;
   /// <summary>The content hashes in <see cref="_file"/>.</summary>
   volatile HashSet<string>? _saved;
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
         MarkAsUsed();
         //performance: Reads the whole file into one array, which is garbage right afterwards. For Cloyt that is 45 MB each time an
         //             index is created. Reading all of it, with the checksum and the declarations, takes 0.1 s.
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
      var saved = _saved;
      if (saved != null && saved.SetEquals(current.Keys) && File.Exists(_file)) return;
      if (saved == null && current.Count == 0) return;

      try
      {
         Directory.CreateDirectory(_folder);
         ReplaceFile(current, stopping);
         _saved = current.Keys.ToHashSet(StringComparer.Ordinal);
         DeleteUnusedCaches();
      }
      catch (Exception error) when (error is IOException or UnauthorizedAccessException)
      {
         // The source scan succeeded. Report the cache failure separately from any missing coverage.
         _issue = new IndexingIssue(_file, error.Message);
      }
   }

   /// <summary>
   /// Releases the memory that only further scans need: 4 MB for 21,000 different C# files.<br/>
   /// A scan that is just completing can still store its hashes afterwards. They then stay until the index itself is collected.
   /// </summary>
   public void Release() => _saved = null;

   /// <summary>
   /// An unchanged cache isn't saved again, so its age alone wouldn't tell that a program still uses it.<br/>
   /// Marked before it's read, <see cref="_file"/> isn't deleted by another program meanwhile.
   /// </summary>
   void MarkAsUsed() => File.SetLastWriteTimeUtc(_file, DateTime.UtcNow);

   /// <summary>
   /// Each set of roots has a file of its own, which nothing uses once those roots are no longer watched together.<br/>
   /// A program that ends while it saves can also leave an unfinished file.
   /// </summary>
   void DeleteUnusedCaches()
   {
      var oldestKept = DateTime.UtcNow - UnusedCacheLifetime;
      var unused = new DirectoryInfo(_folder).EnumerateFiles("*.bin*").Where(it => it.LastWriteTimeUtc < oldestKept);
      foreach (var cache in unused) cache.Delete();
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
