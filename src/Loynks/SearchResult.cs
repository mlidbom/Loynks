namespace Loynks;

/// <summary>The best hits of a search such as <see cref="ILinkContext.SearchSymbolsAsync"/>.</summary>
/// <param name="Hits">At most the requested number of hits, best first.</param>
/// <param name="TotalCount">How many hits there are, including those left out of <paramref name="Hits"/>.</param>
public sealed record SearchResult(IReadOnlyList<SearchHit> Hits, int TotalCount);
