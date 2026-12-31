# Changelog

## [Unreleased]

### Changed

- An index takes less memory: 15 MB less for 670,000 files.

## [0.10.4-alpha] - 2026-12-31

### Fixed

- A folder, C# file or checkout that is deleted while Loynks scans the watched folders counts as gone. Until now,
  `SourceIndex.GetDiagnostics` could report it as unreadable until the next update, and `SourceIndex.CatchUpAsync` then threw an
  `IOException`. That happened mostly while a Git worktree was removed. Such a C# file could also still link until then.
- A folder that exists but can't be read is still reported, and so is a watched folder that is missing.

### Changed

- Nothing else: the public API and the declaration cache format are the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.10.3-alpha] - 2026-12-31

### Fixed

- A disposed `SourceIndex` releases everything that it has read. Until now, all of it stayed in memory for as long as the application
  referenced the index or something from it, such as an `ILinkContext`, an `ILink` or an `IReference` in a hidden view. An
  application that replaces its index then kept each old one: about 430 MB each for 560,000 files.
- It also releases the handlers of `ILinkContext.Changed`. Removing one after the index was disposed still works.
- Saving the declaration cache no longer builds the whole file in memory first. For a cache of 45 MB, it allocates 2 MB instead of
  136 MB.

### Changed

- Nothing else: the public API and the declaration cache format are the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.10.2-alpha] - 2026-12-30

### Fixed

- The paths of the files that a diff names link, in `--- a/Shop/Order.cs`, `+++ b/Shop/Order.cs` and
  `diff --git a/Shop/Order.cs b/Shop/Order.cs`. The link is the path without the `a/` or `b/` that git writes before it. Until now,
  the path didn't link, but a folder in it did when a namespace had the same sname.
- That includes paths that git writes in quotes, as in `+++ "b/Caf\303\251.md"` for `Café.md`. The link is the path as it's written.
- Such a path leads to the file at the root of the checkout. `b/README.md` doesn't offer the `README.md` of other folders, unless
  there is none at the root.
- A text with more than about 32,000 characters in a row that look like one path no longer ends the search for links in the whole
  text with a `PathTooLongException`. A picture written as base64 in quotes can look like that, and so can a line of that length with
  a path in quotes near its start.

### Changed

- Nothing else: the public API and the declaration cache format are the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.10.1-alpha] - 2026-12-28

### Fixed

- A path links as a whole when its folders or its filename have punctuation that Windows allows in them, such as
  `C:\Dev\Fix this. Now\Order.cs`, `C:\Dev\can't read (yet) - why\Order.cs`, `ICodexFixture{TCodex}.cs` and `a--b.md`. Until now,
  Loynks stopped reading at the punctuation, also in most quotes, so a full path to a file in a worktree with such a name didn't
  link. This applies to files outside the watched folders too.
- A `file:///` link with escaped characters, such as `file:///C:/Shop/Shop%20Docs/Terms.md`, links.
- A message with many full paths and many bare filenames, all of files that don't exist, no longer keeps the disk busy for seconds.
  Loynks looked for each filename in each path, in case the path was a folder's. Now it first checks whether that folder exists.
  With 400 of each, that takes 0.05 s in the background instead of 4 to 10 s.

### Changed

- Nothing else: the public API and the declaration cache format are the same, and a transcript of 2.9 million characters takes as
  long to scan as before.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.10.0-alpha] - 2026-12-27

### Added

- Two more rules for which snames in a text link, in `SnameFilterConfig`. Both are off by default.
  - `SnameFilterConfig.ExcludeSingleWordFiles`: a single word such as `branch` or `LICENSE` no longer links to a file with that
    name. `tools/gradlew`, `pre-push` and filenames with an extension still link. Until now, `branch` linked even with
    `SnameFilterConfig.RequireCamelCaseForLowercase` on, if a file anywhere in the watched folders had that name, as in the
    test data of a Git library.
  - `SnameFilterConfig.MinimumWordLength`: a shorter word doesn't link. With 4, `Core` links, but `I`, `On` and `API` don't.

### Changed

- Nothing for an application that doesn't use the new rules. The declaration cache format is the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.9.0-alpha] - 2026-12-26

