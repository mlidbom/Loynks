namespace Loynks.Indexing.Searching;

/// <summary>What was typed to find a file or symbol. In <c>Ment.PowP</c> and <c>Mentions/PowP</c> the last name is the one to find.</summary>
sealed class SearchText
{
   readonly char _separator;
   readonly TypedName[] _qualifiersFromTheLast;
   readonly TypedName _name;

   SearchText(char separator, string[] names)
   {
      _separator = separator;
      _qualifiersFromTheLast = names.SkipLast(1).Where(it => it.Length > 0).Select(it => new TypedName(it)).Reverse().ToArray();
      _name = new TypedName(names[^1]);
   }

   public static SearchText ForSymbols(string typed) => new('.', typed.Trim().Split('.'));

   public static SearchText ForFiles(string typed)
   {
      var names = typed.Trim().Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
      return new SearchText(Path.DirectorySeparatorChar, [.. names[..^1].Where(it => it is not ("." or "..")), names[^1]]);
   }

   public bool MatchesName(string name) => _name.Match(name) != null;

   /// <summary>Levels can be left out between the names, as in <c>Shop.Save</c> for <c>Shop.Sales.Order.Save</c>.</summary>
   public MatchQuality? Match(string qualifiedName)
   {
      var remaining = qualifiedName.AsSpan();
      if (_name.Match(TakeLastLevel(ref remaining)) is not { } worst) return null;
      foreach (var qualifier in _qualifiersFromTheLast)
      {
         if (MatchClosestLevel(qualifier, ref remaining) is not { } quality) return null;
         if (quality > worst) worst = quality;
      }
      return worst;
   }

   /// <summary>Takes levels from the end until one matches. A match is worse when others were left out before it.</summary>
   MatchQuality? MatchClosestLevel(TypedName qualifier, ref ReadOnlySpan<char> remaining)
   {
      for (var isNextLevel = true; !remaining.IsEmpty; isNextLevel = false)
         if (qualifier.Match(TakeLastLevel(ref remaining)) is { } quality)
            return isNextLevel ? quality : MatchQuality.WordStarts;
      return null;
   }

   ReadOnlySpan<char> TakeLastLevel(ref ReadOnlySpan<char> remaining)
   {
      var separator = remaining.LastIndexOf(_separator);
      var last = remaining[(separator + 1)..];
      remaining = remaining[..Math.Max(0, separator)];
      return last;
   }
}
