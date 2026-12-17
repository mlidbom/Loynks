namespace Loynks.Indexing;

/// <summary>One completed scan. Lookups can share it without coordinating with the folder walk.</summary>
sealed class IndexedSources(
   IEnumerable<Destination> files,
   IEnumerable<DeclaredSymbol> symbols,
   IReadOnlySet<string> checkouts,
   IReadOnlyList<IndexingIssue> issues)
{
   public static IndexedSources Empty { get; } = new([], [], new HashSet<string>(), []);

   readonly ILookup<string, Destination> _files = files.ToLookup(it => Path.GetFileName(it.FilePath), StringComparer.OrdinalIgnoreCase);
   readonly ILookup<string, DeclaredSymbol> _symbols = symbols.ToLookup(it => SimpleName(it.Fname), StringComparer.Ordinal);

   readonly IReadOnlySet<string> _checkouts = checkouts;

   public IReadOnlyList<IndexingIssue> Issues { get; } = issues;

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

      foreach (var symbol in _symbols[SimpleName(reference)])
         if (symbol.Matches(reference) && ContainsPath(scope, symbol.Destination.FilePath))
            yield return symbol.Destination;
   }

   static string SimpleName(string reference) => reference[(reference.LastIndexOf('.', StringComparison.Ordinal) + 1)..];

   public static bool ContainsPath(string root, string path) =>
      path.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
      (path.Length == root.Length || Path.EndsInDirectorySeparator(root) ||
       path[root.Length] == Path.DirectorySeparatorChar || path[root.Length] == Path.AltDirectorySeparatorChar);
}
