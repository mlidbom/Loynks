namespace Loynks.Indexing;

/// <summary>One completed scan. Lookups can share it without coordinating with the folder walk.</summary>
sealed class IndexedSources(
   SourceFiles sources,
   ILookup<string, Destination> files,
   SymbolLookup symbols,
   IReadOnlySet<string> checkouts,
   IReadOnlyList<IndexingIssue> issues)
{
   public static IndexedSources Empty { get; } = new(SourceFiles.Empty, new HashSet<string>(), []);

   IndexedSources(SourceFiles sources, IReadOnlySet<string> checkouts, IReadOnlyList<IndexingIssue> issues)
      : this(sources, sources.Files.ToLookup(it => Path.GetFileName(it.FilePath), StringComparer.OrdinalIgnoreCase),
             new SymbolLookup(sources.Symbols), checkouts, issues) {}

   readonly ILookup<string, Destination> _files = files;
   readonly SymbolLookup _symbols = symbols;
   readonly IReadOnlySet<string> _checkouts = checkouts;

   public SourceFiles Sources { get; } = sources;
   public IReadOnlyList<IndexingIssue> Issues { get; } = issues;

   public IndexedSources UpdatedWith(SourceFiles newFiles, IReadOnlySet<string> newCheckouts, IReadOnlyList<IndexingIssue> newIssues) =>
      _checkouts.SetEquals(newCheckouts) && Issues.SequenceEqual(newIssues) && Sources.HasSameContentsAs(newFiles)
         ? this
         : new IndexedSources(newFiles, newCheckouts, newIssues);

   public IndexedSources AfterEdit(string path, CSharpDeclarations declarations, IndexingIssue? issue)
   {
      var before = Sources.At(path)!;
      if (before == declarations && issue == null && Issues.Count == 0) return this;

      var remaining = Issues.Where(it => it.Path != path).ToList();
      if (issue != null) remaining.Add(issue);
      return new IndexedSources(Sources.WithEdit(path, declarations), _files, _symbols.AfterEdit(path, before, declarations),
                                _checkouts, remaining.AsReadOnly());
   }

   /// <summary>
   /// Returns the files whose declarations may change what links in a view. A change to the set of paths or
   /// checkouts can affect absolute paths or scopes anywhere, so <see langword="null"/> means every view.
   /// </summary>
   public IReadOnlyList<string>? PathsWithChangedReferences(IndexedSources previous, IEnumerable<string>? editedPaths)
   {
      if (editedPaths == null && (!_checkouts.SetEquals(previous._checkouts) || !Sources.HasSamePathsAs(previous.Sources)))
         return null;

      return (editedPaths ?? Sources.Paths)
         .Where(path => Sources.At(path) is { } current && !current.MatchesSameReferencesAs(previous.Sources.At(path)!))
         .ToArray();
   }

   public string ScopeOf(string directory)
   {
      for (var candidate = directory; candidate != null; candidate = Path.GetDirectoryName(candidate))
         if (_checkouts.Contains(candidate)) return candidate;
      return directory;
   }

   public IEnumerable<Destination> Matches(string reference, string directory, string scope)
   {
      var filename = Path.GetFileName(reference);
      if (filename.Length != reference.Length)
      {
         var path = Path.GetFullPath(reference, directory);
         if (!Path.IsPathFullyQualified(reference) && !ContainsPath(scope, path)) yield break;
         foreach (var file in _files[filename])
            if (string.Equals(file.FilePath, path, StringComparison.OrdinalIgnoreCase))
               yield return file;
         yield break;
      }

      foreach (var file in _files[filename])
         if (ContainsPath(scope, file.FilePath)) yield return file;

      foreach (var destination in _symbols.Matches(reference, scope)) yield return destination;
   }

   public static bool ContainsPath(string root, string path) =>
      path.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
      (path.Length == root.Length || Path.EndsInDirectorySeparator(root) ||
       path[root.Length] == Path.DirectorySeparatorChar || path[root.Length] == Path.AltDirectorySeparatorChar);
}
