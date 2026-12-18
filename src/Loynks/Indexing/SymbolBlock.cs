namespace Loynks.Indexing;

/// <summary>
/// A small sname group fits in one block. Larger groups split by file path so a file and
/// its overloads change together, leaving the other blocks shared with earlier snapshots.
/// </summary>
readonly record struct SymbolBlock(DeclaredSymbol[] All, DeclaredSymbol[] Direct, NamespaceLocations? Namespaces)
{
   // Aim for 4 KiB of path/declaration pairs per block on x64. Leave room for growth and
   // shrinkage so a group near a boundary doesn't keep moving back and forth.
   const int TargetSize = 256;

   public static int Bucket(string path, int count) =>
      count == 1 ? 0 : (int)((uint)StringComparer.Ordinal.GetHashCode(path) % (uint)count);

   public static bool NeedsResizing(int size, int blocks) =>
      size > blocks * (TargetSize * 2) || blocks > 1 && size < blocks * (TargetSize / 2);

   public static SymbolBlock[] Partition(DeclaredSymbol[] symbols, HashSet<string> checkouts)
   {
      if (symbols.Length <= TargetSize * 2) return [Create(symbols, checkouts)];
      var count = (symbols.Length + TargetSize - 1) / TargetSize;
      var buckets = symbols.ToLookup(symbol => Bucket(symbol.FilePath, count));
      var blocks = new SymbolBlock[count];
      for (var i = 0; i < count; i++) blocks[i] = Create(buckets[i].ToArray(), checkouts);
      return blocks;
   }

   public static SymbolBlock Create(DeclaredSymbol[] symbols, HashSet<string> checkouts)
   {
      NamespaceLocations? namespaces = null;
      List<DeclaredSymbol>? direct = null;
      for (var i = 0; i < symbols.Length; i++)
      {
         var symbol = symbols[i];
         // Outside Git the search root depends on the caller's directory. Keep those
         // declarations until a query tells us which folders it covers.
         if (symbol.Declaration.Kind is LinkKind.Namespace &&
             IndexedSources.CheckoutOf(checkouts, Path.GetDirectoryName(symbol.FilePath.AsSpan())) is { } root)
         {
            if (namespaces == null)
            {
               namespaces = new NamespaceLocations();
               direct = [.. symbols.AsSpan(0, i)];
            }
            namespaces.Include(root, symbol);
         }
         else direct?.Add(symbol);
      }
      return new SymbolBlock(symbols, direct?.ToArray() ?? symbols, namespaces);
   }
}
