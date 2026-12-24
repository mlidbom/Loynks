# Notifications lost during bursts of deletions, 24 December 2026

**With a buffer of 256 KB instead of 64 KB, Loynks lost no notifications in 12 bursts of deletions.** With 64 KB it lost
some in 2 of the same 12. 1 MB was no better, and Loynks needs a buffer for each watched folder.

Loynks reads each watched folder's notifications into a buffer. Windows keeps another one of the same size for the folder
between two reads. When changes come faster than they are read, that one overflows, Windows discards its contents, and the
next update has to reread the whole folder. That took 5.7 s instead of about 1 s when
[a built worktree was deleted](../WorktreeDeletion/README.md).

## Bursts

Three indexes with different buffers watched the same folder, so each saw the same 12 bursts. A burst deletes 20,000 files
in 2,500 folders, with 1 or 8 threads. In half of the bursts, all 32 processor threads were also kept busy.
[All samples](samples.jsonl).

| Buffer | Bursts with lost notifications | Fullest read |
|---|---:|---:|
| 64 KB, as in 0.5.0-alpha | 2 of 12 | 53 KB |
| 256 KB | 0 of 12 | 110 KB |
| 1 MB | 0 of 12 | 127 KB |

- **A smaller buffer than the fullest read would have overflowed.** The fullest read of 64 KB leaves out the two that did.
- **The changes came at 1.5 to 10 MB a second.** At that rate, 64 KB lasts 6 to 40 ms, 256 KB 25 to 170 ms, and 1 MB 100
  to 670 ms. A garbage collection or a busy processor can keep the reader away for longer than the first.
- **These indexes held one file.** An index in a real application shares its process with a much larger heap.

## Deleting a built worktree of Cloyt

I repeated the [trial that deletes a built worktree](../WorktreeDeletion/README.md) twice. [Both runs](worktree-deletion.jsonl)
used 1 MB.

| Deletion | Processor time | The one update | Lost notifications | Fullest read |
|---:|---:|---:|---:|---:|
| 18.1 s | 1.7 s | 0.9 s | 0 | 32 KB |
| 21.9 s | 1.4 s | 0.7 s | 0 | 36 KB |

The fullest reads would have fit in 256 KB, and also in 64 KB. So these runs show that a larger buffer does no harm here,
not that it prevented a loss. Of the three runs with 64 KB, only the one while other builds ran lost notifications.

## A folder on a network

For these, Windows accepts at most 64 KB. It takes the call with a larger buffer, and then ends it with error 87,
`ERROR_INVALID_PARAMETER`. Loynks then opens the folder again with 64 KB.
`Worktrees.When_a_watched_folder_is_on_a_network` specifies it with `\\localhost\C$`.

## Reproduce

From the repository root in PowerShell 7 on Windows with .NET 11 and Git, run [Run.ps1](Run.ps1) as below. It takes about two
minutes, keeps the disk busy, and in half of the bursts every processor thread for a few seconds.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksLosses-").FullName
./dev_docs/measurements/LostNotifications/Run.ps1 -Directory $work
```

[Run.ps1](Run.ps1) builds Loynks at a commit once per size, from copies in which it sets the size and adds
[ReadLog.cs](ReadLog.cs), which records each read. [Watch.cs](Watch.cs) runs one index. [Bursts.cs](Bursts.cs) starts the
three, makes the bursts and collects what each read.
