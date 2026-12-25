namespace Loynks.Indexing.Searching;

/// <summary>Finds files or symbols by the names in a typed text, the best matches first.</summary>
abstract class NameSearch(SearchedSources sources)
{
   protected SearchedSources Sources { get; } = sources;

   public SearchResult Find(string typed, int maxHits, CancellationToken cancellationToken)
   {
      var matches = FindMatches(typed, cancellationToken).ToList();
      return new SearchResult(matches.Order().Take(maxHits).Select(CreateHit).ToArray(), matches.Count);

      SearchHit CreateHit(NameMatch match)
      {
         cancellationToken.ThrowIfCancellationRequested();
         return match.ToHit();
      }
   }

   protected abstract IEnumerable<NameMatch> FindMatches(string typed, CancellationToken cancellationToken);
}
