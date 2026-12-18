namespace Loynks.Indexing;

/// <summary>All contributions to one sname that changed in a batch, including overloads in the same file.</summary>
sealed class SymbolGroupEdit
{
   readonly HashSet<string> _removedFrom = new(StringComparer.Ordinal);
   readonly List<DeclaredSymbol> _added = [];
   int _removed;

   public void Replace(string path, IEnumerable<DeclaredSymbol> before, IEnumerable<DeclaredSymbol> after)
   {
      var removed = before.Count();
      if (removed > 0)
      {
         _removedFrom.Add(path);
         _removed += removed;
      }
      _added.AddRange(after);
   }

   public DeclaredSymbol[] Apply(DeclaredSymbol[] previous)
   {
      var result = new DeclaredSymbol[previous.Length - _removed + _added.Count];
      var write = 0;
      foreach (var symbol in previous)
         if (!_removedFrom.Contains(symbol.FilePath)) result[write++] = symbol;

      _added.CopyTo(result, write);
      return result;
   }
}
