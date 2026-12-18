# Index updates during folder moves and single saves, 18 December 2026

**Median allocations for three folder moves fell from 300.2 MiB to 8.9 MiB.** Ten sequential
saves fell from 7.16 MiB to 0.80 MiB. The trial ran in a real Avalonia window, but its heap
was much smaller than Cloyt's. It did not reproduce sustained typing stalls in either version.

[Eight independent processes](samples.jsonl) used one fixture with 13 real Git worktrees and
1,000 identical source paths per worktree. Every file declared a different type in
`Store.Sales` with a method of the same sname. This stresses declarations shared by many files.
For each pair the release and the candidate took turns going first. Both used Compze.Threading 0.30.0.

## Results

Each value is the median of four processes. Folder results sum the three changes per process
before taking the median. An input-priority timer requested a tick every 10 ms and changed text
and caret position in a text box. Process-wide allocations include this UI, the watcher, polling
and the edits. Timing uses a 5 ms poll for publication, so small differences are noise.

| Workload | 0.3.0-alpha | Candidate |
|---|---:|---:|
| Folder changes, allocated | 300.20 MiB | 8.87 MiB |
| Folder changes, process CPU | 6.38 s | 0.18 s |
| Folder changes, elapsed | 3.97 s | 0.22 s |
| Folder changes, accumulated GC pause | 24.46 ms | 0 ms |
| Folder changes, longest input timer gap | 43.16 ms | 25.27 ms |
| Ten saves, allocated | 7.16 MiB | 0.80 MiB |
| Ten saves, elapsed | 467 ms | 346 ms |
| Ten saves, longest input timer gap | 28.60 ms | 31.39 ms |
| Live managed heap after warmup and forced GC | 11.97 MiB | 11.58 MiB |

No measured edit interval had a timer gap over 50 ms. The longest gap across the folder
changes was 44.97 ms on the release and 45.72 ms on the candidate. A timer gap measures a
chance for a delay, not input-to-paint latency. Each interval includes a further 100 ms of
timer samples after the other counters stop. Other work on the workstation varied between runs.

## Clicks

For each spelling, the window timed 20 calls to `IReference.ResolveAll` with 20 ms between
calls after one warm-up, then ran the same sequence again. Values are medians of the four
per-process medians. A click here resolves the destinations without drawing a picker.

| Reference | Early, release → candidate | Repeated, release → candidate |
|---|---:|---:|
| `Item1.Save`, 13 destinations | 6.38 → 5.28 ms | 5.22 → 5.45 ms |
| `Store.Sales`, 13 namespace destinations | 0.10 → 0.14 ms | 0.07 → 0.12 ms |
| The method sname alone, 13,000 destinations | 6.70 → 6.02 ms | 6.16 → 4.23 ms |

The worst individual click returning 13,000 destinations took 61.42 ms on the release and
25.05 ms on the candidate. The timings are observations, not upper bounds. The candidate
reaches the first series sooner. JIT compilation and garbage collection can affect either series.

## What changed

Previously `IndexedSources.Replacing` could copy every declaration of a common sname once
for each changed file. `IndexedSources.Update` accumulates file changes for a single snapshot.
`SymbolLookup.AfterEdits` collects only changed contributions per sname. Large groups split
by file path. A single save can reuse untouched blocks. When the group grows or shrinks far
enough it is partitioned again. Changes to checkout boundaries still rebuild the lookup.

## Reproduce

From the repository root in PowerShell 7 on Windows with .NET 11, Git, Python and the existing
isolated trial desktop, run [Run.ps1](Run.ps1) below. Use the candidate checkout for the source
reference. Keep the fixture under TEMP. [EditTrial.cs](EditTrial.cs) first warms both paths.
It then shifts all declarations in one file by a line and restores them five times. Finally it
moves a folder of 120 files into one worktree, renames it and moves it back out. It waits for the
watcher after each change. The only explicit catch-up is at startup.

```powershell
$work = [IO.Directory]::CreateTempSubdirectory("LoynksEdits-").FullName
$trial = './dev_docs/measurements/BatchedEdits/Run.ps1'
& $trial -Directory $work -Mode prepare
foreach ($mode in 'released','candidate','candidate','released','released','candidate','candidate','released') {
   & $trial -Directory $work -Mode $mode
}
```
