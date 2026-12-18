namespace Loynks.Indexing;

/// <summary>One completed scan. Lookups can share it without coordinating with the folder walk.</summary>
sealed partial class IndexedSources(
   SourceFiles sources,
   FileLookup files,
   SymbolLookup symbols,
   HashSet<string> checkouts,
   IReadOnlyList<IndexingIssue> issues)
{
   public static IndexedSources Empty { get; } = new(SourceFiles.Empty, new HashSet<string>(StringComparer.OrdinalIgnoreCase), []);

   IndexedSources(SourceFiles sources, HashSet<string> checkouts, IReadOnlyList<IndexingIssue> issues)
      : this(sources, new FileLookup(sources.Paths), new SymbolLookup(sources.Symbols, checkouts), checkouts, issues) {}

   readonly FileLookup _files = files;
   public bool CanContinue(string component) => _files.CanContinue(component);
   public int QualifiedSuffixLength(ReadOnlySpan<char> reference, SearchScope? scope) =>
      scope is { } search ? _symbols.QualifiedSuffixLength(reference, search) : 0;
   readonly SymbolLookup _symbols = symbols;
   readonly HashSet<string> _checkouts = checkouts;

   public SourceFiles Sources { get; } = sources;
   public IReadOnlyList<IndexingIssue> Issues { get; } = issues;

   public IndexedSources UpdatedWith(SourceFiles newFiles, HashSet<string> newCheckouts, IReadOnlyList<IndexingIssue> newIssues) =>
      _checkouts.SetEquals(newCheckouts) && Issues.SequenceEqual(newIssues) && Sources.HasSameContentsAs(newFiles)
         ? this
         : new IndexedSources(newFiles, newCheckouts, newIssues);

   /// <summary>Position changes alone need no redraw. Paths also affect absolute-only views.</summary>
   public (bool Paths, bool Declarations) ChangesSince(IndexedSources previous, IEnumerable<string>? editedPaths)
   {
      if (editedPaths == null && (!_checkouts.SetEquals(previous._checkouts) || !Sources.HasSamePathsAs(previous.Sources)))
         return (true, true);

      var declarations = false;
      foreach (var path in editedPaths ?? Sources.Paths)
      {
         var before = previous.Sources.At(path);
         var after = Sources.At(path);
         if (before == after) continue;
         if (before == null || after == null) return (true, true);
         if (!after.MatchesSameReferencesAs(before)) declarations = true;
      }
      return (false, declarations);
   }

   public string? CheckoutOf(ReadOnlySpan<char> directory) => CheckoutOf(_checkouts, directory);

   internal static string? CheckoutOf(HashSet<string> checkouts, ReadOnlySpan<char> directory)
   {
      var roots = checkouts.GetAlternateLookup<ReadOnlySpan<char>>();
      for (var candidate = directory; !candidate.IsEmpty; candidate = Path.GetDirectoryName(candidate))
         if (roots.TryGetValue(candidate, out var root)) return root;
      return null;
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

   public IEnumerable<DeclaredSymbol> SymbolsMatching(string reference, SearchScope? scope) =>
      scope is { } search ? _symbols.Matches(reference, search) : [];

   public static bool ContainsPath(string root, string path) =>
      path.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
      (path.Length == root.Length || Path.EndsInDirectorySeparator(root) ||
       path[root.Length] == Path.DirectorySeparatorChar || path[root.Length] == Path.AltDirectorySeparatorChar);
}