### Added

- Choose which snames in a text link, with `SourceIndexConfig.SnameFilter`. `SnameFilterConfig` has a property for each rule,
  which a client can bind to a checkbox. Both are off by default, and then everything links as before.
  - `SnameFilterConfig.RequireCamelCaseForLowercase`: `orderId` links, but an ordinary word such as `once` doesn't.
  - `SnameFilterConfig.RequirePascalCaseAtSentenceStart`: after the end of another sentence on the same line, `OrderLine`
    links, but `Order` doesn't.
- Change the rules while the index runs, with `SourceIndex.SnameFilter`. No files are read again, and
  `ILinkContext.Changed` tells the views to rescan their text.

### Changed

- Only an application's own implementation of `SourceIndex` needs the new property. The declaration cache format is the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.8.3-alpha] - 2026-12-26

### Fixed

- Loynks now deletes the declaration caches that no program has used for two weeks, whenever it saves one. Each set of watched
  folders has a cache of its own in the user's temporary folder, and Loynks never deleted any: after two weeks of
  development, one machine had 115 of them, 764 MB in all.
- An index whose cache was deleted while it runs saves it again after its next full scan, even if no C# file has changed.
- The public API and the declaration cache format are unchanged. Earlier versions don't mark the caches they use, so a program
  on one of them can lose its cache to a program on this version. Its next start is then slower, once.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.8.2-alpha] - 2026-12-26

### Changed

- After a worktree was added or removed, or a build added folders, the next update of a large index costs less than half
  the processor time. With 430,000 files, it takes 2.1 s instead of 4.3 s after a worktree with 9,100 files was added,
  1.0 s instead of 2.9 s after it was removed, and 0.02 s instead of 0.4 s after a build.
- The public API and the declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.8.1-alpha] - 2026-12-26

### Fixed

- A restart is now fast also when a watched folder contains the user's temporary folder and Git ignores the temporary folder,
  as in a home folder that is a repository. Loynks never saved its declaration cache there, so each start parsed every C#
  file. Over 705,000 files, 62,000 of them C#, a restart now takes 9 seconds instead of 18 to 19.
- Where Git doesn't ignore the temporary folder, Loynks still writes nothing in a watched folder.
- Loynks no longer creates a missing temporary folder to save the cache in.
- The public API and the declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.8.0-alpha] - 2026-12-25

### Changed

- `ILinkContext.SearchFilesAsync` and `ILinkContext.SearchSymbolsAsync` match anywhere in the absolute path or the fname,
  not only the starts of words in the name: `icker` finds `PowPicker`, `mentpow` finds `Mentions.PowPicker` without the dot,
  and `powcs` finds `PowPicker.cs`.
- Matches in the name come before those that need its namespaces, types or folders. In the name, one that contains the text
  as it was typed comes before one that matches only by the starts of words.
- A search finds many more hits than before, since `Pow` also finds everything in `Cloyt.Pows`. The best are still first in
  `SearchResult.Hits`, and `SearchResult.TotalCount` counts all of them.
- Searching for symbols takes two to three times as long, since every fname is compared. In six worktrees of a repository with
  69,000 symbols, most searches take 40 to 100 ms. One letter finds nearly everything and takes about 300 ms. The search
  for the next letter can cancel it at once.
- The public API and the declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.7.0-alpha] - 2026-12-25

### Added

- Limit a search for symbols to the kinds the user has chosen, with the `includesKind` parameter of
  `ILinkContext.SearchSymbolsAsync`, such as `kind => kind is LinkKind.Symbol.Type.Interface`. When it leaves out every
  kind of type that declares constructors, those are found without typing `(`.

### Changed

- `includesKind` comes before the cancellation token of `ILinkContext.SearchSymbolsAsync`. Recompile code that calls it, and
  name the argument `cancellationToken:` if you pass one without `includesKind`. An application's own implementation of
  `ILinkContext` needs the new parameter. The declaration cache format is the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.6.0-alpha] - 2026-12-25

### Added

