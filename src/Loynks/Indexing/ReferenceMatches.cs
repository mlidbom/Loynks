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

   public IReadOnlyList<Destination> Destinations(IndexedSources snapshot)
   {
      var found = new List<Destination>();
      foreach (var file in Files) found.Add(file);
      Dictionary<(string? Checkout, string Fname), DeclaredSymbol>? namespaces = null;
      foreach (var symbol in Symbols)
      {
         if (symbol.Declaration.Kind is not LinkKind.Namespace)
         {
            found.Add(symbol.Declaration.At(symbol.FilePath));
            continue;
         }

         namespaces ??= [];
         var key = (snapshot.CheckoutOf(symbol.FilePath), symbol.Declaration.Fname);
         if (!namespaces.TryGetValue(key, out var previous) || symbol.Precedes(previous))
            namespaces[key] = symbol;
      }

      if (namespaces != null)
         foreach (var symbol in namespaces.Values) found.Add(symbol.Declaration.At(symbol.FilePath));
      return found;
   }
}
