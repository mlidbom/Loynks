namespace Loynks;

/// <summary>
/// Interprets references in one working directory. File paths ignore case. C# namespaces,
/// types and members match case exactly, including ordinary words such as <c>When</c>.
/// Lookups wait for the relevant files to be indexed without blocking the UI thread.
/// </summary>
public interface ILinkContext
{
   /// <summary>
   /// Finds references with at least one current destination. Returns non-overlapping
   /// spans in display order, with one link per occurrence even for ambiguous references.
   /// </summary>
   /// <remarks>
   /// A matching <c>Order.Save</c> makes one link. If the full reference doesn't match,
   /// <c>Order</c> and <c>Save</c> can each make a link.
   /// </remarks>
   ValueTask<IReadOnlyList<LinkSpan>> FindLinksAsync(string text, CancellationToken cancellationToken = default);

   /// <summary>
   /// Resolves one whole reference, such as the <see cref="ILink.Text"/> kept by a text-only
   /// control. Returns the same destinations as <see cref="ILink.ResolveAsync"/> without
   /// splitting an unmatched reference into parts.
   /// </summary>
   ValueTask<IReadOnlyList<Destination>> ResolveAsync(string reference, CancellationToken cancellationToken = default);

   /// <summary>
   /// Signals that links may have appeared, disappeared or changed kind in previously scanned text.
   /// A view can schedule another call to <see cref="FindLinksAsync"/> for its visible text.
   /// Notifications can arrive on a background thread.
   /// </summary>
   event Action Changed;
}

/// <summary>One occurrence of a link in the original text.</summary>
/// <param name="Range">The zero-based, end-exclusive slice to make clickable.</param>
/// <param name="Link">The link whose <see cref="ILink.Text"/> is exactly <c>text[range]</c>.</param>
public readonly record struct LinkSpan(Range Range, ILink Link);
