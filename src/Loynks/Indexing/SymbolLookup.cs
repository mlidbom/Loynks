using System.Collections.Immutable;

namespace Loynks.Indexing;

/// <summary>Groups declarations by sname so an edit replaces only the groups the file contributed to or now joins.</summary>
sealed class SymbolLookup
{
   readonly ImmutableDictionary<string, DeclaredSymbol[]> _groups;

   public SymbolLookup(IEnumerable<DeclaredSymbol> symbols) =>
      _groups = symbols.GroupBy(it => Sname(it.Fname)).ToImmutableDictionary(it => it.Key, it => it.ToArray());

   SymbolLookup(ImmutableDictionary<string, DeclaredSymbol[]> groups) => _groups = groups;

   public IEnumerable<Destination> Matches(string reference, string scope)
   {
      reference = SpecialMemberReferences.LookupKey(reference);
      if (!_groups.TryGetValue(Sname(reference), out var symbols)) yield break;
      foreach (var symbol in symbols)
         if (symbol.Matches(reference) && IndexedSources.ContainsPath(scope, symbol.Destination.FilePath))
            yield return symbol.Destination;
   }

   public SymbolLookup AfterEdit(string path, CSharpDeclarations before, CSharpDeclarations after)
   {
      if (before == after) return this;
      var replacements = after.In(path).ToLookup(it => Sname(it.Fname));
      var affected = before.Fnames.Select(Sname).Union(replacements.Select(it => it.Key));
      var groups = _groups.ToBuilder();
      foreach (var sname in affected)
      {
         var previous = _groups.GetValueOrDefault(sname, []);
         var updated = previous.Where(it => it.Destination.FilePath != path).Concat(replacements[sname]).ToArray();
         if (updated.Length == 0) groups.Remove(sname);
         else groups[sname] = updated;
      }

      return new SymbolLookup(groups.ToImmutable());
   }

   static string Sname(string reference) => reference[(reference.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
}
