namespace Loynks.Indexing;

/// <summary>Drawing a link needs its kinds. Only a click needs the per-file symbol destinations.</summary>
readonly record struct ReferenceMatches(IEnumerable<Destination> Files, IEnumerable<DeclaredSymbol> Symbols)
{
   public IReadOnlyList<LinkKind> Kinds()
   {
      // Most words have no match. Even a large group of overloads normally needs just one icon.
      List<LinkKind>? kinds = null;
      foreach (var file in Files) Add(file.Kind);
      foreach (var symbol in Symbols) Add(symbol.Declaration.Kind);
      return kinds ?? [];

      void Add(LinkKind kind)
      {
         kinds ??= [];
         if (!kinds.Contains(kind)) kinds.Add(kind);
      }
   }

   public IEnumerable<Destination> Destinations(Func<string, string?> rootOf)
   {
      foreach (var file in Files) yield return file;
      foreach (var symbol in NamespaceLocations.Select(Symbols, rootOf))
         yield return symbol.Declaration.At(symbol.FilePath);
   }
}
