using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>Tries each path or dotted reference as a whole before its individual words.</summary>
static partial class TextReferences
{
   const string WebAddress = @"(?i:https?://)[^\s<>""'`]+";
   //bug: A path doesn't link when punctuation starts its first name, such as "+page.svelte" and "%TEMP%\(old) logs\a.log".
   //     Without quotes, neither does one whose last name ends with punctuation, such as "C:\Shop\notes (old)".
   const string PathOrReference = @"(?:(?:(?i:file:///)?[a-zA-Z]:|" + PathVariables.Pattern +
                                  @"|~)?[\\/]|(?:\.\.?[\\/])+)?(?:\.?\w+)(?:[\\/]\.?\w+|[.-]\w+)*";

   [GeneratedRegex(WebAddress + "|" + PathOrReference)]
   private static partial Regex Candidates();

   [GeneratedRegex(@"\w+")]
   private static partial Regex Words();

   public static IReadOnlyList<LinkSpan> Find(string text, Func<string, ILink?> linkFor, IndexedSources snapshot,
                                              SearchScope? scope, SnameFilter snameFilter, CancellationToken cancellationToken)
   {
      var links = new List<LinkSpan>();
      // Repeated words share the work of resolving their kinds for this snapshot.
      // Bound the dictionary even when the input consists entirely of distinct words.
      const int capacity = 4096;
      var known = text.Length > capacity ? new Dictionary<string, ILink?>(StringComparer.Ordinal) : null;
      foreach (var candidate in Candidates().EnumerateMatches(text))
      {
         cancellationToken.ThrowIfCancellationRequested();
         if (links.Count > 0 && candidate.Index < links[^1].Range.End.Value) continue;

         var token = text.AsSpan(candidate.Index, candidate.Length);
         if (token.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
             token.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) continue;
         var start = candidate.Index;
         if (start > 0 && text[start - 1] == '~') start--;
         var special = SpecialMemberReferences.LengthAt(text.AsSpan(start));
         if (special > 0 && TryLink(start, special)) continue;

         if (TryLongerPath(candidate.Index, candidate.Length)) continue;
         if (TryLink(candidate.Index, candidate.Length)) continue;
         if (token.Contains('/'))
         {
            if (token[0] is '.' or '/' or '$' or '%' or '~' || token.ContainsAny(':', '\\')) continue;
            foreach (var part in token.Split('/'))
            {
               cancellationToken.ThrowIfCancellationRequested();
               var link = Lookup(token[part]);
               if (link != null && link.Kinds.Any(it => it is not LinkKind.File)) TryAdd(candidate.Index + part.Start.Value, link);
            }
            continue;
         }
         if (!token.ContainsAny('.', '-') || token.Contains('\\')) continue;
         var suffix = snapshot.QualifiedSuffixLength(token, scope);
         foreach (var word in Words().EnumerateMatches(token[..(token.Length - suffix)]))
         {
            cancellationToken.ThrowIfCancellationRequested();
            TryLink(candidate.Index + word.Index, word.Length);
         }
         if (suffix > 0) TryLink(candidate.Index + token.Length - suffix, suffix);
      }
      return links;

      bool TryLongerPath(int start, int length)
      {
         var path = new PathInText(text, start, length, snapshot);
         if (path.LengthInQuotes is { } quoted && TryLink(start, quoted)) return true;
         foreach (var longer in path.LongerLengths(cancellationToken))
            if (TryLink(start, longer)) return true;
         return false;
      }

      bool TryLink(int start, int length)
      {
         var end = start + length;
         var suffix = PositionSuffix.LengthAt(text.AsSpan(end));
         var link = suffix > 0 ? Lookup(text.AsSpan(start, length + suffix)) : null;
         link ??= Lookup(text.AsSpan(start, length));
         return link != null && TryAdd(start, link);
      }

      bool TryAdd(int start, ILink link)
      {
         if (snameFilter.Excludes(start, link)) return false;
         links.Add(new LinkSpan(start..(start + link.Text.Length), link));
         return true;
      }

      ILink? Lookup(ReadOnlySpan<char> spelling)
      {
         if (known == null) return linkFor(spelling.ToString());
         if (known.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(spelling, out var link)) return link;
         var reference = spelling.ToString();
         link = linkFor(reference);
         if (known.Count < capacity) known.Add(reference, link);
         return link;
      }
   }
}
