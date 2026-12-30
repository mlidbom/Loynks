using System.Text.RegularExpressions;

namespace Loynks.Indexing.Diffs;

/// <summary>The path of a file as one of the <see cref="DiffHeaders"/> has it, without the <c>a/</c> or <c>b/</c> before it.</summary>
/// <param name="Start">Where it starts in the text.</param>
/// <param name="Text">What the text has there.</param>
/// <param name="FilePath">The path that this stands for. It differs from <paramref name="Text"/> in a <see cref="QuotedPath"/>.</param>
readonly record struct WrittenPath(int Start, string Text, string FilePath)
{
   public static WrittenPath From(Capture path) => new(path.Index, path.Value, path.Value);
   public static WrittenPath FromQuoted(Capture path) => new(path.Index, path.Value, QuotedPath.Unescape(path.Value));

   public Range Range => Start..(Start + Text.Length);
}
