namespace Loynks.Indexing.Searching;

/// <summary>
/// The letters and digits of a <see cref="SearchText"/>, and its separators. Each letter continues a word of the name it
/// matches, or starts a later word, so that <c>PowP</c> and <c>powpi</c> match <c>PowPicker</c>, and <c>mentpow</c> matches
/// <c>Mentions.PowPicker</c>. A separator only matches a separator.
/// </summary>
sealed class TypedLetters(string text, char separator)
{
   readonly Letter[] _letters = text.Any(char.IsLetterOrDigit) ? LettersOf(text, separator).ToArray() : [];

   /// <param name="Value">In upper case.</param>
   /// <param name="StartsWord">Punctuation before it ends the word that the letters before matched.</param>
   readonly record struct Letter(char Value, bool StartsWord);

   static IEnumerable<Letter> LettersOf(string text, char separator)
   {
      for (var i = 0; i < text.Length; i++)
         if (char.IsLetterOrDigit(text[i]) || text[i] == separator)
            yield return new Letter(char.ToUpperInvariant(text[i]), i == 0 || !char.IsLetterOrDigit(text[i - 1]));
   }

   /// <summary>
   /// Whether the first letters match in a qualifier and the rest in the name after it. The counts are those of
   /// <see cref="CountFirstIn"/> and <see cref="CountLastIn"/>.
   /// </summary>
   public bool AreCoveredBy(int firstInQualifier, int lastInName) =>
      _letters.Length > 0 && firstInQualifier + lastInName >= _letters.Length;

   /// <summary>How many letters match in <paramref name="name"/>, counted from the first letter.</summary>
   public int CountFirstIn(ReadOnlySpan<char> name)
   {
      // Follow all the ways to match at once. Trying one at a time takes exponential time on long names with repeated words.
      var matchedUpTo = name.Length < UsualLength ? stackalloc bool[UsualLength] : new bool[name.Length + 1];
      matchedUpTo[0] = true;
      var shortest = 0;
      for (var count = 0; count < _letters.Length; count++)
      {
         var letter = _letters[count];
         var next = -1;
         // From the end, so that every entry is read before the letter replaces it.
         for (var i = name.Length - 1; i >= shortest; i--)
         {
            matchedUpTo[i + 1] = char.ToUpperInvariant(name[i]) == letter.Value &&
                                 (!letter.StartsWord && matchedUpTo[i] || StartsWord(name, i));
            if (matchedUpTo[i + 1]) next = i + 1;
         }
         if (next < 0) return count;
         shortest = next;
      }
      return _letters.Length;
   }

   /// <summary>The most letters that match in <paramref name="name"/> from the start of a word, counted from the last letter.</summary>
   public int CountLastIn(ReadOnlySpan<char> name)
   {
      var matchedFrom = name.Length < UsualLength ? stackalloc bool[UsualLength] : new bool[name.Length + 1];
      var longest = 0;
      var lastStart = name.Length;
      for (var count = 1; count <= _letters.Length; count++)
      {
         var letter = _letters[^count];
         var nextStartsWord = count == 1 || _letters[^(count - 1)].StartsWord;
         var (last, lastWord) = (-1, -1);
         // From the start, so that every entry is read before the letter replaces it.
         for (var i = 0; i < name.Length; i++)
         {
            matchedFrom[i] = char.ToUpperInvariant(name[i]) == letter.Value &&
                             (i < lastStart || !nextStartsWord && matchedFrom[i + 1]);
            if (!matchedFrom[i]) continue;
            last = i;
            if (StartsWord(name, i)) lastWord = i;
         }
         if (last < 0) return longest;
         if (lastWord >= 0) longest = count;
         lastStart = lastWord;
      }
      return longest;
   }

   const int UsualLength = 256;

   static bool StartsWord(ReadOnlySpan<char> name, int index)
   {
      if (index == 0 || !char.IsLetterOrDigit(name[index - 1]) || !char.IsLetterOrDigit(name[index])) return true;
      if (char.IsDigit(name[index])) return !char.IsDigit(name[index - 1]);
      if (!char.IsUpper(name[index])) return false;
      // The last capital in a row starts the next word, such as the P in IPriceList.
      return !char.IsUpper(name[index - 1]) || index + 1 < name.Length && char.IsLower(name[index + 1]);
   }
}
