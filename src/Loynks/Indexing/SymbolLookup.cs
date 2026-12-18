using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups declarations by sname so an edit replaces only the groups the file contributed to or now joins.</summary>
sealed class SymbolLookup
{
   readonly ImmutableDictionary<string, Group> _groups;

   // Keep the other declarations for edits, so removing the shortest file promotes the next one.
   readonly record struct Group(DeclaredSymbol[] All, DeclaredSymbol[] Searchable)
   {
      public static Group Create(DeclaredSymbol[] symbols, HashSet<string> checkouts)
      {
         if (symbols.Length < 2 || !symbols.Any(it => it.Declaration.Kind is LinkKind.Namespace))
            return new Group(symbols, symbols);

         var searchable = NamespaceLocations.Select(symbols, path => IndexedSources.CheckoutOf(checkouts, path));
         return new Group(symbols, searchable.ToArray());
      }
   }

   public SymbolLookup(IEnumerable<DeclaredSymbol> symbols, HashSet<string> checkouts) =>
      _groups = symbols.GroupBy(it => it.Declaration.Sname)
                       .ToImmutableDictionary(it => it.Key, it => Group.Create(it.ToArray(), checkouts));

   SymbolLookup(ImmutableDictionary<string, Group> groups) => _groups = groups;

   public IEnumerable<DeclaredSymbol> Matches(string reference, SearchScope scope)
   {
      reference = SpecialMemberReferences.LookupKey(reference);
      if (!_groups.TryGetValue(Sname(reference), out var symbols)) yield break;
      foreach (var symbol in symbols.Searchable)
         if (symbol.Matches(reference) && scope.Contains(symbol.FilePath))
            yield return symbol;
   }

   /// <summary>Look in one sname group without allocating every suffix of a long dotted token.</summary>
   public int QualifiedSuffixLength(ReadOnlySpan<char> reference, SearchScope scope)
   {
      var lastDot = reference.LastIndexOf('.');
      if (lastDot < 1) return 0;
      var sname = reference[(lastDot + 1)..];
      if (!_groups.TryGetValue(sname.ToString(), out var symbols)) return 0;

      var longest = sname.Length;
      foreach (var symbol in symbols.Searchable)
      {
         var length = symbol.MatchingSuffixLength(reference);
         if (length > longest && scope.Contains(symbol.FilePath)) longest = length;
      }
      return longest > sname.Length ? longest : 0;
   }

   public SymbolLookup AfterEdit(string path, CSharpDeclarations before, CSharpDeclarations after, HashSet<string> checkouts)
   {
      if (before == after) return this;
      var original = before.In(path).ToLookup(it => it.Declaration.Sname);
      var replacements = after.In(path).ToLookup(it => it.Declaration.Sname);
      var affected = original.Select(it => it.Key).Union(replacements.Select(it => it.Key));
      var groups = _groups.ToBuilder();
      foreach (var sname in affected)
      {
         if (original[sname].SequenceEqual(replacements[sname])) continue;
         var previous = _groups.TryGetValue(sname, out var group) ? group.All : [];
         var updated = previous.Where(it => it.FilePath != path).Concat(replacements[sname]).ToArray();
         if (updated.Length == 0) groups.Remove(sname);
         else groups[sname] = Group.Create(updated, checkouts);
      }

      return new SymbolLookup(groups.ToImmutable());
   }

   internal static string Sname(string reference) => reference[(reference.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
}
