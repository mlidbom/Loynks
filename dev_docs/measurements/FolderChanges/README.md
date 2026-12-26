# Processor time of an update after a folder change, 26 December 2026

**In an index of about 430,000 files, the update after a worktree was added now takes 2.1 s of processor time instead of
4.3 s, and after one was removed 1.0 s instead of 2.9 s.** After a build that adds an ignored folder while a file is saved, it
takes 0.02 s instead of 0.4 s. An ordinary folder still costs 0.2 to 0.4 s.

## Results

[All four runs](samples.jsonl), two of each version. Each cell gives the processor time per update in ms: the median of
three, and the three. The third is from the run in which the worktree also had 75,000 ignored files, as a built one does.

| Change | 0.8.0-alpha | The change |
|---|---:|---:|
| A file is saved | 0 | 0 |
| A folder with 5 files is added | 438 (469, 375, 438) | 328 (438, 328, 297) |
| It is renamed | 500 (500, 359, 656) | 375 (375, 438, 281) |
| It is removed | 281 (281, 219, 344) | 234 (250, 234, 203) |
| An ignored folder is added and a file is saved, as in a build | 391 (391, 359, 500) | 16 (31, 16, 16) |
| A worktree with 9,100 files is added | 4,344 (3,047, 4,656, 4,344) | 2,062 (2,062, 1,344, 2,062) |
| It is removed with `git worktree remove --force` | 2,891 (2,484, 2,984, 2,891) | 953 (766, 953, 1,078) |

An update after a worktree was added allocates 178 MiB instead of 412 MiB, and after one was removed 105 MiB instead of
334 MiB.

- **No notifications were lost,** also not with the 75,000 ignored files. So these figures leave out the case in which the
  update rereads the whole watched folder. The change doesn't make rereading cheaper.
- **An ordinary folder that is added or removed is handled as before.** The lower figures only show how much the times
  vary between runs, by up to a quarter, since the machine did other work too.
- The processor time covers the whole process during the update, garbage collection included. It has a resolution of 16 ms.
- The index had 432,000 to 465,000 files, 71,000 to 73,000 of them C#, since other work went on in the watched folders.

## Where the time went

dotTrace sampled the thread time of 0.8.0-alpha during 9 changes of an ordinary folder, 3 builds and 4 changes of a worktree:

| Part of the updates | Time | Per update that does it |
|---|---:|---:|
| A new `Indexing.FileLookup` for all files, when a checkout was added or removed | 4.4 s | 1.1 s |
| A new `Indexing.SymbolLookup` for all files, in the same updates | 4.2 s | 1.1 s |
| Going through all paths for those in the changed folders, in `IndexedSources.Update.ReplaceFolders` and `SourceFiles.Replacing` | 3.7 s | 0.3 s |
| Reading the changed folders | 3.4 s | up to 1.3 s |
| Comparing all paths in `IndexedSources.ChangesSince`, after a rename or a build | 1.4 s | 0.2 s |

## What changed

- **`IndexedSources.Update` changes both lookups file by file for a checkout too,** as it already did for other folders. The
  special case that rebuilt them is gone. Files that stay the same but now belong to another checkout count as changed,
  since their namespaces can then open elsewhere.
- **`IndexedSources.ChangesSince` compares only the files that the update changed.** Only a full scan still compares all.

In a profile of the change, the two lookups together take 0.5 s per worktree, and `IndexedSources.ChangesSince` no longer
shows up.

## What remains

- **Reading the files of a new worktree,** about 1.2 s. Their contents have to be read to know what they declare.
- **Going through all paths for those in the changed folders,** 0.2 to 0.3 s in each update in
  which a folder with indexed files was added or removed. Avoiding that needs a second lookup, of files by folder, which
  every update has to keep in step with the first. At one update a minute that isn't worth it.
- **`SourceFiles.DeclarationsByContent`,** about 0.1 s when a changed folder contains C# files. It finds declarations that
  were already parsed for another file with the same content, and saves parsing a whole worktree.

## Reproduce

From the repository root in PowerShell 7 on Windows with .NET 11 and Git, run [Run.ps1](Run.ps1) as below. `watched.txt`
lists folders to watch as well, one path per line, to make the index large. The trial only reads those. These runs
listed 48 folders with 34 repositories and their worktrees, and used Cloyt as `-Source`, any local Git repository with
`.csproj` files and ignored `obj` folders.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksFolders-").FullName
$trial = './dev_docs/measurements/FolderChanges/Run.ps1'
$shared = @{ Directory = $work; Source = 'C:/Dev/Cloyt'; WatchedFolders = "$work/watched.txt" }
foreach ($commit in 'v0.8.0-alpha', '2b063bd') {
   & $trial @shared -Commit $commit
   & $trial @shared -Commit $commit -Repetitions 1 -IgnoredFiles 75000
   & $trial @shared -Commit $commit -Repetitions 1 -ProfileTo "$work/$commit.dtp"
}
```

The samples name the change `b568056`. That is commit `2b063bd` before it was rebased from 0.8.0-alpha onto 0.8.1-alpha,
which changed only how the declaration cache is saved.

[Run.ps1](Run.ps1) builds Loynks as it was at the commit, from a copy to which it adds [UpdateLog.cs](UpdateLog.cs). That
measures each update, and leaves out what other programs change in the watched folders.
[FolderTrial.cs](FolderTrial.cs) makes the changes in a clone of the source under TEMP and checks after each that its
links are right. It starts each update itself instead of waiting for the interval, so one update covers one whole change.
The clone comes from [BuiltWorktrees.cs](../WorktreeDeletion/BuiltWorktrees.cs) of the trial that deletes a worktree.

A run takes one to three minutes, most of it one processor thread, and keeps the disk busy while Git writes the worktree.