- Find files and symbols as the user types part of a name, with `ILinkContext.SearchFilesAsync` and
  `ILinkContext.SearchSymbolsAsync`. `PowP` and `Mentions.PowP` find `PowPicker`. Each `SearchHit` has the reference to
  insert in a text, the fname of a symbol, and every checkout that has it, local ones first.
- Supply the worktrees of a repository to a client specification with `InMemorySourceIndex.AddRepository`.

### Changed

- Loynks needs `LibGit2Sharp` 0.32.1-compze.6 or later from the shared feed. An application that references an older
  version of the fork itself must update it.
- Existing calls compile and behave as before. Only an application's own implementation of `ILinkContext` needs the two
  new methods. The declaration cache format is the same.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.5.2-alpha] - 2026-12-24

### Changed

- Allow applications to use Compze.Threading 0.33.x. The same package still supports
  0.29.x, 0.30.x, 0.31.x and 0.32.x, so applications can update Loynks before upgrading Compze.
  The public API and declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.5.1-alpha] - 2026-12-24

### Changed

- The index reads file notifications into a buffer of 256 KB per watched folder instead of 64 KB, so Windows drops
  fewer of them when many files change at once. After a loss, the next update has to reread the whole folder.
  Folders on a network keep 64 KB, the most that Windows accepts for them.
- The public API and the declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.5.0-alpha] - 2026-12-24

### Changed

- The index updates at most once a minute instead of within milliseconds. The first change starts the wait,
  and one update then covers everything that changed meanwhile. A link to a new file or symbol can
  take up to a minute to appear, and until the update a link can open at a symbol's old line.
  The first scan and `SourceIndex.CatchUpAsync` still read everything at once.
- Existing code compiles and runs unchanged. The declaration cache format is the same.

### Added

- Choose another interval with `SourceIndexConfig.UpdateInterval`, for example
  `new SourceIndexConfig(folders) { UpdateInterval = TimeSpan.FromSeconds(30) }`.

### Fixed

- Deleting a folder while the index was reading a file in it could fail that update and lose its changes.

