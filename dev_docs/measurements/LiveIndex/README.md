# Live index measurements, 17 December 2026

Follow-ups cover [transcript scans and clicks](Transcript.md) and [the restart cache](Cache.md).
The following baseline predates both changes.

**Try a declaration cache first.** With four worktrees the first usable link took 8.12 seconds.
In a separate dotTrace thread-time sample of that startup, `CSharpDeclarationReader.Read`
accounted for 6.22 CPU seconds, including 4.38 in Roslyn's `ParseText`. Reading the working
bytes took 1.84 CPU seconds. Building `SymbolLookup` took 0.22. These inclusive times come from
one profiled run and overlap. The tables use unprofiled runs of the actual Release library.

## Startup

[All 12 samples](startup.jsonl). Each cell gives the median of three fresh processes.
The last column shows the slowest catch-up. All times start just before `WatchAsync`.

| Worktrees | Root check (ms) | First link (s) | Catch-up (s) | CPU (s) | Managed (MiB) | Working set (MiB) | Slowest (s) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 16.2 | 5.83 | 5.83 | 6.98 | 77.0 | 178 | 7.50 |
| 2 | 15.5 | 7.27 | 7.27 | 9.30 | 114.3 | 230 | 10.12 |
| 3 | 15.7 | 7.85 | 7.85 | 9.86 | 126.9 | 248 | 10.18 |
| 4 | 16.1 | 8.12 | 8.12 | 10.55 | 138.1 | 280 | 9.90 |

The index publishes a complete scan together. A client gets control quickly, then waits almost
the whole interval for the first answer even in the first worktree. The probe requested
`CatchUpAsync` immediately, polled `Sample.Order.Save` with a 1 ms requested delay and
checked the method, nested repository and unstaged content in every worktree. The numbers include
JIT and any overlapping scans. A different scheduling order may require a second walk.

Managed memory is the process heap after forced collection. Successive trees added 37.4, 12.6
and 11.2 MiB to the medians. These revisions share different amounts of content. The last tree
adds just one distinct C# content in the [earlier count](../2026-12-17-git-and-persistence.md).
Sharing more of the lookup might save memory on many nearly identical worktrees. I would keep
direct access to the destinations until we see a memory problem large enough to justify assembling
them on clicks.

## Watching files

[All 60 edit samples and three idle windows](edits.jsonl). One saved link, no explicit catch-up
between saves. Each replacement adds another blank line above the method in the first tree.
The link in tree two stayed on line 2 in every trial.

| Saves per trial | Median after last save | p95 | Slowest | Median including writes | Slowest including writes |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 21.3 ms | 26.4 ms | 102.7 ms | 29.3 ms | 237.0 ms |
| 20 | 17.4 ms | 20.8 ms | 20.8 ms | 55.1 ms | 309.7 ms |

Each row includes 30 trials. The first single save was the slowest. The first timer starts
after the last atomic replacement returns. Notifications can start earlier. The second includes
preparing and replacing all the files. Both end when a click sees the final position, including
the polling delay. Percentiles use nearest rank.

After restoring the file and catching up, three consecutive five-second intervals used 0, 46.875
and 0 ms of process CPU. Windows reported zero process read and write operations and bytes in all
three. Process counters include cached I/O and runtime work. They say nothing about physical disk
traffic from other processes or the cost of a build storm.

## Reproduction

Use a Windows PowerShell 7 prompt at the Loynks root, .NET SDK 11.0.101 and a local Cloyt
clone with the four commits in [Prepare.ps1](Prepare.ps1). The library baseline is the
indexing-recovery specifications commit `25536b1`. To repeat the uncached measurements,
use the first version of the probe and library together at `dda0fdf`. The scripts build the probe under TEMP.

```powershell
$probe = [IO.Directory]::CreateTempSubdirectory("LoynksLive-").FullName
$tools = "dev_docs/measurements/LiveIndex"
& "$tools/Prepare.ps1" -Source C:/Dev/Cloyt -Directory $probe
& "$tools/Run.ps1" -Directory $probe -Mode startup
& "$tools/Run.ps1" -Directory $probe -Mode edits
```

[Run.ps1](Run.ps1) runs one process at a time with four logical processors exposed to .NET.
Results append to JSON lines under `$probe`. Wall and CPU durations are in milliseconds unless
labelled otherwise. Sizes are bytes. The OS caches were warm and other work could overlap.
No profiler ran during the timed trials. The machine was a Windows 11 Ryzen 9 9950X3D.

[Measure.cs](Measure.cs) runs against an isolated copy with four detached worktrees.
The revisions, ignored files, dirty edits and nested repositories match the prototype workload.
The probe touches only its own files in that copy. The fresh-process results include the full
library's syntax handling, link types, Git inclusion and watcher setup.
