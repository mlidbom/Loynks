namespace Loynks.Indexing.Searching;

/// <summary>A symbol or namespace whose fname matches, with its declarations in every checkout.</summary>
sealed class SymbolMatch(SearchedSources sources, MatchQuality quality, LinkKind kind, string fname, IReadOnlyList<DeclaredSymbol> declarations)
   : NameMatch(sources, quality, declarations.Any(it => sources.Scope.IsLocal(it.FilePath)), kind,
               SymbolLookup.Sname(SpecialMemberReferences.SearchedFname(fname)), fname)
{
   readonly string _fname = fname;
   readonly IReadOnlyList<DeclaredSymbol> _declarations = declarations;

   protected override string Fname => SpecialMemberReferences.Spelling(_fname);

   protected override IEnumerable<Destination> Destinations =>
      NamespaceLocations.Select(_declarations, it => Sources.Origins.Of(it).Root).Select(it => it.Declaration.At(it.FilePath));

   protected override string ShortestReference()
   {
      var levels = _fname.Split('.');
      return SpecialMemberReferences.Spelling(ShortestUniqueEnd(levels, LevelsInQname(levels), separator: '.') ?? _fname);
   }

   protected override bool IsUnique(string reference) =>
      Sources.SymbolsMatching(reference).All(it => it.Declaration.Fname == _fname) && !Sources.FilesMatching(reference).Any();

   /// <summary>
   /// A nested type is qualified by all the types around it, and anything else by one level. The last level of a constructor
   /// already names its type.
   /// </summary>
   int LevelsInQname(string[] levels)
   {
      return Kind switch
      {
         LinkKind.Symbol.Member.Constructor => 1,
         LinkKind.Symbol.Type               => 1 + Math.Max(1, CountTypesAround()),
         _                                  => 2
      };

      int CountTypesAround() =>
         Enumerable.Range(1, levels.Length - 1).TakeWhile(it => Sources.Snapshot.DeclaresType(string.Join('.', levels[..^it]))).Count();
   }
}
