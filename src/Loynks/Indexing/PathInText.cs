namespace Loynks.Indexing;

/// <summary>A reference in a text, and how much more of the text belongs to it if it's a path with <see cref="PathGaps"/>.</summary>
readonly struct PathInText(string text, int start, int length, IndexedSources snapshot)
{
   const int LongestName = 255;
   const int LongestExternalPath = 1024;

   readonly string _text = text;
   readonly int _start = start;
   readonly int _end = start + length;
   readonly IndexedSources _snapshot = snapshot;

   bool IsAbsolute
   {
      get
      {
         var path = _text.AsSpan(_start.._end);
         return Path.IsPathFullyQualified(path) || path[0] is '%' or '$' or '~' or '/' ||
                path.StartsWith("file:///", StringComparison.OrdinalIgnoreCase);
      }
   }

   /// <summary>
   /// The length up to the closing quote on the same line, or null when the path isn't quoted or the quote closes right after it.
   /// </summary>
   public int? LengthInQuotes
   {
      get
      {
         if (_start == 0 || _text[_start - 1] is not ('"' or '\'' or '`')) return null;
         var quote = _text[_start - 1];
         //bug: The length has no limit. When the next such quote on the line is more than 32,767 characters after a full path,
         //     FileLookup.MatchingPath throws a PathTooLongException, and nothing in the text links.
         var closing = _text.AsSpan(_end).IndexOfAny(quote, '\r', '\n');
         return closing > 0 && _text[_end + closing] == quote ? _end + closing - _start : null;
      }
   }

   /// <summary>Whether it is all that its quotes contain. An apostrophe says too little, as in <c>'C:\can't\Order.cs'</c>.</summary>
   bool IsWholeQuote => _start > 0 && _end < _text.Length && _text[_start - 1] is '"' or '`' && _text[_end] == _text[_start - 1];

   /// <summary>The length of each longer path that the text can contain here, longest first.</summary>
   public IReadOnlyList<int> LongerLengths(CancellationToken cancellationToken)
   {
      if (IsWholeQuote) return [];
      List<int>? lengths = null;
      var end = _end;
      while (LengthToAddAt(end) is > 0 and var added)
      {
         cancellationToken.ThrowIfCancellationRequested();
         end += added;
         (lengths ??= []).Add(end - _start);
      }
      if (lengths == null) return [];
      lengths.Reverse();
      return lengths;
   }

   int LengthToAddAt(int end)
   {
      if (IsEndOfLine(end)) return 0;
      var rest = _text.AsSpan(end);
      var name = NameBefore(end);
      if (_snapshot.CanContinue(name.ToString())) return PathGaps.LengthToNextWords(rest);
      return IsAbsolute && name.Length < LongestName && end - _start < LongestExternalPath ? LengthToAddToExternalPath(name, rest) : 0;
   }

   bool IsEndOfLine(int end) => end == _text.Length || _text[end] is '\r' or '\n';

   /// <summary>The part of a name that ends at <paramref name="end"/>. It is empty before a separator, where the next name starts.</summary>
   ReadOnlySpan<char> NameBefore(int end) => _text[end] is '/' or '\\' ? [] : Path.GetFileName(_text.AsSpan(_start..end));

   /// <summary>
   /// The index may know nothing of an external path. Its first name with an extension is the file, unless a separator later on
   /// shows that the name is a folder's.
   /// </summary>
   static int LengthToAddToExternalPath(ReadOnlySpan<char> name, ReadOnlySpan<char> rest) =>
      Path.HasExtension(name) ? PathGaps.LengthPastNextSeparator(rest) : PathGaps.LengthToNextWords(rest);
}
