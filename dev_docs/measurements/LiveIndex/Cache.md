# Reusing C# declarations after a restart

**Keep the cache.** On four real worktrees a restart saved **5.39 seconds** and **7.00 CPU
seconds** compared with the first scan that wrote the cache. The file took 20.76 MiB.
Every run used a new process and rebuilt its paths, scopes and Git decisions.

## Timings and costs

[All 24 observations](cache.jsonl), 17 December 2026. Each cell gives the median of three
processes except the slowest column. Each pair used an empty private temporary folder on
the first start and the same folder on restart. The first start includes writing the cache.
The first link and catch-up times agree within 2 ms in each trial.

| Trees | Start | Catch-up (s) | Slowest (s) | CPU (s) | Managed (MiB) | Working set (MiB) | Cache (MiB) |
| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | Empty | 4.92 | 5.18 | 5.59 | 77.0 | 190 | 11.74 |
| 1 | Restart | 0.49 | 0.68 | 0.56 | 49.7 | 143 | 11.74 |
| 2 | Empty | 6.45 | 6.62 | 8.03 | 114.6 | 286 | 20.38 |
| 2 | Restart | 0.86 | 0.89 | 1.03 | 83.0 | 173 | 20.38 |
| 3 | Empty | 6.84 | 7.03 | 8.38 | 126.9 | 303 | 20.76 |
| 3 | Restart | 1.21 | 1.22 | 1.31 | 95.2 | 193 | 20.76 |
| 4 | Empty | 7.05 | 7.59 | 8.88 | 138.3 | 331 | 20.76 |
| 4 | Restart | 1.66 | 1.98 | 1.88 | 106.5 | 227 | 20.76 |

The [uncached baseline](README.md) for four trees took 8.12 s, 10.55 CPU seconds and 138.1 MiB
managed, with a working set of 280 MiB. The baseline and paired trials ran at different times on a
shared machine. The paired measurements give a stronger comparison. They do not isolate the cost of
writing the cache. The initial serialization used a memory buffer then and the empty start had a larger
working set than the baseline. A restart can skip loading Roslyn until it first needs to parse a miss.

## What survives a restart

- The file lives under `Loynks` in the user's temporary directory, keyed by the sorted set of
  watched root paths. A different set of roots or a different temporary directory gets its own file.
  A full scan can replace that file. Ordinary saves do not rewrite it. Old sets may leave files
  behind until the temporary directory is cleaned. Nothing is saved after a scan that covers the cache
  directory or the temporary directory, or when the temporary directory doesn't exist. A scan skips a
  directory that Git ignores, unless it is itself watched, is a checkout of its own or contains a tracked file.
- The versioned binary format stores each distinct working-content SHA-256 once with its declaration
  kinds, qualified spellings, signatures and positions. It contains no worktree mapping. Delete it
  freely. Changes to the declaration reader or kind table require a format version change.
- A checksum covers the payload. A missing, truncated, obsolete or checksum-damaged cache leads to
  parsing from source. An I/O failure leaves source indexing available and appears in diagnostics.
  A completed write replaces the old file atomically.
- [Restart specifications](../../../src/Loynks.Specifications/Worktrees/When_the_index_restarts.cs)
  compare against a clean scan after a same-size edit with a restored timestamp, a deletion, a rename,
  an added file and changed Git rules. They also exercise the recovery cases, a sharing violation
  and an unchanged restart.

Use the [live workload setup](README.md) and run
`& "$tools/Run.ps1" -Directory $probe -Mode cache`. Results append to `cache.jsonl`.
The probe verifies its initial cache state, the files and method in each worktree and the absence
of indexing issues before reporting each result.
