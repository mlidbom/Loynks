# Index activity while a built worktree is deleted, 24 December 2026

**With one update a minute, deleting a built worktree of Cloyt costs the index 1.5 s of processor time instead of about
20 s.** In one of three runs Windows dropped notifications. The one update then reread the whole watched folder, and the
cost was 6.6 s.

## Results

[All five runs](samples.jsonl), in the order they ran. The change ran with its default interval of 60 seconds,
at commit `e391d2d`. A later commit starts the next wait only when an update has ended, so that updates longer than the
interval can't follow directly on each other either. That makes no difference to a single update like these.

| Loynks | Deletion | Processor time during the deletion | Processor time in all | Updates | Each update | Lost notifications |
|---|---:|---:|---:|---:|---|---:|
| 0.4.0-alpha | 20.3 s | 20.9 s | 20.9 s | 7 | 0.1, 2.6, 7.4, 7.5, 2.1, 0.4, 0.1 s | 3 |
| 0.4.0-alpha | 14.1 s | 14.3 s | 18.7 s | 5 | 0.1, 2.5, 6.2, 6.3, 3.2 s | 7 |
| The change | 23.6 s | 0.7 s | 1.4 s | 1 | 0.7 s | 0 |
| The change, while other builds ran | 26.2 s | 0.7 s | 6.6 s | 1 | 5.7 s | 1 |
| The change | 12.3 s | 0.3 s | 1.5 s | 1 | 1.0 s | 0 |

| | 0.4.0-alpha | The change |
|---|---:|---:|
| Allocated | 4.5 to 4.8 GiB | 0.3 GiB, or 0.7 GiB with the lost notifications |
| Highest managed heap, from 106 to 133 MiB before | 387 to 424 MiB | 220 to 248 MiB |
| `ILinkContext.Changed` | 5 to 7 times | once |
| The links into the deleted worktree are gone after | 2.8 s | 61 to 66 s |

## What the runs show

- **The load came from updates that followed directly on each other,** not from many small ones. Most took seconds, and
  what changed during one started the next. So the index used a whole processor for as long as the deletion lasted, or longer.
- **One update for everything costs less than any of the long ones,** unless notifications were lost.
- **Lost notifications are what remains expensive.** The index then rereads every C# file under that watched folder,
  here 7 checkouts. It does so at most once per interval. The release lost notifications in both runs, so rereading
  probably also explains its longest updates. That wasn't measured separately. A
  [larger buffer](../LostNotifications/README.md) makes losses rarer.
- **Looking up files by folder isn't needed.** It would only shorten the part of an update that is already below a second.
- **The paths that wait for the update use little memory.** The heap stayed smaller than before the change.

Processor time covers the whole process: reading notifications, the updates, garbage collection, and a check of one link
four times a second. The machine did other work too, so elapsed times vary more than processor times.

## Reproduce

From the repository root in PowerShell 7 on Windows with .NET 11 and Git, run [Run.ps1](Run.ps1) as below. `-Source` is any
local Git repository with `.csproj` files and ignored `bin` and `obj` folders. These runs used Cloyt at `41a255bc2e`.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksDeletion-").FullName
$trial = './dev_docs/measurements/WorktreeDeletion/Run.ps1'
foreach ($commit in 'v0.4.0-alpha', 'e391d2d') {
   foreach ($i in 1..2) { & $trial -Directory $work -Commit $commit -Source C:/Dev/Cloyt }
}
```

[Run.ps1](Run.ps1) builds Loynks as it was at the commit, from a copy to which it adds [UpdateLog.cs](UpdateLog.cs): a timer
around each update, and a record of each read of notifications.
[BuiltWorktrees.cs](BuiltWorktrees.cs) clones the source under TEMP with 7 linked worktrees, each with 8,766 indexed files,
7,274 of them C#. One of the 7 also gets 75,000 ignored files in 9,375 folders, as many as a built worktree of Cloyt had.
[DeletionTrial.cs](DeletionTrial.cs) indexes all 8 checkouts, deletes that worktree with `git worktree remove --force`,
and watches the index for 75 seconds, or 40 for the release, which was idle long before that.

The first run of a directory also clones and checks out. Every run takes a minute or two and keeps the disk busy.
