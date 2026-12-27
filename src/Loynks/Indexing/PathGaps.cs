using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>
/// The gaps in a path: a space, a comma, or any other punctuation that Windows allows in the name of a file or folder, except a
/// single dot or hyphen between words.<br/>
/// In prose a reference normally ends at a gap. A path goes on after it when a file or folder has the gap in its name, such as
/// <c>Fix this. Now</c>, <c>can't (yet)</c> or <c>IFixture{T}.cs</c>.
/// </summary>
static partial class PathGaps
{
   const string InvalidInName = @"\\/:*?""<>|\p{Cc}";
   const string GapCharacter = @"[^\w" + InvalidInName + "]";
   const string Separator = @"(?:(?<! )[\\/](?! ))";
   const string Words = @"\w[\w.-]*(?:[\\/][\w.-]+)*\b";

   [GeneratedRegex(@"(?<=[\w\\/])(?!\.\w|(?<=\w)-\w)" + GapCharacter + "+")]
   private static partial Regex Gaps();

   [GeneratedRegex(@"\A(?:" + Separator + "?" + GapCharacter + ")+" + Separator + "?" + Words)]
   private static partial Regex ToNextWords();

   [GeneratedRegex(@"\A[^" + InvalidInName + "]{1,255}" + Separator + GapCharacter + "*" + Words)]
   private static partial Regex PastNextSeparator();

   /// <summary>What precedes each gap in the name of its own file or folder. It is empty when the name starts with the gap.</summary>
   public static IReadOnlyList<string> NamesBeforeGapsIn(string path)
   {
      List<string>? names = null;
      foreach (var gap in Gaps().EnumerateMatches(path))
         (names ??= []).Add(Path.GetFileName(path.AsSpan(0, gap.Index)).ToString());
      if (names == null) return [];
      return names;
   }

   public static bool AreIn(string text) => Gaps().IsMatch(text);

   /// <summary>
   /// Whether <paramref name="path"/> has a gap that more likely ends a path in prose: one with other punctuation than spaces, or
   /// one after a name with an extension, as in <c>C:\Shop\Order.cs and src</c>.
   /// </summary>
   public static bool MayEndPathIn(string path)
   {
      var names = path.AsSpan(path.AsSpan().IndexOfAny('/', '\\')); // After any variable, such as %TEMP%
      foreach (var gap in Gaps().EnumerateMatches(names))
         if (!names.Slice(gap.Index, gap.Length).Trim(' ').IsEmpty || Path.HasExtension(names[..gap.Index])) return true;
      return false;
   }

   /// <summary>The length of the gap that <paramref name="text"/> starts with and the words after it, or 0 without both.</summary>
   public static int LengthToNextWords(ReadOnlySpan<char> text) => LengthOf(ToNextWords(), text);

   /// <summary>
   /// The length of the rest of a folder's name, and the words after its separator, or 0 when <paramref name="text"/> has no
   /// separator that can end the name.
   /// </summary>
   public static int LengthPastNextSeparator(ReadOnlySpan<char> text) => LengthOf(PastNextSeparator(), text);

   static int LengthOf(Regex continuation, ReadOnlySpan<char> text)
   {
      foreach (var match in continuation.EnumerateMatches(text)) return match.Length;
      return 0;
   }
}
