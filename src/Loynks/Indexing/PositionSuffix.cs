using System.Globalization;
using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>The position written after a file path in prose, a source link or a compiler message.</summary>
static partial class PositionSuffix
{
   const string Line = @"(?<line>[0-9]+)";
   const string Column = @"(?<column>[0-9]+)";
   const string Last = @"(?<last>[0-9]+)";
   const string Colon = ":" + Line + "(?::" + Column + "|-" + Last + ")?";
   const string Fragment = "#L" + Line + "(?:-L?" + Last + ")?";
   const string Compiler = @"\(" + Line + "," + Column + @"\)";
   const string Suffix = "(?:" + Colon + "|" + Fragment + "|" + Compiler + ")";

   [GeneratedRegex(@"\A" + Suffix + @"(?!\w|:[0-9]|-L?[0-9])")]
   private static partial Regex InText();

   [GeneratedRegex(Suffix + @"\z")]
   private static partial Regex AtEnd();

   public static int LengthAt(ReadOnlySpan<char> text)
   {
      if (text is [':' or '#' or '(', ..])
         foreach (var match in InText().EnumerateMatches(text)) return match.Length;
      return 0;
   }

   public static FilePosition? Read(string reference, out string path)
   {
      path = reference;
      if (reference.Length == 0 || !(char.IsAsciiDigit(reference[^1]) || reference[^1] == ')')) return null;
      var match = AtEnd().Match(reference);
      if (!match.Success || match.Index == 0) return null;

      var line = Number(match.Groups["line"]);
      var column = Number(match.Groups["column"]);
      var last = Number(match.Groups["last"]);
      if (line is null or 0 || column == 0 || last < line) return null;
      path = reference[..match.Index];
      return new FilePosition(line.Value, column, last);

      static int? Number(Group group) => !group.Success ? null :
         int.TryParse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;
   }
}
