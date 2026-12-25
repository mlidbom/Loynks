namespace Loynks.Indexing.Searching;

/// <summary>
/// One name in a <see cref="SearchText"/>. Each letter continues a word of the name it matches, or starts a later word,
/// so that <c>PowP</c> and <c>powpi</c> match <c>PowPicker</c>.
/// </summary>
sealed class TypedName(string text)
{
   readonly string _text = text;
   readonly Letter[] _letters = LettersOf(text).ToArray();

   /// <param name="Value">In upper case.</param>
   /// <param name="StartsWord">Punctuation before it ends the word that the letters before matched.</param>
   readonly record struct Letter(char Value, bool StartsWord);

   static IEnumerable<Letter> LettersOf(string text)
   {
      for (var i = 0; i < text.Length; i++)
         if (char.IsLetterOrDigit(text[i]))
            yield return new Letter(char.ToUpperInvariant(text[i]), i == 0 || !char.IsLetterOrDigit(text[i - 1]));
   }

   public MatchQuality? Match(ReadOnlySpan<char> name)
   {
      if (name.StartsWith(_text, StringComparison.OrdinalIgnoreCase))
         return name.Length == _text.Length ? MatchQuality.Exact : MatchQuality.Start;
      return MatchesWordStarts(name) ? MatchQuality.WordStarts : null;
   }

   bool MatchesWordStarts(ReadOnlySpan<char> name)
   {
      if (_letters.Length == 0) return false;

      // Follow all the ways to match at once. Trying one at a time takes exponential time on long names with repeated words.
      const int usualLength = 256;
      Span<bool> matchedUpTo = name.Length < usualLength ? stackalloc bool[name.Length + 1] : new bool[name.Length + 1];
      matchedUpTo[0] = true;
      var shortest = 0;
      foreach (var letter in _letters)
      {
         var next = -1;
         // From the end, so that every entry is read before the letter replaces it.
         for (var i = name.Length - 1; i >= shortest; i--)
         {
            matchedUpTo[i + 1] = char.ToUpperInvariant(name[i]) == letter.Value &&
                                 (!letter.StartsWord && matchedUpTo[i] || StartsWord(name, i));
            if (matchedUpTo[i + 1]) next = i + 1;
         }
         if (next < 0) return false;
         shortest = next;
      }
      return true;
   }

   static bool StartsWord(ReadOnlySpan<char> name, int index)
   {
      if (index == 0 || !char.IsLetterOrDigit(name[index - 1])) return true;
      if (char.IsDigit(name[index])) return !char.IsDigit(name[index - 1]);
      if (!char.IsUpper(name[index])) return false;
      // The last capital in a row starts the next word, such as the P in IPriceList.
      return !char.IsUpper(name[index - 1]) || index + 1 < name.Length && char.IsLower(name[index + 1]);
   }
}
