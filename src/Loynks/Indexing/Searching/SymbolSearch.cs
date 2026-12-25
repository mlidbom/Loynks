namespace Loynks.Indexing.Searching;

/// <summary>Finds symbols and namespaces of the included kinds by the names in their fnames.</summary>
sealed class SymbolSearch(SearchedSources sources, Func<LinkKind, bool> includesKind) : NameSearch(sources)
{
   static readonly LinkKind[] KindsWithConstructors =
   [
      new LinkKind.Symbol.Type.Class(), new LinkKind.Symbol.Type.RecordClass(),
      new LinkKind.Symbol.Type.Struct(), new LinkKind.Symbol.Type.RecordStruct()
   ];

   readonly Func<LinkKind, bool> _includesKind = includesKind;

   protected override IEnumerable<NameMatch> FindMatches(string typed, CancellationToken cancellationToken)
   {
      var text = SearchText.ForSymbols(typed);
      var includesConstructors = typed.Contains('(', StringComparison.Ordinal) || !KindsWithConstructors.Any(_includesKind);
      foreach (var symbols in Sources.Snapshot.SymbolsWhere(CanMatch))
      {
         cancellationToken.ThrowIfCancellationRequested();
         foreach (var symbol in symbols.GroupBy(it => (it.Declaration.Fname, it.Declaration.Kind)))
            if (_includesKind(symbol.Key.Kind) && text.Match(SpecialMemberReferences.SearchedFname(symbol.Key.Fname)) is { } quality)
               yield return new SymbolMatch(Sources, quality, symbol.Key.Kind, symbol.Key.Fname, symbol.ToArray());
      }

      bool CanMatch(string sname) => SpecialMemberReferences.IsNamedAfterItsType(sname) ? includesConstructors : text.MatchesName(sname);
   }
}
