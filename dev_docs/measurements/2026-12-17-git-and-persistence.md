# Git access and declaration caching, 17 December 2026

**Start with LibGit2Sharp. Cache parsed declarations across starts, keyed by the bytes on disk.**
Rebuild which paths each worktree contains. Keep that mapping separate from the shared symbol lookup.

These are results from a disposable .NET prototype. At measurement time Loynks itself had an API draft.
The prototype measured how soon it could find a file and a declaration by exact reference. It did
not scan chat transcripts or render a GUI.

## What made links available sooner?

[Individual runs](2026-12-17-git-and-persistence-startup.csv). Medians of five fresh processes per
combination, with the run order rotated. Each row uses a separate symbol lookup per worktree and
one set of declarations per distinct content. Times run from the start of managed code through the
first successful checks in one worktree and then all four. The OS file cache was warm.

| Git reader | Declaration cache at start | First worktree | All four | CPU, all four |
| --- | --- | ---: | ---: | ---: |
| LibGit2Sharp, selective ignore checks | Empty | 1,207 ms | 2,626 ms | 7.72 s |
| LibGit2Sharp, selective ignore checks | Restored | 301 ms | 893 ms | 1.59 s |
| Direct reader | Empty | 1,157 ms | 2,670 ms | 7.66 s |
| Direct reader | Restored | 284 ms | 917 ms | 1.61 s |

With the library, sharing parsing only within each worktree took 3,675 ms for all four (three runs).
Sharing across worktrees cut the number of parses from 26,156 to 10,628. Even then, parsing and
extracting declarations took 1,765 ms of the 2,626 ms. A separate dotTrace thread-time sample of a
fresh build with a shared lookup attributed about 5.34 CPU seconds to that phase, including 4.98
seconds under Roslyn's `ParseText`.

MemoryPack wrote 18.1 MiB in 45 ms after the last lookup and loaded it on restart in 77 ms.
Restoring still included reading and hashing every C# working file, around 290 ms, and rebuilding
the lookup. One edit with the same length and the original timestamp restored caused exactly one
parse. Only the edited worktree returned the new symbol. That restart took 901 ms (three runs).

**Design implication.** Keep the cache disposable and version it with the parser and the declaration
format. Saved files can differ from Git's index. An unchanged Git object ID or timestamp alone
must never substitute for the working content in this scheme.

## Does a custom Git reader pay for itself?

Nine warm passes per method, rotating the order. The full walk includes the index read, working
directory enumeration, checking for nested checkouts, and deciding which files to include.

| Operation across four worktrees | Median | Range |
| --- | ---: | ---: |
| LibGit2Sharp, read tracked paths and object IDs | 35 ms | 33–55 ms |
| Direct reader, read tracked paths and object IDs | 6 ms | 3–15 ms |
| LibGit2Sharp, ask about every directory and untracked file | 591 ms | 575–608 ms |
| LibGit2Sharp, skip directory checks for known parents of tracked files | 245 ms | 235–251 ms |
| Direct reader, full walk | 212 ms | 205–218 ms |

The selective walk descends into known parents of tracked files. It still checks untracked files
and directories with no tracked descendants. A nested checkout starts a new scope even if its parent
would ignore it. This saved 346 ms. Taking on a custom reader saved another 33 ms in isolation.
The end-to-end ranges for the two faster options overlapped.

All three walks matched Git on 30,123 included paths and their tracked or untracked status. All
30,095 outer index paths and object IDs matched. The reference was
`git ls-files -z --cached --others --exclude-standard --stage` in each repository, retaining files
present on disk, plus a separate comparison against `git ls-files -z --cached --stage`.

