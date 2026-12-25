namespace Loynks.Indexing.Searching;

/// <summary>Finds files by their filenames and the folders they are in.</summary>
sealed class FileSearch(SearchedSources sources) : NameSearch(sources)
{
   protected override IEnumerable<NameMatch> FindMatches(string typed, CancellationToken cancellationToken)
   {
      var text = SearchText.ForFiles(typed);
      foreach (var copies in Sources.Snapshot.FilesWhere(MatchesName).GroupBy(RepositoryPathOf, StringComparer.OrdinalIgnoreCase))
         if (BestQualityOf(copies) is { } quality)
            yield return new FileMatch(Sources, quality, copies.Key, copies.ToArray());

      // A worktree nested in another has a longer path there, so not all copies have to match.
      MatchQuality? BestQualityOf(IEnumerable<Destination> copies) => copies.Min(it => text.Match(Sources.PathInCheckout(it.FilePath)));

      bool MatchesName(string filename)
      {
         cancellationToken.ThrowIfCancellationRequested();
         return text.MatchesName(filename);
      }
   }

   string RepositoryPathOf(Destination file) => Sources.Snapshot.Checkouts.RepositoryPathOf(file.FilePath);
}
