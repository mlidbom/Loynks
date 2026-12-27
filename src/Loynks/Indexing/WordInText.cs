namespace Loynks.Indexing;

/// <summary>A word and what the text around it says about it.</summary>
readonly struct WordInText(string text, int start, int length)
{
   const string Digits = "0123456789";
   const string Spaces = " \t\u00A0";
   const string OpeningMarks = "([\"'`*“‘«";
   const string ClosingMarks = ")]\"'`*”’»";
   const string LineMarks = Spaces + ">*#-|";

   readonly string _text = text;
   readonly int _start = start;
   readonly int _end = start + length;

   ReadOnlySpan<char> TextBefore => _text.AsSpan(0, _start);
   ReadOnlySpan<char> TextAfter => _text.AsSpan(_end);

   public Word Word => new(_text.AsSpan(_start.._end));

   public bool IsPartOfDottedChain =>
      TextBefore is [.., var previous, '.'] && IsWordCharacter(previous) ||
      TextAfter is ['.', var next, ..] && IsWordCharacter(next);

   /// <summary>Follows the end of another sentence on the same line.</summary>
   public bool IsAtSentenceStart
   {
      get
      {
         var before = TextBefore.TrimEnd(OpeningMarks);
         var previous = before.TrimEnd(Spaces);
         var hasSpaceBetween = previous.Length < before.Length;
         return hasSpaceBetween && EndsWithSentence(previous.TrimEnd(ClosingMarks));
      }
   }

   static bool EndsWithSentence(ReadOnlySpan<char> text) => text is [.., '.' or '!' or '?'] && !EndsWithListNumber(text);

   static bool EndsWithListNumber(ReadOnlySpan<char> text) =>
      text is [.., >= '0' and <= '9', '.'] &&
      text.TrimEnd(Digits + ".").TrimEnd(LineMarks) is [] or [.., '\n' or '\r'];

   static bool IsWordCharacter(char character) => char.IsLetterOrDigit(character) || character == '_';
}
