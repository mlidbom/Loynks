namespace Loynks.Indexing;

/// <summary>One place to open each namespace in each checkout.</summary>
sealed class NamespaceLocations
{
   readonly Dictionary<(string Root, string Fname), DeclaredSymbol> _chosen = [];

   public void Include(string root, DeclaredSymbol symbol)
   {
      var key = (root, symbol.Declaration.Fname);
      if (!_chosen.TryGetValue(key, out var previous) || symbol.Precedes(previous))
         _chosen[key] = symbol;
   }

   public void Include(NamespaceLocations other)
   {
      foreach (var (key, symbol) in other._chosen) Include(key.Root, symbol);
   }

   public IEnumerable<DeclaredSymbol> Symbols => _chosen.Values;

   public static IEnumerable<DeclaredSymbol> Select(IEnumerable<DeclaredSymbol> symbols, Func<string, string?> rootOf)
   {
      NamespaceLocations? chosen = null;
      foreach (var symbol in symbols)
      {
         if (symbol.Declaration.Kind is LinkKind.Namespace && rootOf(symbol.FilePath) is { } root)
            (chosen ??= new NamespaceLocations()).Include(root, symbol);
         else yield return symbol;
      }

      if (chosen != null)
         foreach (var symbol in chosen.Symbols) yield return symbol;
   }
}
