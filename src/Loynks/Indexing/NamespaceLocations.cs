namespace Loynks.Indexing;

/// <summary>One place to open each namespace in each checkout. Other symbols keep every declaration.</summary>
static class NamespaceLocations
{
   public static IEnumerable<DeclaredSymbol> Select(IEnumerable<DeclaredSymbol> symbols, Func<string, string?> rootOf)
   {
      Dictionary<(string Root, string Fname), DeclaredSymbol>? chosen = null;
      foreach (var symbol in symbols)
      {
         // Outside Git the search root depends on the caller's directory. Keep those
         // declarations until the query tells us which folders it covers.
         if (symbol.Declaration.Kind is not LinkKind.Namespace || rootOf(symbol.FilePath) is not { } root)
         {
            yield return symbol;
            continue;
         }

         chosen ??= [];
         var key = (root, symbol.Declaration.Fname);
         if (!chosen.TryGetValue(key, out var previous) || symbol.Precedes(previous))
            chosen[key] = symbol;
      }

      if (chosen != null)
         foreach (var symbol in chosen.Values) yield return symbol;
   }
}
