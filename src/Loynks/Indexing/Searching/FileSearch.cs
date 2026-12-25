namespace Loynks.Indexing.Searching;

/// <summary>Finds files by their absolute paths.</summary>
sealed class FileSearch(SearchedSources sources) : NameSearch(sources)
{
   protected override IEnumerable<NameMatch> FindMatches(string typed, CancellationToken cancellationToken)
   {
      var text = SearchText.ForFiles(typed);
      foreach (var files in Sources.Snapshot.FilesByFilename)
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (!files.Any(it => text.Match(it.FilePath) != null)) continue;
         // The path differs between the checkouts, so not all copies have to match.
         foreach (var copies in files.GroupBy(it => Sources.Snapshot.Checkouts.RepositoryPathOf(it.FilePath), StringComparer.OrdinalIgnoreCase))
            if (copies.Min(it => text.Match(it.FilePath)) is { } quality)
               yield return new FileMatch(Sources, quality, copies.Key, copies.ToArray());
      }
   }
}
