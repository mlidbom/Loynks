using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups declarations by sname so an edit replaces only the groups the file contributed to or now joins.</summary>
sealed class SymbolLookup
{
   readonly ImmutableDictionary<string, Group> _groups;

   // A click sees one namespace representative per checkout even when the group
   // spans many blocks. Unchanged blocks have already selected their contenders.
   readonly record struct Group(SymbolBlock[] Blocks, DeclaredSymbol[] Namespaces)
   {
      public static Group Create(SymbolBlock[] blocks)
      {
         NamespaceLocations? chosen = null;
         foreach (var block in blocks)
            if (block.Namespaces != null) (chosen ??= new NamespaceLocations()).Include(block.Namespaces);
         return new Group(blocks, chosen?.Symbols.ToArray() ?? []);
      }

      public IEnumerable<DeclaredSymbol[]> SearchableBlocks()
      {
         foreach (var block in Blocks)
            if (block.Direct.Length > 0) yield return block.Direct;

         if (Namespaces.Length > 0) yield return Namespaces;
      }

      public IEnumerable<DeclaredSymbol> SearchableSymbols() => SearchableBlocks().SelectMany(it => it);
   }

   public SymbolLookup(IEnumerable<DeclaredSymbol> symbols, Checkouts checkouts) =>
      _groups = symbols.GroupBy(it => it.Declaration.Sname)
                       .ToImmutableDictionary(it => it.Key, it => Group.Create(SymbolBlock.Partition(it.ToArray(), checkouts)));

   SymbolLookup(ImmutableDictionary<string, Group> groups) => _groups = groups;

   public IEnumerable<DeclaredSymbol> Matches(string reference, SearchScope scope)
   {
      reference = SpecialMemberReferences.LookupKey(reference);
      if (!_groups.TryGetValue(Sname(reference), out var group)) yield break;
      foreach (var block in group.SearchableBlocks())
      foreach (var symbol in block)
         if (symbol.Matches(reference) && scope.Contains(symbol.FilePath))
            yield return symbol;
   }

   /// <summary>The symbols with each sname that <paramref name="includesSname"/> accepts, one sequence of blocks per sname.</summary>
   public IEnumerable<IEnumerable<DeclaredSymbol[]>> GroupsWhere(Func<string, bool> includesSname)
   {
      foreach (var (sname, group) in _groups)
         if (includesSname(sname)) yield return group.SearchableBlocks();
   }

   public bool DeclaresType(string fname) =>
      _groups.TryGetValue(Sname(fname), out var group) &&
      group.SearchableSymbols().Any(it => it.Declaration.Kind is LinkKind.Symbol.Type && it.Declaration.Fname == fname);

   /// <summary>Look in one sname group without allocating every suffix of a long dotted token.</summary>
   public int QualifiedSuffixLength(ReadOnlySpan<char> reference, SearchScope scope)
   {
      var lastDot = reference.LastIndexOf('.');
      if (lastDot < 1) return 0;
      var sname = reference[(lastDot + 1)..];
      if (!_groups.TryGetValue(sname.ToString(), out var group)) return 0;

      var longest = sname.Length;
      foreach (var block in group.SearchableBlocks())
      foreach (var symbol in block)
      {
         var length = symbol.MatchingSuffixLength(reference);
         if (length > longest && scope.Contains(symbol.FilePath)) longest = length;
      }
      return longest > sname.Length ? longest : 0;
   }

   public SymbolLookup AfterEdits(IEnumerable<string> paths, SourceFiles before, SourceFiles after,
                                  Checkouts checkouts)
   {
      var edits = new Dictionary<string, SymbolGroupEdit>(StringComparer.Ordinal);
      foreach (var path in paths)
      {
         var oldFile = before.At(path) ?? CSharpDeclarations.Empty;
         var newFile = after.At(path) ?? CSharpDeclarations.Empty;
         if (oldFile == newFile) continue;

         var original = oldFile.In(path).ToLookup(it => it.Declaration.Sname);
         var replacements = newFile.In(path).ToLookup(it => it.Declaration.Sname);
         foreach (var sname in original.Select(it => it.Key).Union(replacements.Select(it => it.Key)))
         {
            if (original[sname].SequenceEqual(replacements[sname])) continue;
            if (!edits.TryGetValue(sname, out var edit))
            {
               edit = new SymbolGroupEdit(_groups.TryGetValue(sname, out var group) ? group.Blocks : []);
               edits.Add(sname, edit);
            }
            edit.Replace(path, original[sname], replacements[sname]);
         }
      }

      if (edits.Count == 0) return this;
      var groups = _groups.ToBuilder();
      foreach (var (sname, edit) in edits)
      {
         var updated = edit.Apply(checkouts);
         if (updated.Length == 0) groups.Remove(sname);
         else groups[sname] = Group.Create(updated);
      }
      return new SymbolLookup(groups.ToImmutable());
   }

   //bug: The last dot in a conversion to a qualified type, such as "explicit operator Other.Thing", is within that type.
   //     Its sname is then "Thing", so a search for "explicit" ranks it as if only its qualifier matched.
   internal static string Sname(string reference) => reference[(reference.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
}
