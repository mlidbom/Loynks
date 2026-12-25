namespace Loynks.Indexing.Searching;

/// <summary>Finds symbols and namespaces by the names in their fnames.</summary>
sealed class SymbolSearch(SearchedSources sources) : NameSearch(sources)
{
   protected override IEnumerable<NameMatch> FindMatches(string typed, CancellationToken cancellationToken)
   {
      var text = SearchText.ForSymbols(typed);
      var includesConstructors = typed.Contains('(', StringComparison.Ordinal);
      foreach (var symbols in Sources.Snapshot.SymbolsWhere(CanMatch))
      {
         cancellationToken.ThrowIfCancellationRequested();
         foreach (var symbol in symbols.GroupBy(it => (it.Declaration.Fname, it.Declaration.Kind)))
            if (text.Match(SpecialMemberReferences.SearchedFname(symbol.Key.Fname)) is { } quality)
               yield return new SymbolMatch(Sources, quality, symbol.Key.Kind, symbol.Key.Fname, symbol.ToArray());
      }

      bool CanMatch(string sname) => SpecialMemberReferences.IsNamedAfterItsType(sname) ? includesConstructors : text.MatchesName(sname);
   }
}
