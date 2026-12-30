using System.Text.RegularExpressions;

namespace Loynks.Indexing.Diffs;

/// <summary>
/// The lines in a text where a diff names its files, with <c>a/</c> before the path from before the change and <c>b/</c> before
/// the path from after it: <c>--- a/Shop/Order.cs</c> followed by <c>+++ b/Shop/Order.cs</c>, and
/// <c>diff --git a/Shop/Order.cs b/Shop/Order.cs</c>.<br/>
/// Where a diff has no such prefixes, its paths are like any others in a text.
/// </summary>
sealed partial class DiffHeaders(string text)
{
   //bug: git writes a path with a quote, a backslash or a control character in quotes, and by default also one with a letter outside
   //     ASCII, such as "a/caf\303\251.md". Such a path doesn't link.
   const string FilePath = @"(?<path>[^\t\r\n]*\S)";
   const string NoFile = "/dev/null";
   const string LineStart = @"^[ \t]*";
   // Programs other than git write after a tab when the file was changed.
   const string RestOfLine = @" *(?:\t[^\r\n]*)?\r?\n";
   const string NameLines = "--- (?:a/" + FilePath + "|" + NoFile + ")" + RestOfLine + @"[ \t]*\+\+\+ (?:b/" + FilePath + "|" + NoFile + ")";
   // Of two paths that differ, as after a rename, the first ends before the last " b/".
   const string GitLine = "diff --git a/" + FilePath + " b/" + FilePath;

   [GeneratedRegex(LineStart + "(?:" + NameLines + "|" + GitLine + ")", RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
   private static partial Regex Headers();

   readonly IReadOnlyList<Match> _headers = Headers().Matches(text);

   /// <summary>
   /// Replaces the <paramref name="links"/> in the headers, which are words of paths, with one for each path that
   /// <paramref name="linkForPath"/> has a link for.
   /// </summary>
   public IReadOnlyList<LinkSpan> LinkPaths(IReadOnlyList<LinkSpan> links, Func<string, ILink?> linkForPath)
   {
      if (_headers.Count == 0) return links;
      var pathLinks = from header in _headers
                      from Capture path in header.Groups["path"].Captures
                      let link = linkForPath(path.Value)
                      where link != null
                      select new LinkSpan(path.Index..(path.Index + path.Length), link);
      return [.. links.Where(it => !Contains(it.Range.Start.Value)).Concat(pathLinks).OrderBy(it => it.Range.Start.Value)];
   }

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
