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
      foreach (var sname in FindSnames())
      {
         cancellationToken.ThrowIfCancellationRequested();
         foreach (var symbol in Sources.Snapshot.SymbolsWithSname(sname).GroupBy(it => (it.Declaration.Fname, it.Declaration.Kind)))
            if (Match(symbol.Key.Fname, symbol.Key.Kind) is { } quality)
               yield return new SymbolMatch(Sources, quality, symbol.Key.Kind, symbol.Key.Fname, symbol.ToArray());
      }

      // The declarations of one file are close together in memory. Reading them in that order rules out the many that don't
      // match much faster than reading all the symbols with each sname.
      HashSet<string> FindSnames()
      {
         var snames = new HashSet<string>(StringComparer.Ordinal);
         foreach (var file in Sources.Snapshot.Sources.DistinctContents)
         {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var symbol in file.Declarations)
               if (Match(symbol.Fname, symbol.Kind) != null) snames.Add(symbol.Sname);
         }
         return snames;
      }

      MatchQuality? Match(string fname, LinkKind kind)
      {
         if (!_includesKind(kind)) return null;
         if (!SpecialMemberReferences.IsNamedAfterItsType(fname)) return text.Match(fname);
         return includesConstructors ? text.Match(SpecialMemberReferences.SearchedFname(fname)) : null;
      }
   }
}
