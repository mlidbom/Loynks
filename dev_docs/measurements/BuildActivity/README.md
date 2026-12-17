# Index activity during builds, 17 December 2026

**Batching Windows notifications reduced median index CPU from 9.11 s to 0.59 s in an
80,000-write replay.** During that replay the slowest observed edit went from 340 ms to 38 ms.
The smaller real builds varied substantially on this shared machine.

[All 18 runs](samples.jsonl). Each row gives the median of three fresh processes.
Edit times pool the individual saves in those three runs. The last column is the worst observation.

| Workload | Library | Active (s) | Index CPU (s) | Reads | Edit median (ms) | Edit p95 (ms) | Max (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| One build | 0.1.0-alpha | 2.48 | 0.95 | 34 | 24.8 | 34.3 | 37.3 |
| One build | Candidate | 2.10 | 0.44 | 32 | 24.8 | 32.2 | 36.6 |
| Two concurrent builds | 0.1.0-alpha | 2.10 | 1.08 | 52 | 24.5 | 31.2 | 42.6 |
| Two concurrent builds | Candidate | 3.96 | 0.88 | 62 | 25.1 | 38.0 | 70.5 |
| Write replay | 0.1.0-alpha | 10.60 | 9.11 | 4,108 | 24.8 | 82.4 | 340.0 |
| Write replay | Candidate | 5.71 | 0.59 | 47 | 25.1 | 29.7 | 38.4 |

One concurrent candidate trial took 13.51 s and saw 56 edits, more than all three comparable
released runs combined. The release and candidate saw different system load and editor traffic.
The small build timings do not establish an improvement in build time or worst-case edit latency.

## Why batch

A separate dotTrace thread-time sample on the released replay attributed 5.67 CPU seconds to
`LowLevelLifoSemaphore.Block`, 1.16 to `IOCompletionPoller.Poll`, and 0.61 to
`FolderScan.Read`, including startup and explicit catch-up. Waiting for notifications was costly
even in a run without a large number of reads. The replay timings above exclude the profiler.

The Windows reader uses one sleeping thread and a 64 KiB buffer per configured root. It lets
changes accumulate between reads on the same handle. It can discard irrelevant content edits
before constructing a full path. The collector combines lost notifications into a repair of
the affected root after a quiet second or ten seconds of repeated overflows. Ordinary saves
continue meanwhile. Explicit catch-up always requests a fresh scan immediately.

The Windows contracts are documented in [ReadDirectoryChangesW](https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-readdirectorychangesw)
and [CancelIoEx](https://learn.microsoft.com/windows/win32/api/ioapiset/nf-ioapiset-cancelioex).
The reader waits for completion before releasing the buffer, including on cancellation.

## Reproduction

From the repository root in PowerShell 7 with Git and .NET 11 on Windows, run the following
once per trial. [Run.ps1](Run.ps1) appends one JSON line per process in the temporary directory.
To alternate order, reverse the two library values on the next pass.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksBuild-").FullName
foreach ($mode in 'single','overlap','replay') {
   foreach ($library in 'released','candidate') {
      ./dev_docs/measurements/BuildActivity/Run.ps1 -Directory $work -Library $library -Mode $mode
   }
}
```

[Probe.cs](Probe.cs) generates two independent Git repositories under TEMP with 1,000 source
files each. Builds compile a real csproj and copy 1,000 assets per build. The replay instead
runs two child processes, each setting a file timestamp 5,000 times in each of eight waves under
ignored output. Every 150 ms after the previous observation the probe replaces one source file
and measures when the same link sees the new line, polling with a 5 ms delay. It checks the other
checkout, ignore rules and diagnostics, then explicitly catches up. No trial requested a redraw.

`activeMs` runs from launching the children until their completion and the final observed edit.
`cpuMs`, `reads` and `bytes` include another five seconds for delayed work. They cover the parent
process, including the editor loop and runtime, excluding the build and replay children.
Windows process reads can hit the OS cache. `latencies` and `catchUpMs` are milliseconds.
This is a controlled comparison with generated repositories. A large Cloyt build is a separate workload.
