namespace Loynks;

/// <summary>A reference bound to the <see cref="ILinkContext"/> that interpreted it.</summary>
public interface ILink
{
   /// <summary>The original spelling, including any path variables and line numbers.</summary>
   string Text { get; }

   /// <summary>
   /// Looks up every current destination of <see cref="Text"/>. Call this on click so a
   /// declaration that moved opens at its new position. A reference can cease to match.
   /// </summary>
   /// <remarks>
   /// Returns an empty list if the whole reference no longer matches. All exact matches are
   /// included without ranking, even when a file and a symbol share the same spelling.
   /// Absolute paths such as <c>%TEMP%\trace.log</c> are checked directly, even outside the index.
   /// </remarks>
   ValueTask<IReadOnlyList<Destination>> ResolveAsync(CancellationToken cancellationToken = default);
}
