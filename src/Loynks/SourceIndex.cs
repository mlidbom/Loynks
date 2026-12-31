using Loynks.Indexing;

namespace Loynks;

/// <summary>
/// Keeps track of the files and C# declarations under a set of folders.
/// Views of different worktrees can share one index. Only <see cref="CatchUpAsync"/>
/// waits for indexing.
/// </summary>
/// <example>
/// <code>
/// var config = new SourceIndexConfig(
/// [
///    new WatchFolderConfig(@"C:\Dev\Shop"),
///    new WatchFolderConfig(@"D:\Worktrees"),
///    new WatchFolderConfig(@"E:\Notes")
/// ]);
/// using var index = await SourceIndex.WatchAsync(config);
/// var context = index.ForDirectory(@"D:\Worktrees\Shop\pricing");
///
/// async Task ShowLinksAsync(string message, CancellationToken token)
/// {
///    var links = await context.FindLinksAsync(message, token);
///    foreach (var reference in links)
///       view.AddLink(reference.Range, reference.Kinds, () => view.ShowMatches(reference.ResolveAll()));
/// }
///
/// context.Changed += view.RequestRefresh;
/// try
/// {
///    await view.ShowUntilClosedAsync(ShowLinksAsync);
/// }
/// finally
/// {
///    context.Changed -= view.RequestRefresh;
/// }
/// </code>
/// </example>
public abstract class SourceIndex : IDisposable
{
   /// <summary>
   /// Checks only that each configured root exists and can be listed. Returns the index
   /// without waiting for any traversal, Git discovery, cache loading or C# parsing.
   /// </summary>
   /// <param name="config">The settings shared by all views of this index.</param>
   /// <param name="cancellationToken">Cancels startup.</param>
   /// <exception cref="DirectoryNotFoundException">A configured root doesn't exist.</exception>
   /// <exception cref="UnauthorizedAccessException">Access to a configured root is denied.</exception>
   /// <exception cref="IOException">A configured root otherwise cannot be read.</exception>
   /// <remarks>
   /// Indexing runs in the background. The first scan starts at once. Later changes wait for an update,
   /// at most one per <see cref="SourceIndexConfig.UpdateInterval"/>.<br/>
   /// Each checkout contributes its tracked files and
   /// any untracked files Git doesn't ignore. Ordinary folders work too.<br/>
   /// A nested checkout contributes its own files even when its parent ignores it.
   /// An ignored directory that isn't itself a checkout is skipped along with its contents.<br/>
   /// Full scans can reuse C# declarations from a disposable cache in the user's temporary
   /// folder. Every startup checks the actual working file contents and rebuilds the paths.
   /// </remarks>
   public static Task<SourceIndex> WatchAsync(SourceIndexConfig config, CancellationToken cancellationToken = default) =>
      FolderIndex.StartAsync(config, Path.GetTempPath(), cancellationToken);

   /// <summary>
   /// Which snames in a text don't link, initially <see cref="SourceIndexConfig.SnameFilter"/>. A change takes effect at once in every
   /// context of this index, without reading any files, and raises <see cref="ILinkContext.Changed"/>.
   /// </summary>
   public abstract SnameFilterConfig SnameFilter { get; set; }

   /// <summary>
   /// Returns a snapshot of outstanding indexing issues from memory. If a subfolder is
   /// unreadable, other files remain searchable. The issue clears when access returns.
   /// A cache access issue can be reported even when the source scan succeeded.
   /// </summary>
   public abstract IReadOnlyList<IndexingIssue> GetDiagnostics();

   /// <summary>
   /// Waits for initial indexing and all changes saved in the watched folders by the time
   /// of this call, including changes whose notifications haven't arrived yet. Reads all watched folders
   /// at once, without waiting for <see cref="SourceIndexConfig.UpdateInterval"/>.
   /// </summary>
   /// <remarks>
   /// On success, subsequent lookups reflect those changes or later edits that superseded them.
   /// The wait includes any previously requested checks of paths outside the watched folders.
   /// Changes and requests made after the call don't extend the wait.<br/>
   /// The task faults if the index cannot give that guarantee, for example if a folder is unreadable.
   /// </remarks>
   /// <param name="cancellationToken">Cancels this wait. The shared index keeps running.</param>
   /// <example>
   /// <code>
   /// // After saving a file, resolve an existing link against the updated index.
   /// await index.CatchUpAsync(cancellationToken);
   /// var destinations = link.Resolve();
   /// </code>
   /// </example>
   public abstract Task CatchUpAsync(CancellationToken cancellationToken = default);

   /// <summary>
   /// Interprets explicit relative paths such as <c>./src/Order.cs</c> from <paramref name="workingDirectory"/>.
   /// A partial path such as <c>src/Order.cs</c> matches every file ending in those path segments. Local matches are confined
   /// to the watched part of its checkout, including nested checkouts. Outside Git the search
   /// covers the directory and its descendants.
   /// </summary>
   /// <param name="workingDirectory">An absolute directory in any one of the watched folders.</param>
   /// <param name="variables">
   /// Values that override the process environment when expanding paths in text. Captured
   /// on creation, so two views of the same directory can interpret <c>%TEMP%</c> differently.
   /// </param>
   public abstract ILinkContext ForDirectory(
      string workingDirectory,
      IReadOnlyDictionary<string, string>? variables = null);

   /// <summary>
   /// Links only absolute local paths, including paths starting with a variable such as <c>%TEMP%</c>.
   /// Use this when the message has no known working directory. An index with no watched roots
   /// can serve these messages and <see cref="CatchUpAsync"/> includes their file checks.
   /// </summary>
   public abstract ILinkContext ForAbsolutePaths(IReadOnlyDictionary<string, string>? variables = null);

   /// <summary>
   /// Stops watching and ends the lifetime of all contexts and links from this index. Releases everything the index has read, even
   /// while the application still references them.
   /// </summary>
   public abstract void Dispose();
}

/// <summary>A problem the index encountered while reading a file or folder.</summary>
/// <param name="Path">The affected file or folder's absolute path.</param>
/// <param name="Reason">Why the index couldn't read it.</param>
public sealed record IndexingIssue(string Path, string Reason);