Install `Loynks` from the [shared feed](https://nuget.compze.net/index.json).

## [0.4.0-alpha] - 2026-12-22

### Packaging

- Loynks reads Git repositories with [a fork of LibGit2Sharp](https://github.com/mlidbom/libgit2sharp)
  instead of its own build of libgit2. The package `LibGit2Sharp` 0.32.1-compze.4 or later comes with
  Loynks from the shared feed. Relative worktrees still need no setup.
- An application that uses LibGit2Sharp itself must move to the same fork. NuGet reports an official
  version as a conflict.
- The public API, declaration cache format and supported Compze.Threading versions are unchanged.

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

## [0.3.4-alpha] - 2026-12-21

### Changed

- Allow applications to use Compze.Threading 0.32.x. The same package still supports
  0.29.x, 0.30.x and 0.31.x, so applications can update Loynks before upgrading Compze.
  The public API and declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

## [0.3.3-alpha] - 2026-12-18

### Fixed

- Index Git repositories with relative worktree paths, including both the main
  checkout and linked worktrees. Applications need no Git initialization.
- When Git cannot open one repository, healthy folders remain searchable.
  `SourceIndex.GetDiagnostics()` reports the problem and `SourceIndex.CatchUpAsync()`
  still signals that the scan is incomplete.

### Packaging

- Loynks ships a private Windows build of libgit2 1.9.8. It leaves the host’s Git
  extension settings alone. Applications using LibGit2Sharp directly should reference
  it themselves because Loynks no longer brings it in transitively.
- The public API, declaration cache format and supported Compze.Threading versions
  are unchanged.

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

## [0.3.2-alpha] - 2026-12-18

### Changed

- Allow applications to use Compze.Threading 0.31.x. The same package still supports
  0.29.x and 0.30.x, so applications can update Loynks before upgrading Compze.
  The public API and declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

## [0.3.1-alpha] - 2026-12-18

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).
The public API and declaration cache format are unchanged from 0.3.0-alpha.

### Changed

- Apply changes from a watcher batch together. Single saves reuse unchanged blocks of large symbol groups.
- Reuse directory lookups within a click that resolves many declarations.

In [four paired trials](https://github.com/mlidbom/Loynks/blob/v0.3.1-alpha/dev_docs/measurements/BatchedEdits/README.md)
across 13 generated worktrees, median allocations for moving, renaming and removing a folder
of 120 files fell from 300 MiB to 8.9 MiB. Ten saves fell from 7.2 MiB to 0.8 MiB.

## [0.3.0-alpha] - 2026-12-18

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

### Breaking changes

- `ILinkContext.FindLinksAsync` now returns `Loynks.IReference` occurrences across all folders of the index.
  Use `IReference.LocalLinks` for the previous checkout-specific spans. Use `IReference.ResolveAll()` for
  current destinations grouped by original text range, checkout or folder, and locality.
- `ILinkContext.Changed` can now fire for changes outside the current checkout.
- Removed `ILinkContext.TypesInNamespace`. A namespace opens at one declaration per checkout.
  The shortest relative path wins, then ordinal path and source position.
- Existing declaration caches rebuild once on startup.

See the [migration example](https://github.com/mlidbom/Loynks/blob/v0.3.0-alpha/README.md#read-a-reference-across-worktrees)
and [timings](https://github.com/mlidbom/Loynks/blob/v0.3.0-alpha/dev_docs/measurements/2026-12-18-references-across-folders.md).

## [0.2.2-alpha] - 2026-12-18

### Fixed

- Applications can now use Compze.Threading 0.30.0 without a NuGet dependency warning.
  Loynks still supports 0.29.x, so applications can update Loynks before upgrading Compze.
  The public API and declaration cache format are unchanged.

Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

## [0.2.1-alpha] - 2026-12-17

This preview keeps the public API and declaration cache format from 0.2.0-alpha.
Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).

### Changed

- Share C# declarations and their lookup keys across worktree copies. Text scans read link kinds directly.
- Create symbol destinations on demand. This reduces startup pauses at the cost of more allocation when opening large pickers.

In four paired cached starts of an Avalonia window, the median longest UI timer gap fell from
201 ms to 87 ms. See the [measurements and trade-offs](https://github.com/mlidbom/Loynks/blob/v0.2.1-alpha/dev_docs/measurements/StartupPauses/README.md).

## [0.2.0-alpha] - 2026-12-17

This preview targets .NET 11 on Windows. Install `Loynks` from the [shared feed](https://nuget.deskmancer.com/index.json).
Consumers using Compze.Threading should use the 0.29 minor line.

### Added

- Use `InMemorySourceIndex` in client specifications to supply files and C# declarations without touching the disk.
- List types in a namespace and its descendants with `ILinkContext.TypesInNamespace`.
- Use `SourceIndex.ForAbsolutePaths` for messages without a known working directory.
- Supply multiple values for a path variable with `ILinkContext.WithVariable`. All matches are offered unless the caller selects `VariableResolution.FirstExisting`.
- Match partial file paths, shell variable spellings, single-line fragments and colon ranges. Keep qualified symbol suffixes and recognise methods separated by a slash.
- Link a sibling filename in the same message as a full path. Retain the returned `ILink` for clicks that need that message's folders.

### Changed

- Batch Windows filesystem notifications on a sleeping reader per watched root and combine overflow recovery. Explicit catch-up still covers all roots.
- Rebuild older declaration caches once to preserve namespace information for nested types.
- Require Compze.Threading 0.29.x. Earlier versions have incompatible binary signatures. Client implementations of `SourceIndex` and `ILinkContext` need the new members above.

### Fixed

- Keep independently watched roots isolated when a parent Git repository supplies the ignore rules.

## [0.1.0-alpha] - 2026-12-17

### Added

- Find file paths, namespaces and C# declarations in text, including ambiguous matches and file positions.
- Watch multiple folders and Git worktrees, including nested repositories. Resolve saved links against the latest index.
- Scan messages asynchronously, receive change notifications and wait explicitly for indexing when needed.
- Reuse C# declarations across restarts by working-file content and report indexing issues separately.

This first preview targets .NET 11 on Windows. Install the single `Loynks` package from the [shared feed](https://nuget.deskmancer.com/index.json).
