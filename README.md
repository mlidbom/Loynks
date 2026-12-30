# Loynks

Loynks finds references to files and C# declarations in text. A chat view can turn
`Order.Save` into a link and open the method in the worktree that the message refers to.
When an edit moves the method, the same link opens its new position after the next update.

## Install

Use .NET 11 on Windows. Add the [shared NuGet feed](https://nuget.compze.net/index.json)
alongside nuget.org. If you use package source mapping, map the pattern `*` to both sources.
Add a single package reference to `Loynks`.

Loynks reads Git repositories with [a fork of LibGit2Sharp](https://github.com/mlidbom/libgit2sharp)
that comes with it from the shared feed. Relative worktrees work without configuring Git in the
application. Loynks leaves the library's process-wide settings alone.

An application that uses LibGit2Sharp itself must use the same fork, since a process can load only one.
Both have the package id `LibGit2Sharp`. NuGet reports an official version as a conflict with Loynks.

Git refuses a repository in a folder that belongs to another user, and so does Loynks:
`SourceIndex.GetDiagnostics()` reports the folder, and the other folders remain searchable. To index it,
become the folder's owner, or trust that one folder with Git's `safe.directory` setting.

## Find links

```csharp
using Loynks;

var folder = Directory.GetCurrentDirectory();
var config = new SourceIndexConfig([new WatchFolderConfig(folder)]);
using var index = await SourceIndex.WatchAsync(config);
var context = index.ForDirectory(folder);

// A one-shot query needs a complete initial scan.
await index.CatchUpAsync();

var message = "See Order.Save and Purchases.cs:7:16.";
foreach (var reference in await context.FindLinksAsync(message))
{
   Console.WriteLine(message[reference.Range]);
   foreach (var match in reference.ResolveAll())
   {
      Console.WriteLine($"{message[match.Range]} in {match.Root} (local: {match.IsLocal})");
      foreach (var destination in match.Destinations)
         Console.WriteLine(destination.FilePath);
   }
}
```

## Read a reference across worktrees

`ILinkContext.FindLinksAsync` returns the longest matches across the folders of one
`Loynks.SourceIndex`. Suppose a message says `NewOrder.Save`. One checkout declares
`NewOrder.Save` and the current checkout still declares `OldOrder.Save`.

- `IReference.Text` covers the whole qname. `IReference.Kinds` describes its whole matches.
- `IReference.LocalLinks` keeps the current checkout’s links. In this example that is the
  method part alone. Flattening the local links in message order gives the previous scan result.
- `IReference.ResolveAll()` returns both matches. Each `Loynks.ReferenceMatch` gives the
  original message range, root, locality and destinations. All ranges use the original message,
  including when a match covers only part of the reference.

A namespace opens at one declaration per checkout. The shortest relative path wins, then
ordinal path order and source position. Distinct namespaces sharing a suffix remain distinct.

## Link the files in a diff

git writes `a/` and `b/` before the paths of the files in a diff. In the lines that name a file, the path links without them:

```diff
--- a/Shop/Order.cs
+++ b/Shop/Order.cs
```

- This applies to a line `--- a/…` followed by a line `+++ b/…`, to `diff --git a/… b/…`, and to an added or deleted file, where one
  of the paths is `/dev/null`. Anywhere else in a text, `b/Shop/Order.cs` is a path to a folder named `b`.
- git writes some paths in quotes, with escape sequences for letters outside ASCII: `+++ "b/Caf\303\251.md"` leads to `Café.md`. The
  link is `Caf\303\251.md`, as it's written.
- git writes the path from the root of the checkout. `b/README.md` leads to the `README.md` at the root, even when other folders
  have one. When there is no file at the root with that path, all files whose paths end that way match, as for other paths.
- Nothing in these lines links to a symbol, and `SnameFilterConfig` doesn't apply to them.

## Choose which snames link

By default, every word that is also the sname of a symbol, a namespace or a file links, such as `once` when a method has that
sname. `SnameFilterConfig` has a property for each rule that limits this. Each is off by default, and each can be bound to a
control in an application's settings:

```csharp
var config = new SourceIndexConfig([new WatchFolderConfig(folder)])
{
   SnameFilter = new()
   {
      RequireCamelCaseForLowercase = true,
      RequirePascalCaseAtSentenceStart = true,
      ExcludeSingleWordFiles = true,
      MinimumWordLength = 4
   }
};
```

- **`SnameFilterConfig.RequireCamelCaseForLowercase`:** an sname that starts with a lowercase letter only links if it is
  camelCase. `orderId` links, `once` doesn't.
- **`SnameFilterConfig.RequirePascalCaseAtSentenceStart`:** at the start of a sentence, a capitalized sname only links if it
  has another capital. `OrderLine` links there, `Order` doesn't. A sentence starts after a period, question mark or
  exclamation mark and a space, on the same line. The start of a line, a list item and the text after a colon don't count.
- **`SnameFilterConfig.ExcludeSingleWordFiles`:** a single word doesn't link to a file with that name. `tools/gradlew` links,
  `gradlew` doesn't. `pre-push` and `TestUsingWildcards` aren't single words, and link. A word can still link to a symbol with
  the same sname, but then no longer leads to the file. Without this rule, a word that is also the name of a file always links,
  whatever the two rules above say.
- **`SnameFilterConfig.MinimumWordLength`:** a shorter word doesn't link, neither to a symbol nor to a file. With 4, `Core`
  links, `API` doesn't. The default, 1, excludes nothing.

Snames with a digit or an underscore, such as `_folder`, always link. So do qnames, paths and filenames with an extension.
Searches and `ILinkContext.Resolve` ignore the rules.

Set `SourceIndex.SnameFilter` to change the rules while the index runs. No files are read again, and `ILinkContext.Changed`
tells the views to rescan their text.

## Search while the user types

`ILinkContext.SearchFilesAsync` and `ILinkContext.SearchSymbolsAsync` find files and symbols from part of a path or fname,
for example to let the user pick one and insert a link to it.

```csharp
var result = await context.SearchSymbolsAsync("Ord.Sa", maxHits: 100);
foreach (var hit in result.Hits)
{
   Console.WriteLine($"{hit.Reference} ({hit.Fname})");
   foreach (var place in hit.Places)
      Console.WriteLine($"   {place.Root} (local: {place.IsLocal})");
}
Console.WriteLine($"{result.Hits.Count} of {result.TotalCount}");
```

- The text matches anywhere in the fname of a symbol or the absolute path of a file, without regard to case: `icker` finds
  `PowPicker`. It also matches the starts of levels and of the words in them: `PowP` finds `PowPicker`, `mentpow` finds
  `Mentions.PowPicker`, and `powcs` finds `PowPicker.cs`.
- With a dot or a slash, as in `Ment.PowP` or `Mentions/PowP`, the last part is the name to find. The parts before it narrow
  the search, and levels between them can be left out. `/` and `\` mean the same.
- The best matches come first:
  1. The text is the whole name.
  2. The name starts with the text.
  3. The name contains the text as it was typed.
  4. The text matches the starts of words in the name, or leaves out levels before it.
  5. The text only matches the name together with what comes before it, as `mentpow` does.
  6. The text matches only what comes before the name. `Pow` finds everything in the namespace `Cloyt.Pows` this way.
- Within each, local hits come before those found only in other checkouts, then types, members and namespaces, and short
  names before long.
- `SearchHit.Reference` is what to insert. It is the qname, or more of the namespace or path when the qname fits something
  else in the watched folders. `SearchHit.Fname` is the fname of a symbol. A file has an absolute path in each checkout.
- A hit has every checkout with that name in `SearchHit.Places`, local ones first. The places after the first are
  duplicates: the same fname and kind of symbol, or the same path in another worktree of the same repository. Their
  contents can differ. `SearchHit.IsLocal` is false when only other checkouts have it.
- `includesKind` limits the search to the kinds the user has chosen, and the total then counts only those. `LinkKind` has
  levels, so it can include all types, or only interfaces:
  `context.SearchSymbolsAsync("Ord", maxHits: 100, kind => kind is LinkKind.Symbol.Type.Interface)`.
- Constructors and finalizers repeat the names of their types. They are only found once the text contains `(`, or when
  `includesKind` leaves out every kind of type that declares constructors: classes, structs and records.

## Keep a view current

- Share one index across the folders you watch. Create a context for each working
  directory. A checkout includes its nested repositories, even when its own Git
  rules ignore them. An ordinary directory includes its descendants.
- `SourceIndex.WatchAsync` checks the roots and starts indexing in the background. A view can
  scan text right away. Subscribe to `ILinkContext.Changed` to rescan visible text when any
  watched folder changes what links. The notification can arrive on a background thread.
- The index updates at most once a minute. The first change starts the wait, and one update then
  covers everything that changed meanwhile. A link to a new file or symbol can therefore take up to
  a minute to appear, and until the update a link can open at a symbol's old line.
  Set `SourceIndexConfig.UpdateInterval` to choose another interval:
  `new SourceIndexConfig(folders) { UpdateInterval = TimeSpan.FromSeconds(30) }`.
- Keep the returned `Loynks.IReference` with the text. On click, use `IReference.ResolveAll()`
  for all matches or `ILink.Resolve()` on a local link. `ILinkContext.Resolve` still looks up a
  whole spelling locally. Offer every match when the reference is ambiguous.
  C# matches respect case. File matches ignore case.
- Use `SourceIndex.CatchUpAsync` when you need changes saved by the time of the call. It reads
  everything at once instead of waiting for the next update, as the first scan does.
  Use `SourceIndex.GetDiagnostics()` to inspect any files or folders that couldn't be read.
- A full local path outside the watched folders requests a background check.
  Pass variable overrides to `SourceIndex.ForDirectory` when a message has its own `%TEMP%`.
- Use `SourceIndex.ForAbsolutePaths()` when there is no working directory. Call `ILinkContext.FindLinksAsync`
  once per message. A bare filename such as `after.png` can link beside an explicit
  `C:\Shots\before.png` in the same message. Keep the returned link for clicks.
  The filename alone lacks the folder supplied by the message.

Loynks stores a disposable declaration cache in the user's temporary folder, so that a restart
doesn't parse unchanged C# files again.
It checks working file contents and rebuilds the set of paths at each start.
Each set of watched folders has a cache of its own. When Loynks saves one, it deletes those that no program has used for two weeks.
When a watched folder contains the temporary folder, as a home folder does, Loynks stores the cache only
if Git ignores the temporary folder. Otherwise the cache would itself link and cause updates.

## Client specifications

Supply a `Loynks.InMemorySourceIndex` wherever the application normally takes a `Loynks.SourceIndex`.
Leave it empty in unrelated scenarios. It only sees data you supply, even for absolute paths.

```csharp
using var index = new InMemorySourceIndex();
index.AddFile(@"C:\Shop\Terms.md");
index.AddMethod("Shop.Order.Save", @"C:\Shop\Order.cs", line: 7);
var context = index.ForDirectory(@"C:\Shop");
var reference = (await context.FindLinksAsync("Order.Save")).Single();
var localLink = reference.LocalLinks.Single().Link;
```

`InMemorySourceIndex.AddType` supplies a class and its namespace. Use `InMemorySourceIndex.AddSymbol` for other declaration kinds.
`InMemorySourceIndex.RemoveFile` removes the file and its declarations. Changes take effect immediately,
including on previously drawn links. No Git checkout or source parsing is required.
`InMemorySourceIndex.AddRepository` makes folders worktrees of one repository, so that a search finds the same file in
several of them as one hit.

## Building Loynks from source

Building needs only the .NET 11 SDK. The specifications create real worktrees with Git 2.48 or later.
