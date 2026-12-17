using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>Recognises the C# punctuation that distinguishes a member reference from an ordinary dotted word.</summary>
static partial class SpecialMemberReferences
{
   const string Qualified = @"(?:\w+\.)*";
   const string Ellipsis = @"(?:\.\.\.|…)?";
   const string Constructor = @"(?:static |~)?" + Qualified + @"\w+\(" + Ellipsis + @"\)";
   const string Indexer = @"this\[" + Ellipsis + @"\]";
   const string Operator = @"operator ?(?:checked )?(?:>>>|<<|>>|\+\+|--|==|!=|<=|>=|true\b|false\b|[+\-!~*/%&|^<>])";
   const string Conversion = @"(?:implicit|explicit) operator (?:checked )?" + Qualified + @"\w+\??";

   [GeneratedRegex(@"\A(?:" + Constructor + "|" + Qualified + "(?:" + Indexer + "|" + Conversion + "|" + Operator + "))")]
   private static partial Regex Pattern();

   public static int LengthAt(ReadOnlySpan<char> text)
   {
      foreach (var match in Pattern().EnumerateMatches(text)) return match.Length;
      return 0;
   }

   // Put the distinguishing punctuation after the type so a qualified suffix works just like a method sname.
   public static string StaticConstructor(string type) => type + ".static()";
   public static string Finalizer(string type) => type + ".~()";

   public static string LookupKey(string text)
   {
      if (text.EndsWith(')', StringComparison.Ordinal))
      {
         if (text.EndsWith("(...)", StringComparison.Ordinal)) text = text[..^5] + "()";
         if (text.EndsWith("(…)", StringComparison.Ordinal)) text = text[..^3] + "()";
         if (text.EndsWith("()", StringComparison.Ordinal))
         {
            if (text.StartsWith("static ", StringComparison.Ordinal)) return StaticConstructor(text[7..^2]);
            if (text.StartsWith('~', StringComparison.Ordinal)) return Finalizer(text[1..^2]);
         }
      }
      if (text.EndsWith("[...]", StringComparison.Ordinal)) return text[..^5] + "[]";
      if (text.EndsWith("[…]", StringComparison.Ordinal)) return text[..^3] + "[]";

      var op = text.LastIndexOf("operator", StringComparison.Ordinal);
      if (op >= 0 && op + 8 < text.Length && "+-!~*/%&|^<>=".Contains(text[op + 8], StringComparison.Ordinal))
         return text.Insert(op + 8, " ");
      return text;
   }
}
