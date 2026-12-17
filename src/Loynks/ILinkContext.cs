namespace Loynks;

/// <summary>
/// Interprets references in a working directory, or only absolute paths with
/// <see cref="SourceIndex.ForAbsolutePaths"/>. File paths ignore case. C# namespaces,
/// types and members match case exactly, including ordinary words such as <c>When</c>.
/// Declarations in every <c>#if</c>, <c>#elif</c> and <c>#else</c> branch count,
/// regardless of the active build configuration.
/// </summary>
/// <remarks>
/// Lookups can run concurrently. Each uses the latest available index without waiting for
/// indexing, even during startup. To include edits already saved, first await
/// <see cref="SourceIndex.CatchUpAsync"/>.<br/>
/// Looking up an absolute path outside the watched folders, such as <c>%TEMP%\trace.log</c>,
/// returns the last known answer and queues a background check. If the file has appeared
/// or disappeared, <see cref="Changed"/> signals that the text can link differently.
/// </remarks>
public interface ILinkContext
{
   /// <summary>
   /// Returns a new context with a copy of the possible folder values for a path variable.
   /// Use the key alone, such as <c>TEMP</c>. It also supplies the folder for <c>/tmp/</c>.
   /// Call again for a different key to keep both overrides.
   /// </summary>
   ILinkContext WithVariable(string variable, IEnumerable<string> values,
                             VariableResolution resolution = VariableResolution.AllMatches);

   /// <summary>
   /// Finds references with at least one known destination. Returns non-overlapping spans
   /// in display order. Loynks runs the entire text scan on a background worker.
   /// </summary>
   /// <remarks>
   /// The work done synchronously before returning to the caller is independent of text length.<br/>
   /// A matching <c>Order.Save</c> makes one link. If the full reference doesn't match,
   /// a matching qualified suffix stays together and earlier words can each make a link.
   /// For example, <c>Missing.Order.Save</c> can link <c>Order.Save</c>. An ambiguous reference gets one
   /// link with all its <see cref="ILink.Kinds"/>.
   /// For paths with spaces the longest matching path wins at a given start.
   /// File positions such as <c>:7</c>, <c>:7:16</c>, <c>:7-10</c>, <c>#L7</c>, <c>#L7-L10</c> and <c>(7,16)</c>
   /// are part of the link. See <see cref="FilePosition"/>.<br/>
   /// An unmatched filename with an extension can also link in a folder mentioned by a full
   /// path in the same text. Retain the returned <see cref="ILink"/> for these clicks.
   /// </remarks>
   /// <param name="text">The text to search, from a single message to an entire transcript.</param>
   /// <param name="cancellationToken">Cancels this scan without interrupting indexing or other scans.</param>
   ValueTask<IReadOnlyList<LinkSpan>> FindLinksAsync(string text, CancellationToken cancellationToken = default);

   /// <summary>
   /// Resolves one whole reference in this context without splitting it into parts.
   /// Only <see cref="ILink.Resolve"/> also remembers folders mentioned in the same message.
   /// </summary>
   IReadOnlyList<Destination> Resolve(string reference);

   /// <summary>
   /// Lists types declared in every matching namespace, including nested types, followed by those
   /// in child namespaces. Each group is sorted by qualified type spelling. A suffix such as
   /// <c>Pricing.Campaigns</c> matches as it does in <see cref="Resolve"/>, which still returns
   /// the namespace declarations themselves.
   /// </summary>
   IReadOnlyList<Destination> TypesInNamespace(string reference);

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
