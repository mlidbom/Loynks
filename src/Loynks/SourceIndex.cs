namespace Loynks;

/// <summary>
/// Keeps track of the files and C# declarations under a set of folders.
/// Views of different worktrees can share one index.
/// </summary>
/// <example>
/// <code>
/// using var index = SourceIndex.Watch(@"C:\Dev\Shop", @"D:\Worktrees", @"E:\Notes");
/// var context = index.ForDirectory(@"D:\Worktrees\Shop\pricing");
///
/// foreach (var (range, link) in await context.FindLinksAsync(message))
///    view.AddLink(range, link.Kinds, async () => view.ShowDestinations(await link.ResolveAsync()));
///
/// await view.ShowUntilClosedAsync();
/// </code>
/// </example>
public abstract class SourceIndex : IDisposable
{
   /// <summary>
   /// Starts indexing the given folders in the background. Each checkout contributes its
   /// tracked files and any untracked files Git doesn't ignore. Ordinary folders work too.
   /// </summary>
   /// <param name="folders">Independent absolute paths. Each folder can be on a different drive.</param>
   /// <remarks>
   /// A nested checkout contributes its own files even when its parent ignores it.
   /// An ignored directory that isn't itself a checkout is skipped along with its contents.
   /// </remarks>
   // wip: Only the public API is drafted.
   public static SourceIndex Watch(params string[] folders) => throw new NotImplementedException();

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
