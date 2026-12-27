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
   /// Returns every destination of <see cref="Text"/> in the latest available index.
   /// Call this on each click. Once an edit is indexed, the same link sees the new
   /// positions and kinds without waiting for the view to redraw.
   /// </summary>
   /// <remarks>
   /// Each namespace opens at its first occurrence in the shortest file path per checkout.
   /// Ties use ordinal path order. Other declarations retain every exact match, even when a file and a symbol share
   /// the same spelling, unless <see cref="SnameFilterConfig.ExcludeSingleWordFiles"/> excludes the file. Returns an
   /// empty list if none are known. For edits saved just before a lookup, <see cref="SourceIndex.CatchUpAsync"/> provides
   /// an explicit way to wait.
   /// </remarks>
   IReadOnlyList<Destination> Resolve();
}