The direct reader covered only the [index format](https://git-scm.com/docs/gitformat-index)
present here (SHA-1, version 2, no conflicts) and the [ignore patterns](https://git-scm.com/docs/gitignore)
needed for these trees. This comparison says nothing about its correctness on other repositories.

## How much memory does another worktree cost?

Managed MiB retained after forced collection in separate runs. Both layouts share declarations by
content. The second also shares a lookup from symbol to declarations and maps content to file paths
in each worktree. The restored cache includes all four trees' declarations from the start.

| Layout | One tree | Two | Three | Four |
| --- | ---: | ---: | ---: | ---: |
| Empty cache, lookup per tree | 74.0 | 116.5 | 146.6 | 176.2 |
| Empty cache, shared lookup | 74.7 | 98.3 | 103.1 | 107.8 |
| Restored cache, lookup per tree | 71.0 | 99.2 | 128.7 | 158.3 |
| Restored cache, shared lookup | 72.7 | 82.0 | 86.8 | 91.5 |

These are medians of two runs per separate layout and three per shared layout. With a restored
cache the full process working set at four trees was 251 versus 233 MiB. The managed saving
doesn't translate directly to process memory. The fourth tree added one distinct C# content.

Both layouts returned equal results on 483,248 combinations of worktree and lookup key.
The shared layout had to assemble each result. A repeated lookup of `Dispose` with 251 matches
took about 10 µs and allocated 20 KiB per call. The per-tree lookup returned an existing list.
Keep destination lists out of the text scan. Measure that trade-off again on the final types.

## How soon did an edit become visible?

One recursive `FileSystemWatcher` per worktree. A worker reread and reparsed one changed file,
updated the per-tree lookup and checked the method's new line. The same method stayed on its
original line in the second worktree. Each save replaced the file atomically, alternating the
method between lines 2 and 42. The timer started immediately before replacement and ended
after lookup. Preparing the replacement and drawing the result were outside the timer.

| Workload | Median | 95th percentile | Maximum |
| --- | ---: | ---: | ---: |
| Small file, 100 edits | 0.44 ms | 0.61 ms | 1.28 ms |
| With 250 more properties, 100 edits | 0.71 ms | 1.14 ms | 39.92 ms |

The first edit after cache restore took **37.4 ms**. Five initial edits were excluded from the
table. Edits were serial, with a 20 ms pause after each result. One initial run failed with a
sharing violation during replacement. The reported run opened the file with read, write and
delete sharing, allowing five bounded retries for a sharing violation. It needed zero retries.

After settling, three quiet ten-second intervals used 15.625 ms of process CPU in total and
received no file notifications. This measures a quiet watcher without polling. The probe handled
one known path. It didn't measure build storms, lost notifications, in-place writes, recovery,
concurrent readers, GUI latency or the completeness guarantee of `CatchUpAsync`.

## Measurement setup

- Windows 11, Ryzen 9 9950X3D, .NET SDK 11.0.101, Release, up to four workers. Git for Windows
  2.56.1, LibGit2Sharp 0.32.0, Microsoft.CodeAnalysis.CSharp 5.12.0, MemoryPack 1.21.4.
- Four detached revisions of one C# codebase in an isolated local clone. The outer trees had
  7,644, 7,204, 7,631 and 7,644 included files including their nested repositories. Git symlinks
  were checked out as text. User and system Git settings were isolated.
- Each tree included a parent-ignored nested repository with its own rules, a file with spaces
  and Unicode, negated patterns, a tracked file under ignored build output, an unstaged edit
  after staging, a tracked deletion and an untracked C# file.
- Trees were processed sequentially. Within each tree, read and hash the working bytes with
  SHA-256, group them, parse misses in parallel, then build exact simple and qualified lookups.
  The probe checked three declaration locations across `#if`, `#elif` and `#else` by blanking
  directive lines. This only tests alternatives consisting of complete declarations.
- In the CSV, durations are milliseconds. Discovery includes watcher setup. Cache writes
  follow the timed lookups. Individual stage medians needn't sum to the median total. The
  shared lookup and one-edit rows are follow-up trials with three processes each.
