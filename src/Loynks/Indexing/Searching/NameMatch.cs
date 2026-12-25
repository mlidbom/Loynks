namespace Loynks.Indexing.Searching;

/// <summary>A file or symbol whose name matches, in all the checkouts where it was found. The best match sorts first.</summary>
abstract class NameMatch(SearchedSources sources, MatchQuality quality, bool isLocal, LinkKind kind, string name, string qualifiedName)
   : IComparable<NameMatch>
{
   readonly MatchQuality _quality = quality;
   readonly bool _isLocal = isLocal;
   readonly string _name = name;
   readonly string _qualifiedName = qualifiedName;

   protected SearchedSources Sources { get; } = sources;
   protected LinkKind Kind { get; } = kind;

   protected abstract string? Fname { get; }
   protected abstract IEnumerable<Destination> Destinations { get; }

   protected IReadOnlyList<SearchHitPlace> Places => field ??=
      Destinations.OrderBy(it => it.FilePath, StringComparer.OrdinalIgnoreCase)
                  .ThenBy(it => it.Position?.Line)
                  .ThenBy(it => it.Position?.Column)
                  .GroupBy(it => Sources.Origins.Of(it.FilePath))
                  .OrderByDescending(it => it.Key.IsLocal)
                  .ThenBy(it => it.Key.Root, StringComparer.OrdinalIgnoreCase)
                  .Select(it => new SearchHitPlace(it.Key.Root!, it.Key.IsLocal, it.ToArray()))
                  .ToArray();

   public SearchHit ToHit() => new(ShortestReference(), Kind, Fname, Places);

   /// <summary>The shortest reference from the qname on that <see cref="IsUnique"/>.</summary>
   protected abstract string ShortestReference();

   /// <summary>Whether <paramref name="reference"/> links to nothing but this file or symbol.</summary>
   protected abstract bool IsUnique(string reference);

   /// <summary>The fewest of the last <paramref name="levels"/> that make a unique reference, or null when not even all of them do.</summary>
   protected string? ShortestUniqueEnd(string[] levels, int levelsInQname, char separator)
   {
      for (var count = Math.Min(levelsInQname, levels.Length); count <= levels.Length; count++)
      {
         var reference = string.Join(separator, levels[^count..]);
         if (IsUnique(reference)) return reference;
      }
      return null;
   }

   public int CompareTo(NameMatch? other)
   {
      if (other is null) return 1;
      var order = Rank.CompareTo(other.Rank);
      if (order == 0) order = ShortestFirst.Compare(_name, other._name);
      return order != 0 ? order : ShortestFirst.Compare(_qualifiedName, other._qualifiedName);
   }

   (MatchQuality, bool, int) Rank => (_quality, !_isLocal, KindOrder);

   int KindOrder => Kind switch
   {
      LinkKind.Symbol.Member => 1,
      LinkKind.Namespace     => 2,
      _                      => 0
   };

   static readonly IComparer<string> ShortestFirst =
      Comparer<string>.Create((one, other) => one.Length != other.Length ? one.Length.CompareTo(other.Length)
                                                                         : StringComparer.OrdinalIgnoreCase.Compare(one, other));
}
