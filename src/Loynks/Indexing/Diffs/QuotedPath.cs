using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Loynks.Indexing.Diffs;

/// <summary>
/// A path that git writes in quotes, with escape sequences as in C, because it has a quote, a backslash or a control character.
/// By default, git also does so when it has a letter outside ASCII, and escapes each byte of that in UTF-8: <c>Caf\303\251.md</c>.
/// </summary>
static partial class QuotedPath
{
   [GeneratedRegex(@"(?<bytes>(\\[0-3][0-7]{2})+)|\\(?<character>[abtnvfr""\\])", RegexOptions.ExplicitCapture)]
   private static partial Regex EscapeSequences();

   /// <param name="escaped">What is written between the quotes.</param>
   public static string Unescape(string escaped) =>
      EscapeSequences().Replace(escaped, it => it.Groups["bytes"] is { Success: true, Value: var bytes }
                                                  ? DecodeBytes(bytes)
                                                  : CharacterFor(it.Groups["character"].ValueSpan[0]).ToString());

   static string DecodeBytes(string octalNumbers) =>
      Encoding.UTF8.GetString([.. octalNumbers.Split('\\', StringSplitOptions.RemoveEmptyEntries).Select(it => Convert.ToByte(it, fromBase: 8))]);

   static char CharacterFor(char escaped) => escaped switch
   {
      'a' => '\a',
      'b' => '\b',
      't' => '\t',
      'n' => '\n',
      'v' => '\v',
      'f' => '\f',
      'r' => '\r',
      _ => escaped
   };
}
