using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>Tries each path or dotted reference as a whole before its individual words.</summary>
static partial class TextReferences
{
   [GeneratedRegex(@"(?:(?:(?i:file:///)?[a-zA-Z]:|%\w+%|\$(?i:env:)?\w+|~)?[\\/]|(?:\.\.?[\\/])+)?(?:\.?\w+)(?:[\\/]\.?\w+|[.-]\w+)*")]
   private static partial Regex Candidates();

   [GeneratedRegex(@"\w+")]
   private static partial Regex Words();

   public static IReadOnlyList<LinkSpan> Find(string text, Func<string, ILink?> linkFor, CancellationToken cancellationToken)
   {
      var links = new List<LinkSpan>();
      foreach (var candidate in Candidates().EnumerateMatches(text))
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (links.Count > 0 && candidate.Index < links[^1].Range.End.Value) continue;

         var start = candidate.Index;
         if (start > 0 && text[start - 1] == '~') start--;
         var special = SpecialMemberReferences.LengthAt(text.AsSpan(start));
         if (special > 0 && TryLink(start, special)) continue;

         var token = text.AsSpan(candidate.Index, candidate.Length);
         if (TryLink(candidate.Index, candidate.Length)) continue;
         if (!token.ContainsAny('.', '-') || token.ContainsAny('/', '\\')) continue;
         foreach (var word in Words().EnumerateMatches(token))
         {
            cancellationToken.ThrowIfCancellationRequested();
            TryLink(candidate.Index + word.Index, word.Length);
         }
      }
      return links;

      bool TryLink(int start, int length)
      {
         var range = start..(start + length);
         var link = linkFor(text[range]);
         if (link == null) return false;
         links.Add(new LinkSpan(range, link));
         return true;
      }
   }
}
