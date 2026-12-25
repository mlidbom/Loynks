namespace Loynks.Indexing.Searching;

/// <summary>A file whose path matches, with its copies in the other worktrees of its repository.</summary>
sealed class FileMatch(SearchedSources sources, MatchQuality quality, string repositoryPath, IReadOnlyList<Destination> copies)
   : NameMatch(sources, quality, copies.Any(it => sources.Scope.IsLocal(it.FilePath)), new LinkKind.File(),
               Path.GetFileName(repositoryPath), repositoryPath)
{
   readonly IReadOnlyList<Destination> _copies = copies;

   protected override string? Fname => null;
   protected override IEnumerable<Destination> Destinations => _copies;

   protected override string ShortestReference()
   {
      var path = Places[0].Destinations[0].FilePath;
      var levels = Sources.PathInCheckout(path).Split(Path.DirectorySeparatorChar);
      return ShortestUniqueEnd(levels, levelsInQname: 2, separator: '/')
             ?? (Sources.Scope.IsLocal(path) ? PathFromWorkingDirectory(path) : path);
   }

   protected override bool IsUnique(string reference) =>
      Sources.FilesMatching(reference).ToHashSet().SetEquals(_copies) && !Sources.SymbolsMatching(reference).Any();

   string PathFromWorkingDirectory(string filePath)
   {
      var path = Path.GetRelativePath(Sources.Scope.Directory, filePath).Replace(Path.DirectorySeparatorChar, '/');
      return path.StartsWith("../", StringComparison.Ordinal) ? path : "./" + path;
   }
}
