namespace Loynks.Indexing;

/// <summary>One completed scan. Lookups can share it without coordinating with the folder walk.</summary>
sealed class IndexedSources(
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

   public IEnumerable<string> SpellingsOf(string path) =>
      _files[Path.GetFileName(path)].Select(it => it.FilePath).Where(it => it.Equals(path, StringComparison.OrdinalIgnoreCase));

   public IndexedSources UpdatedWith(SourceFiles newFiles, HashSet<string> newCheckouts, IReadOnlyList<IndexingIssue> newIssues) =>
      _checkouts.SetEquals(newCheckouts) && Issues.SequenceEqual(newIssues) && Sources.HasSameContentsAs(newFiles)
         ? this
         : new IndexedSources(newFiles, newCheckouts, newIssues);

   public IndexedSources Replacing(ChangedFolders changes, SourceFiles current, HashSet<string> currentCheckouts,
                                   IReadOnlyList<IndexingIssue> currentIssues)
   {
      // Creating an ignored build folder leaves nothing to add or remove.
      if (current.IsEmpty && currentIssues.Count == 0 && Issues.Count == 0 &&
          changes.Roots.All(it => !Sources.CoversFolder(it) && Sources.At(it) == null)) return this;

      var checkoutsAfter = changes.Replacing(_checkouts, currentCheckouts);
      var issuesAfter = Issues.Where(it => !changes.Covers(it.Path)).Concat(currentIssues).ToList().AsReadOnly();

      // A repository boundary can change the namespace representative even for unchanged files.
      // Choose once for the new layout, instead of once for each file of a new worktree.
      if (!_checkouts.SetEquals(checkoutsAfter))
         return new IndexedSources(Sources.Replacing(changes, current), checkoutsAfter, issuesAfter);

      var updated = this;
      foreach (var path in Sources.Paths.Where(changes.Covers).Union(current.Paths, StringComparer.Ordinal))
         updated = updated.AfterEdit(path, current.At(path));

      var sourcesAfter = updated.Sources.WithFolders(changes, current);
      return new IndexedSources(sourcesAfter, updated._files, updated._symbols, checkoutsAfter, issuesAfter);
   }

   public IndexedSources AfterEdit(string path, CSharpDeclarations? declarations, IndexingIssue? issue = null)
   {
      var before = Sources.At(path);
      if (before == declarations && issue == null && !Issues.Any(it => it.Path == path)) return this;

      var filesAfter = _files;
      if (declarations == null) filesAfter = _files.Removing(path);
      else if (before == null) filesAfter = _files.Adding(path);
      var symbolsAfter = _symbols.AfterEdit(path, before ?? CSharpDeclarations.Empty, declarations ?? CSharpDeclarations.Empty, _checkouts);
      var remaining = Issues.Where(it => it.Path != path).ToList();
      if (issue != null) remaining.Add(issue);
      return new IndexedSources(Sources.WithEdit(path, declarations), filesAfter, symbolsAfter, _checkouts, remaining.AsReadOnly());
   }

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

   public string? CheckoutOf(string path) => CheckoutOf(_checkouts, path);

   internal static string? CheckoutOf(HashSet<string> checkouts, string path)
   {
      var roots = checkouts.GetAlternateLookup<ReadOnlySpan<char>>();
      for (var candidate = path.AsSpan(); !candidate.IsEmpty; candidate = Path.GetDirectoryName(candidate))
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
