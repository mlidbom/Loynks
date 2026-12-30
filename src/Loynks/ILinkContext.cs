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
/// indexing, even during startup. It can be as old as <see cref="SourceIndexConfig.UpdateInterval"/>, so a new file
/// or declaration may not link yet, and a link can open at a symbol's old line. To include edits already
/// saved, first await <see cref="SourceIndex.CatchUpAsync"/>.<br/>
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
   /// Finds the longest references across all folders of this <see cref="SourceIndex"/>.
   /// Returns non-overlapping occurrences in display order with the original local links in
   /// <see cref="IReference.LocalLinks"/>. The scan runs on a background worker.
   /// </summary>
   /// <remarks>
   /// The work done synchronously before returning to the caller is independent of text length.<br/>
   /// A matching <c>Order.Save</c> makes one link. If the full reference doesn't match,
   /// a matching qualified suffix stays together and earlier words can each make a link.
   /// For example, <c>Missing.Order.Save</c> can link <c>Order.Save</c>. An ambiguous reference gets one
   /// link with all its <see cref="IReference.Kinds"/>.
   /// For paths with spaces or other punctuation in their names the longest matching path wins at a given start.
   /// File positions such as <c>:7</c>, <c>:7:16</c>, <c>:7-10</c>, <c>#L7</c>, <c>#L7-L10</c> and <c>(7,16)</c>
   /// are part of the link. See <see cref="FilePosition"/>.<br/>
   /// An unmatched filename with an extension can also link in a folder mentioned by a full
   /// path in the same text. Retain the returned <see cref="IReference"/> for these clicks.<br/>
   /// The path of a file that a diff names, as in <c>+++ b/Shop/Order.cs</c>, links without the <c>a/</c> or <c>b/</c> that git
   /// writes before it. When a checkout has a file at that path from its root, the link leads to no other file there. Retain
   /// the returned <see cref="IReference"/> for these clicks too.<br/>
   /// An sname that <see cref="SourceIndex.SnameFilter"/> excludes doesn't link, unless a diff names a file by it.
   /// </remarks>
   /// <param name="text">The text to search, from a single message to an entire transcript.</param>
   /// <param name="cancellationToken">Cancels this scan without interrupting indexing or other scans.</param>
   ValueTask<IReadOnlyList<IReference>> FindLinksAsync(string text, CancellationToken cancellationToken = default);

   /// <summary>
   /// Resolves one whole reference in this local context without splitting it into parts.
   /// Use <see cref="IReference.ResolveAll"/> for every checkout, for siblings from the same message and for files that a diff names.
   /// Ignores <see cref="SourceIndex.SnameFilter"/>.
   /// </summary>
   IReadOnlyList<Destination> Resolve(string reference);

   /// <summary>
   /// Finds files as the user types part of a path, for example to insert a link to one. Nothing typed finds every file.
   /// </summary>
   /// <remarks>
   /// The text matches anywhere in the absolute path, or at the starts of its folders and of the words in them, in the filename
   /// and in the file ending: <c>icker</c>, <c>PowP</c>, <c>powcs</c> and <c>mentpow</c> all find <c>Mentions/PowPicker.cs</c>.
   /// Case is ignored, and <c>/</c> and <c>\</c> mean the same. With one of them, as in <c>Ment/PowP</c>, the last part is the
   /// filename to find, and the folders before it narrow the search. Levels between them can be left out.<br/>
   /// The best matches come first:
   /// <list type="number">
   /// <item>The text is the whole name.</item>
   /// <item>The name starts with the text.</item>
   /// <item>The name contains the text as it was typed.</item>
   /// <item>The text matches the starts of words in the name, or leaves out levels before it.</item>
   /// <item>The text only matches the name together with what comes before it, as <c>mentpow</c> does.</item>
   /// <item>The text matches only what comes before the name, as <c>Mentions</c> does.</item>
   /// </list>
   /// Within each, files in the search scope come before those found only in other checkouts, and short names before long.<br/>
   /// The search runs on a background worker. It finds nothing in a context from <see cref="SourceIndex.ForAbsolutePaths"/>,
   /// where only absolute paths link.
   /// </remarks>
   /// <param name="typed">What the user has typed so far.</param>
   /// <param name="maxHits">How many of the best hits to return.</param>
   /// <param name="cancellationToken">Cancels this search, for example when the user types on.</param>
   ValueTask<SearchResult> SearchFilesAsync(string typed, int maxHits, CancellationToken cancellationToken = default);

   /// <summary>
   /// Finds C# types, members and namespaces as the user types part of an fname, as <see cref="SearchFilesAsync"/> finds files.
   /// </summary>
   /// <remarks>
   /// The text matches the namespaces and types before the name as it matches the folders of a file, and those typed with a dot
   /// narrow the search, as in <c>Ment.PowP</c>. Among equally good matches in the same scope, types come first, then members,
   /// then namespaces.<br/>
   /// Constructors and finalizers repeat the names of their types, so they are only found once the text contains <c>(</c>,
   /// or when <paramref name="includesKind"/> leaves out every kind of type that declares constructors.
   /// </remarks>
   /// <param name="typed"><inheritdoc cref="SearchFilesAsync" path="/param[@name='typed']/node()"/></param>
   /// <param name="maxHits"><inheritdoc cref="SearchFilesAsync" path="/param[@name='maxHits']/node()"/></param>
   /// <param name="includesKind">
   /// Whether to find symbols of a kind, such as <c>kind => kind is LinkKind.Symbol.Type.Interface</c>. Both
   /// <see cref="SearchResult.Hits"/> and <see cref="SearchResult.TotalCount"/> include only those. <see langword="null"/>
   /// finds every kind. It's called on the background worker, many times and in no particular order.
   /// </param>
   /// <param name="cancellationToken"><inheritdoc cref="SearchFilesAsync" path="/param[@name='cancellationToken']/node()"/></param>
   ValueTask<SearchResult> SearchSymbolsAsync(string typed, int maxHits, Func<LinkKind, bool>? includesKind = null,
                                              CancellationToken cancellationToken = default);

   /// <summary>
   /// Signals that the links in previously scanned text may be affected, by an update after changes in any indexed folder
   /// or by a new <see cref="SourceIndex.SnameFilter"/>.
   /// A view can schedule another call to <see cref="FindLinksAsync"/> for its visible text.
   /// Notifications can arrive on a background thread.
   /// </summary>
   event Action Changed;
}

/// <summary>One occurrence of a link in the original text.</summary>
/// <param name="Range">The zero-based, end-exclusive slice to make clickable.</param>
/// <param name="Link">The link whose <see cref="ILink.Text"/> is exactly <c>text[range]</c>.</param>
public readonly record struct LinkSpan(Range Range, ILink Link);
