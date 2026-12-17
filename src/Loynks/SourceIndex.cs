namespace Loynks;

/// <summary>
/// Keeps track of the files and C# declarations under a set of folders.
/// Views of different worktrees can share one index. Only <see cref="CatchUpAsync"/>
/// waits for disk access, indexing or C# parsing.
/// </summary>
/// <example>
/// <code>
/// var config = new SourceIndexConfig(
/// [
///    new WatchFolderConfig(@"C:\Dev\Shop"),
///    new WatchFolderConfig(@"D:\Worktrees"),
///    new WatchFolderConfig(@"E:\Notes")
/// ]);
/// using var index = SourceIndex.Watch(config);
/// var context = index.ForDirectory(@"D:\Worktrees\Shop\pricing");
///
/// async Task ShowLinksAsync(string message, CancellationToken token)
/// {
///    var links = await context.FindLinksAsync(message, token);
///    foreach (var (range, link) in links)
///       view.AddLink(range, link.Kinds, () => view.ShowDestinations(link.Resolve()));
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
   /// Returns immediately and starts indexing the configured folders in the background.
   /// Each checkout contributes its tracked files and any untracked files Git doesn't ignore.
   /// Ordinary folders work too.
   /// </summary>
   /// <param name="config">The settings shared by all views of this index.</param>
   /// <remarks>
   /// A nested checkout contributes its own files even when its parent ignores it.
   /// An ignored directory that isn't itself a checkout is skipped along with its contents.
   /// </remarks>
   // wip: Only the public API is drafted.
   public static SourceIndex Watch(SourceIndexConfig config) => throw new NotImplementedException();

   /// <summary>
   /// Waits for initial indexing and all changes saved in the watched folders by the time
   /// of this call, including changes whose notifications haven't arrived yet.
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
   /// Interprets relative paths from <paramref name="workingDirectory"/>. Searches are confined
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

   /// <summary>Stops watching and ends the lifetime of all contexts and links from this index.</summary>
   public abstract void Dispose();
}
