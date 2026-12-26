using System.Text.RegularExpressions;

namespace Loynks.Indexing;

/// <summary>Tries each path or dotted reference as a whole before its individual words.</summary>
static partial class TextReferences
{
   const string WebAddress = @"(?i:https?://)[^\s<>""'`]+";
   //bug: A path with other characters that Windows allows in filenames doesn't link as a whole, such as the braces in
   //     ICodexFixture{TCodex}.cs. Neither does one with punctuation in a row, such as "a - b.md" and "a--b.md".
   //     Reading braces here would also join words that code separates with them, such as Foo{Bar}.
   const string PathOrReference = @"(?:(?:(?i:file:///)?[a-zA-Z]:|" + PathVariables.Pattern +
                                  @"|~)?[\\/]|(?:\.\.?[\\/])+)?(?:\.?\w+)(?:[\\/]\.?\w+|[.-]\w+)*";

   [GeneratedRegex(WebAddress + "|" + PathOrReference)]
   private static partial Regex Candidates();

   [GeneratedRegex(@"\w+")]
   private static partial Regex Words();

   [GeneratedRegex(@"\A +[\w.-]+(?:[\\/][\w.-]+)*\b")]
   private static partial Regex Continuation();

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
         var end = start + length;
         if (end == text.Length || text[end] != ' ') return false;
         var first = text.AsSpan(start, length);
         var absolute = Path.IsPathFullyQualified(first) || first[0] is '%' or '$' or '~' or '/' ||
                        first.StartsWith("file:///", StringComparison.OrdinalIgnoreCase);
         if (start > 0 && text[start - 1] is '"' or '\'' or '`')
         {
            var closing = text.AsSpan(end).IndexOfAny(text[start - 1], '\r', '\n');
            if (closing > 0 && text[end + closing] == text[start - 1] && TryLink(start, length + closing)) return true;
         }

         // For an external path we may have no indexed components. Try up to the end of
         // the filename or punctuation. Quotes above also allow punctuation inside paths.
         List<int>? lengths = null;
         while (end < text.Length && text[end] == ' ')
         {
            cancellationToken.ThrowIfCancellationRequested();
            var component = Path.GetFileName(text.AsSpan(start, end - start));
            if (!snapshot.CanContinue(component.ToString()) && (!absolute || Path.HasExtension(component) || component.Length >= 255)) break;
            var more = Continuation().EnumerateMatches(text.AsSpan(end));
            if (!more.MoveNext()) break;
            end += more.Current.Length;
            (lengths ??= []).Add(end - start);
         }
         if (lengths == null) return false;
         for (var i = lengths.Count - 1; i >= 0; i--)
            if (TryLink(start, lengths[i])) return true;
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
