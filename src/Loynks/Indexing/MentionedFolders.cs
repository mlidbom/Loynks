namespace Loynks.Indexing;

/// <summary>
/// The folders that one message mentions, by their own full path or by that of a file in them.<br/>
/// A path that matches no file may be a folder's, or a file's that hasn't been checked yet.
/// </summary>
sealed class MentionedFolders(ILinkSource source)
{
   readonly ILinkSource _source = source;
   readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
   readonly HashSet<string> _folders = new(StringComparer.OrdinalIgnoreCase);
   readonly HashSet<string> _foldersOfUnmatched = new(StringComparer.OrdinalIgnoreCase);

   public void AddFile(string path)
   {
      _files.Add(path);
      if (Path.GetDirectoryName(path) is { } folder) _folders.Add(folder);
   }

   public void AddUnmatched(string path)
   {
      _folders.Add(Path.TrimEndingDirectorySeparator(path));
      if (Path.GetDirectoryName(path) is { } folder) _foldersOfUnmatched.Add(folder);
   }

   /// <summary>
   /// The files in the folders by filename, except those that the message mentions by their full paths. Those with the same
   /// filename are in the order in which the message mentions their folders.
   /// </summary>
   /// <param name="filenames">The names to look for, each with its extension.</param>
   /// <param name="snapshot">The index to search.</param>
   /// <param name="cancellationToken">Cancels the search.</param>
   public ILookup<string, Destination> FindFiles(IReadOnlyCollection<string> filenames, IndexedSources snapshot, CancellationToken cancellationToken)
   {
      var indexed = filenames.SelectMany(snapshot.FilesNamed, (filename, file) => (Filename: filename, File: file))
                             .Where(it => _folders.Contains(FolderOf(it.File)))
                             .ToLookup(it => FolderOf(it.File), StringComparer.OrdinalIgnoreCase);
      RequestFilesBesideUnmatched(filenames);
      return _folders.SelectMany(FilesIn)
                     .Where(it => !_files.Contains(it.File.FilePath))
                     .ToLookup(it => it.Filename, it => it.File, StringComparer.OrdinalIgnoreCase);

      IEnumerable<(string Filename, Destination File)> FilesIn(string folder)
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (!indexed.Contains(folder)) return ExternalFilesIn(folder, filenames);
         var files = indexed[folder];
         return files.Concat(ExternalFilesIn(folder, filenames.Except(files.Select(it => it.Filename), StringComparer.OrdinalIgnoreCase).ToArray()));
      }
   }

   /// <summary>When an unmatched path turns out to be a file's, the same catch-up has then covered the files beside it.</summary>
   void RequestFilesBesideUnmatched(IReadOnlyCollection<string> filenames)
   {
      foreach (var folder in _foldersOfUnmatched)
         if (!_folders.Contains(folder)) ExternalFilesIn(folder, filenames);
   }

   IReadOnlyList<(string Filename, Destination File)> ExternalFilesIn(string folder, IReadOnlyCollection<string> filenames) =>
      _source.ExternalFiles?.LookupIn(folder, filenames) ?? [];

   static string FolderOf(Destination file) => Path.GetDirectoryName(file.FilePath)!;
}
