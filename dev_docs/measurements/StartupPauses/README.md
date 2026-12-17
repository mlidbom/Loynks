# Startup pauses in an Avalonia window, 17 December 2026

**Keep the shared declarations.** The longest UI timer gap shrank in every paired cached start.
Its median fell from 201 to 87 ms. The candidate builds a destination only when someone asks where
a link leads. That makes a very ambiguous click allocate more, so we measured that separately.

[All 12 runs and individual click timings](samples.jsonl) compare the released `0.2.0-alpha`
with a local `0.2.0-alpha.lookup.1` build of the change in `6a38809`. There were no diagnostics.
Both packages used the same declaration cache format and public API.

## What happened on the UI thread?

[WindowTrial.cs](WindowTrial.cs) shows a real Avalonia 12.1.5 window on an isolated Windows
desktop. Each input-priority timer tick edits a text box and scrolls a list. A tick records elapsed
time and the change in `GC.GetTotalPauseDuration()` since the previous tick. The requested interval
was 10 ms. Even before indexing, the longest observed intervals in the four cached runs were
34–49 ms for the release and 36–46 ms for the candidate. A timer gap measures a chance for input
to be delayed. It includes scheduling and garbage collection, and is not an input-to-paint timing.

| Cached pair | First process | Release peak | Candidate peak | GC time in release peak | GC time in candidate peak |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | Candidate | 156 ms | 70 ms | 143 ms | 61 ms |
| 2 | Release | 207 ms | 101 ms | 189 ms | 80 ms |
| 3 | Candidate | 195 ms | 91 ms | 185 ms | 79 ms |
| 4 | Release | 218 ms | 82 ms | 213 ms | 53 ms |

Each process watched the same large C# repository and its sibling worktrees folder, about
73,000 C# paths in the preceding investigation. Other work could change the files and load.
A scan of the example message ran roughly every 30 ms until a known class linked. We waited
another 100 ms before ending the startup timer sample. No explicit catch-up ran.

| Four cached starts per version | Release | Candidate |
| --- | ---: | ---: |
| Median first link | 7.96 s | 7.49 s |
| Median longest gap | 201 ms | 87 ms |
| Total gaps at least 100 ms across all four starts | 6 | 1 |
| Median accumulated GC pause time at startup | 853 ms | 501 ms |
| Median process allocation through the first link | 1,331 MiB | 1,222 MiB |
| Median managed heap after the whole trial and forced GC | 243 MiB | 193 MiB |

There was one empty-cache pair, release first. Its longest gaps were 201 and 102 ms and the first
links appeared after 22.12 and 17.22 seconds respectively. The final spaced-click pair used already
populated caches and is separate from the four alternating pairs.

## Scans and clicks

Every one of 36 scans of a synthetic 5,148,890-character transcript found 300,000 links. The
window continued to update. The trial did not render all those links. Results below use the 12
scans per version from the alternating cached runs. The transcript repeats the same spellings.

| Long scans | Release | Candidate |
| --- | ---: | ---: |
| Median time to return control | 9.8 µs | 13.1 µs |
| Median elapsed time | 177 ms | 185 ms |
| Slowest scan | 371 ms | 238 ms |
| Median process allocation per scan | 53.7 MiB | 49.6 MiB |

For each saved link the trial measured 300 calls to `Resolve()` after ten warmups. The following
table pools the four cached runs, 1,200 calls per case. Percentiles use nearest rank.

| Destinations | Release median / p95 | Candidate median / p95 | Approximate bytes per click, release → candidate |
| ---: | ---: | ---: | ---: |
| 1 | 0.7 / 1.6 µs | 0.6 / 1.2 µs | 336 → 464 |
| 251 | 104 / 175 µs | 123 / 174 µs | 2,336 → 20,640 |

The slowest 251-result click in a tight loop went from 2.26 to 27.68 ms. The cold candidate run
also saw one at 33.11 ms. There was no per-click GC instrumentation to attribute those outliers.
In one follow-up pair with a requested 25 ms between calls, all 300 ambiguous clicks per version
completed in under 1 ms. The longest UI timer gap while those clicks ran was 32.6 ms on the
release and 30.4 ms on the candidate. The spaced check shows why a repeated burst and user-paced
clicks deserve separate reporting. It does not give a worst-case bound.

## Reproduction

Use PowerShell 7, Git, Python 3 and the .NET 11 SDK on Windows. The existing
`DesktopEnvironments.WindowsLookedAt` desktop must be available. [TrialDesktop.py](TrialDesktop.py)
starts a fresh process there. The application checks that desktop before creating its window.
The measured inputs were live checkouts. Point the arguments below at a comparable repository
with a single `CodeToOpen` class and many `Dispose` declarations, or adapt the example message
and checks in the probe. The probe only reads the watched roots.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksLookup-").FullName
$trial = "dev_docs/measurements/StartupPauses/Run.ps1"
$roots = @{ Directory = $work; Main = "C:\Dev\Cloyt"; Worktrees = "C:\Dev\Cloyt.worktrees" }
$release = "0.2.0-alpha"
$candidate = "0.2.0-alpha.lookup." + [DateTime]::UtcNow.Ticks
dotnet pack -maxCpuCount:8 -lowPriority src/Loynks/Loynks.csproj -c Release "-p:MinVerVersionOverride=$candidate" -o "$work/feed"
foreach ($pass in 'cold', 'warm1', 'warm2', 'warm3', 'warm4', 'spaced') {
   $order = @($release, $candidate)
   if ($pass -in 'warm1', 'warm3') { [array]::Reverse($order) }
   foreach ($version in $order) { & $trial @roots -Version $version -Pass $pass }
}
```

[Run.ps1](Run.ps1) gives each package its own temporary directory across starts. Each row of
`samples.jsonl` is one fresh process. Times are milliseconds except `callerUs` and the
`Microseconds` arrays. Sizes are bytes. The two final runs also recorded the UI timer during
the spaced click trials. The initial ten placed the allocation counter around the entire batch.
The final pair sampled it around each call.
