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

   public IReadOnlyList<Destination> Destinations(Func<string, string?> rootOf)
   {
      var found = new List<Destination>();
      foreach (var file in Files) found.Add(file);
      foreach (var symbol in NamespaceLocations.Select(Symbols, rootOf))
         found.Add(symbol.Declaration.At(symbol.FilePath));
      return found;
   }
}
