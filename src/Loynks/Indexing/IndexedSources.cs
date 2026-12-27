namespace Loynks.Indexing;

/// <summary>One completed scan. Lookups can share it without coordinating with the folder walk.</summary>
sealed partial class IndexedSources(
   SourceFiles sources,
   FileLookup files,
   SymbolLookup symbols,
   Checkouts checkouts,
   IReadOnlyList<IndexingIssue> issues)
{
   public static IndexedSources Empty { get; } = new(SourceFiles.Empty, Checkouts.None, []);

   IndexedSources(SourceFiles sources, Checkouts checkouts, IReadOnlyList<IndexingIssue> issues)
      : this(sources, new FileLookup(sources.Paths), new SymbolLookup(sources.Symbols, checkouts), checkouts, issues) {}

   readonly FileLookup _files = files;
   public bool CanContinue(string component) => _files.CanContinue(component);
   public int QualifiedSuffixLength(ReadOnlySpan<char> reference, SearchScope? scope) =>
      scope is { } search ? _symbols.QualifiedSuffixLength(reference, search) : 0;
   readonly SymbolLookup _symbols = symbols;

   public SourceFiles Sources { get; } = sources;
   public Checkouts Checkouts { get; } = checkouts;
   public IReadOnlyList<IndexingIssue> Issues { get; } = issues;

   public IndexedSources UpdatedWith(SourceFiles newFiles, Checkouts newCheckouts, IReadOnlyList<IndexingIssue> newIssues) =>
      Checkouts.Matches(newCheckouts) && Issues.SequenceEqual(newIssues) && Sources.HasSameContentsAs(newFiles)
         ? this
         : new IndexedSources(newFiles, newCheckouts, newIssues);

   /// <summary>
   /// Position changes alone need no redraw. Paths also affect absolute-only views.<br/>
   /// Only the files in <paramref name="changedPaths"/> can differ. It is null when any file can, as after a full scan.
   /// </summary>
   public (bool Paths, bool Declarations) ChangesSince(IndexedSources previous, IEnumerable<string>? changedPaths)
   {
      if (!Checkouts.Matches(previous.Checkouts)) return (true, true);

      var declarations = false;
      foreach (var path in changedPaths ?? previous.Sources.Paths.Concat(Sources.Paths))
      {
         var before = previous.Sources.At(path);
         var after = Sources.At(path);
         if (before == after) continue;
         if (before == null || after == null) return (true, true);
         if (!after.MatchesSameReferencesAs(before)) declarations = true;
      }
      return (false, declarations);
   }

   public IEnumerable<Destination> FilesMatching(string reference, SearchScope? scope, ExternalFiles? externalFiles)
   {
      if (scope == null && !Path.IsPathFullyQualified(reference)) yield break;
      var filename = Path.GetFileName(reference);
      if (filename.Length > 0 && filename.Length != reference.Length)
      {
         foreach (var file in _files.MatchingPath(reference, scope, externalFiles)) yield return file;
         yield break;
      }

      if (scope is not { } search) yield break;
      foreach (var file in _files[filename])
         if (search.Contains(file.FilePath)) yield return file;
   }

   /// <summary>The files with this name in every folder, without regard to case.</summary>
   public IEnumerable<Destination> FilesNamed(string filename) => _files[filename];

   public IEnumerable<DeclaredSymbol> SymbolsMatching(string reference, SearchScope? scope) =>
      scope is { } search ? _symbols.Matches(reference, search) : [];

   /// <summary>All files, one sequence per filename without regard to case.</summary>
   public IEnumerable<IReadOnlyList<Destination>> FilesByFilename => _files.ByFilename;

   public IEnumerable<DeclaredSymbol> SymbolsWithSname(string sname) => _symbols.WithSname(sname);

   public bool DeclaresType(string fname) => _symbols.DeclaresType(fname);

   public static bool ContainsPath(string root, string path) =>
      path.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
      (path.Length == root.Length || Path.EndsInDirectorySeparator(root) ||
       path[root.Length] == Path.DirectorySeparatorChar || path[root.Length] == Path.AltDirectorySeparatorChar);
}
