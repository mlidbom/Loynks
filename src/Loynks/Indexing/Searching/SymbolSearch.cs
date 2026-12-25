namespace Loynks.Indexing.Searching;

/// <summary>Finds symbols and namespaces of the included kinds by their fnames.</summary>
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
      var matches = new RecentMatches(Match);
      foreach (var blocks in Sources.Snapshot.SymbolsWhere(it => includesConstructors || !SpecialMemberReferences.IsNamedAfterItsType(it)))
      {
         cancellationToken.ThrowIfCancellationRequested();
         foreach (var symbol in Matching(blocks).GroupBy(it => (it.Declaration.Fname, it.Declaration.Kind)))
            yield return new SymbolMatch(Sources, matches.QualityOf(symbol.First().Declaration)!.Value, symbol.Key.Kind, symbol.Key.Fname,
                                         symbol.ToArray());
      }

      IReadOnlyList<DeclaredSymbol> Matching(IEnumerable<DeclaredSymbol[]> blocks)
      {
         List<DeclaredSymbol>? matching = null;
         foreach (var block in blocks)
         foreach (var symbol in block)
            if (matches.QualityOf(symbol.Declaration) != null) (matching ??= []).Add(symbol);
         return matching ?? [];
      }

      MatchQuality? Match(CSharpDeclarations.Declaration symbol) =>
         _includesKind(symbol.Kind) ? text.Match(SpecialMemberReferences.SearchedFname(symbol.Fname)) : null;
   }
}
