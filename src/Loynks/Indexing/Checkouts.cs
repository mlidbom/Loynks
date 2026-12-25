namespace Loynks.Indexing;

/// <summary>The checkouts in the watched folders, each with the part of its repository that it contains.</summary>
sealed class Checkouts
{
   readonly Dictionary<string, string> _repositoryPaths;

   public static Checkouts None { get; } = new(new Dictionary<string, string>());

   /// <param name="repositoryPaths">
   /// By the root of each checkout. The same folder has the same repository path in every worktree of a repository.
   /// </param>
   public Checkouts(IReadOnlyDictionary<string, string> repositoryPaths) =>
      _repositoryPaths = new(repositoryPaths, StringComparer.OrdinalIgnoreCase);

   public bool Matches(Checkouts other) =>
      _repositoryPaths.Count == other._repositoryPaths.Count &&
      _repositoryPaths.All(it => StringComparer.OrdinalIgnoreCase.Equals(it.Value, other._repositoryPaths.GetValueOrDefault(it.Key)));

   public Checkouts With(string root, string repositoryPath) =>
      new(new Dictionary<string, string>(_repositoryPaths, StringComparer.OrdinalIgnoreCase) { [root] = repositoryPath });

   public Checkouts Replacing(ChangedFolders changes, Checkouts current)
   {
      var result = new Dictionary<string, string>(_repositoryPaths.Where(it => !changes.Covers(it.Key)), StringComparer.OrdinalIgnoreCase);
      foreach (var (root, repositoryPath) in current._repositoryPaths) result[root] = repositoryPath;
      return new Checkouts(result);
   }

   /// <summary>The root of the innermost checkout around <paramref name="directory"/>.</summary>
   public string? RootOf(ReadOnlySpan<char> directory)
   {
      var roots = _repositoryPaths.GetAlternateLookup<ReadOnlySpan<char>>();
      for (var candidate = directory; !candidate.IsEmpty; candidate = Path.GetDirectoryName(candidate))
         if (roots.TryGetValue(candidate, out var root, out _)) return root;
      return null;
   }

   /// <summary>The root of the checkout around <paramref name="directory"/> that isn't nested in another.</summary>
   public string? OutermostRootOf(ReadOnlySpan<char> directory)
   {
      string? outermost = null;
      for (var root = RootOf(directory); root != null; root = RootOf(Path.GetDirectoryName(root.AsSpan()))) outermost = root;
      return outermost;
   }

   /// <summary>Equal for the copies of a file in the worktrees of one repository. Outside Git, the path of the file.</summary>
   public string RepositoryPathOf(string filePath) =>
      RootOf(Path.GetDirectoryName(filePath.AsSpan())) is { } root
         ? Path.Join(_repositoryPaths[root], filePath.AsSpan(root.Length))
         : filePath;
}
