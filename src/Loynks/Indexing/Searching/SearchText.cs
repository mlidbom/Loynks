namespace Loynks.Indexing.Searching;

/// <summary>
/// What was typed to find a file or symbol by its name or its qualifier: the folders, or the namespaces and types, before the
/// name. It matches anywhere in them, or at the starts of their words.<br/>
/// In <c>Ment.PowP</c> and <c>Mentions/PowP</c> the last name is the one to find, and the qualifier typed before it narrows
/// the search.
/// </summary>
/// <remarks>
/// Remembers how each qualifier matches, since most names share theirs with many others, and how the latest name does. The
/// latest qualifier is kept beside the others, since the members of a type follow each other. Use it for one search.
/// </remarks>
sealed class SearchText
{
   readonly char _separator;
   readonly string _text;
   readonly SearchText? _qualifier;
   readonly string _name;
   readonly int _lettersInName;
   readonly TypedLetters _letters;
   readonly Dictionary<string, QualifierMatch> _knownQualifiers = new(StringComparer.Ordinal);
   (string Qualifier, QualifierMatch Match) _latestQualifier;
   (string Name, LastNameMatch Match) _latestName;

   /// <param name="Quality">How well it matches the typed qualifier, or null when it doesn't.</param>
   /// <param name="HasWholeText">Whether the whole text matches it, without the name after it.</param>
   /// <param name="Letters">How many letters match it, counted from the first.</param>
   readonly record struct QualifierMatch(MatchQuality? Quality, bool HasWholeText, int Letters);

   /// <param name="Quality">How well it matches the last typed name, or null when it doesn't.</param>
   /// <param name="Letters">How many letters match it, counted from the last.</param>
   readonly record struct LastNameMatch(MatchQuality? Quality, int Letters);

   SearchText(char separator, string[] levels)
   {
      _separator = separator;
      _text = string.Join(separator, levels);
      _qualifier = levels.Length > 1 ? new SearchText(separator, levels[..^1]) : null;
      _name = levels[^1];
      _lettersInName = _name.Count(char.IsLetterOrDigit);
      _letters = new TypedLetters(_text, separator);
      _latestQualifier = ("", MatchNewQualifier(""));
      _latestName = ("", MatchNewName(""));
   }

   public static SearchText ForSymbols(string typed) => Create('.', typed.Trim().Split('.'));

   public static SearchText ForFiles(string typed)
   {
      var levels = typed.Trim().Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
      return Create(Path.DirectorySeparatorChar, [.. levels[..^1].Where(it => it is not ("." or "..")), levels[^1]]);
   }

   static SearchText Create(char separator, string[] levels) => new(separator, [.. levels[..^1].Where(it => it.Length > 0), levels[^1]]);

   public MatchQuality? Match(ReadOnlySpan<char> qualifiedName)
   {
      var nameStart = qualifiedName.LastIndexOf(_separator) + 1;
      var qualifier = MatchQualifier(qualifiedName[..nameStart]);
      var name = MatchName(qualifiedName[nameStart..]);

      if (qualifier.Quality is { } narrowed && name.Quality is { } found) return Worst(narrowed, found);
      if (qualifier.HasWholeText) return MatchQuality.Qualifier;
      return _letters.AreCoveredBy(qualifier.Letters, name.Letters) ? MatchQuality.QualifierAndName : null;
   }

   /// <param name="qualifier">With the separator after it.</param>
   QualifierMatch MatchQualifier(ReadOnlySpan<char> qualifier)
   {
      if (qualifier.SequenceEqual(_latestQualifier.Qualifier)) return _latestQualifier.Match;
      var known = _knownQualifiers.GetAlternateLookup<ReadOnlySpan<char>>();
      if (!known.TryGetValue(qualifier, out var spelling, out var match))
         _knownQualifiers.Add(spelling = qualifier.ToString(), match = MatchNewQualifier(qualifier));
      _latestQualifier = (spelling, match);
      return match;
   }

   QualifierMatch MatchNewQualifier(ReadOnlySpan<char> qualifier)
   {
      var letters = _letters.CountFirstIn(qualifier);
      var hasWholeText = qualifier.Contains(_text, StringComparison.OrdinalIgnoreCase) || _letters.AreCoveredBy(letters, 0);
      return new QualifierMatch(Narrow(qualifier), hasWholeText, letters);
   }

   MatchQuality? Narrow(ReadOnlySpan<char> qualifier)
   {
      if (_qualifier == null) return MatchQuality.WholeName;
      if (qualifier.IsEmpty || _qualifier.Match(qualifier[..^1]) is not { } quality) return null;
      // One that leaves out levels before the name is as good as one that matches by the starts of its words.
      return quality < MatchQuality.WordsInName ? quality : MatchQuality.WordsInName;
   }

   LastNameMatch MatchName(ReadOnlySpan<char> name)
   {
      if (!name.SequenceEqual(_latestName.Name)) _latestName = (name.ToString(), MatchNewName(name));
      return _latestName.Match;
   }

   LastNameMatch MatchNewName(ReadOnlySpan<char> name)
   {
      var letters = _letters.CountLastIn(name);
      return new LastNameMatch(QualityOf(name), letters);

      MatchQuality? QualityOf(ReadOnlySpan<char> name)
      {
         if (name.StartsWith(_name, StringComparison.OrdinalIgnoreCase))
            return name.Length == _name.Length ? MatchQuality.WholeName : MatchQuality.StartOfName;
         if (name.Contains(_name, StringComparison.OrdinalIgnoreCase)) return MatchQuality.InName;
         return _lettersInName > 0 && letters >= _lettersInName ? MatchQuality.WordsInName : null;
      }
   }

   static MatchQuality Worst(MatchQuality one, MatchQuality other) => one > other ? one : other;
}
