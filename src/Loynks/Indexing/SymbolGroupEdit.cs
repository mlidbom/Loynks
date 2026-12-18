namespace Loynks.Indexing;

/// <summary>Collect all changes to one sname before copying any part of its lookup.</summary>
sealed class SymbolGroupEdit(SymbolBlock[] original)
{
   readonly SymbolBlock[] _original = original;
   readonly BlockEdit?[] _edits = new BlockEdit?[Math.Max(1, original.Length)];

   public void Replace(string path, IEnumerable<DeclaredSymbol> before, IEnumerable<DeclaredSymbol> after)
   {
      var index = SymbolBlock.Bucket(path, _edits.Length);
      (_edits[index] ??= new BlockEdit()).Replace(path, before, after);
   }

   public SymbolBlock[] Apply(HashSet<string> checkouts)
   {
      var blocks = new SymbolBlock[_edits.Length];
      var size = 0;
      for (var i = 0; i < blocks.Length; i++)
      {
         if (_edits[i] is { } edit)
         {
            var previous = _original.Length == 0 ? [] : _original[i].All;
            blocks[i] = SymbolBlock.Create(edit.Apply(previous), checkouts);
         }
         else blocks[i] = _original[i];

         size += blocks[i].All.Length;
      }

      if (size == 0) return [];
      return SymbolBlock.NeedsResizing(size, blocks.Length)
         ? SymbolBlock.Partition(blocks.SelectMany(it => it.All).ToArray(), checkouts)
         : blocks;
   }

   sealed class BlockEdit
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
}
