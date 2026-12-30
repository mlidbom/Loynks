using System.Text.RegularExpressions;

namespace Loynks.Indexing.Diffs;

/// <summary>
/// The lines in a text where a diff names its files, with <c>a/</c> before the path from before the change and <c>b/</c> before
/// the path from after it: <c>--- a/Shop/Order.cs</c> followed by <c>+++ b/Shop/Order.cs</c>, and
/// <c>diff --git a/Shop/Order.cs b/Shop/Order.cs</c>. Each path can be a <see cref="QuotedPath"/>, as in <c>"a/Caf\303\251.md"</c>.<br/>
/// Where a diff has no such prefixes, its paths are like any others in a text.
/// </summary>
sealed partial class DiffHeaders(string text)
{
   const string Path = @"(?<path>[^\t\r\n]*\S)";
   const string PathInQuotes = @"(?<quotedPath>[^""\\\r\n]*(\\[^\r\n][^""\\\r\n]*)*)""";
   const string FileBefore = "(a/" + Path + @"|""a/" + PathInQuotes + ")";
   const string FileAfter = "(b/" + Path + @"|""b/" + PathInQuotes + ")";
   const string NoFile = "/dev/null";
   const string LineStart = @"^[ \t]*";
   // Programs other than git write after a tab when the file was changed.
   const string RestOfLine = @" *(\t[^\r\n]*)?\r?\n";
   const string NameLines = "--- (" + FileBefore + "|" + NoFile + ")" + RestOfLine + @"[ \t]*\+\+\+ (" + FileAfter + "|" + NoFile + ")";
   // Of two paths that differ, as after a rename, the first ends before the last " b/".
   const string GitLine = "diff --git " + FileBefore + " " + FileAfter;

   [GeneratedRegex(LineStart + "(" + NameLines + "|" + GitLine + ")", RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
   private static partial Regex Headers();

   readonly IReadOnlyList<Match> _headers = Headers().Matches(text);

   /// <summary>
   /// Replaces the <paramref name="links"/> in the headers, which are words of paths, with one for each path that
   /// <paramref name="linkForPath"/> has a link for.
   /// </summary>
   public IReadOnlyList<LinkSpan> LinkPaths(IReadOnlyList<LinkSpan> links, Func<WrittenPath, ILink?> linkForPath)
   {
      if (_headers.Count == 0) return links;
      var pathLinks = from header in _headers
                      from path in PathsIn(header)
                      let link = linkForPath(path)
                      where link != null
                      select new LinkSpan(path.Range, link);
      return [.. links.Where(it => !Contains(it.Range.Start.Value)).Concat(pathLinks).OrderBy(it => it.Range.Start.Value)];
   }

   static IEnumerable<WrittenPath> PathsIn(Match header) =>
      header.Groups["path"].Captures.Select(WrittenPath.From)
            .Concat(header.Groups["quotedPath"].Captures.Select(WrittenPath.FromQuoted));

   bool Contains(int position)
   {
      var (first, end) = (0, _headers.Count);
      while (first < end)
      {
         var middle = first + (end - first) / 2;
         var header = _headers[middle];
         if (position < header.Index) end = middle;
         else if (position >= header.Index + header.Length) first = middle + 1;
         else return true;
      }
      return false;
   }
}
