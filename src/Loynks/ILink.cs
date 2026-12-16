namespace Loynks;

/// <summary>A reference bound to the <see cref="ILinkContext"/> that interpreted it.</summary>
public interface ILink
{
   /// <summary>The original spelling, including any path variables and line numbers.</summary>
   string Text { get; }

   /// <summary>
   /// The distinct kinds matched when the link was found, ready for display. Two methods
   /// give one kind. A method and a property give both, with no preferred interpretation.
   /// </summary>
   IReadOnlyList<LinkKind> Kinds { get; }

   /// <summary>
   /// Looks up every current destination of <see cref="Text"/>. Call this on click so a
   /// declaration that moved opens at its new position. Each <see cref="Destination.Kind"/>
   /// reflects the current match, which may have changed since the link was drawn.
   /// </summary>
   /// <remarks>
   /// Returns an empty list if the whole reference no longer matches. All exact matches are
   /// included without ranking, even when a file and a symbol share the same spelling.
   /// Absolute paths such as <c>%TEMP%\trace.log</c> are checked directly, even outside the index.
   /// </remarks>
   ValueTask<IReadOnlyList<Destination>> ResolveAsync(CancellationToken cancellationToken = default);
}
