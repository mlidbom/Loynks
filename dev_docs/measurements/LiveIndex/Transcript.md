# Transcript scans and clicks, 17 December 2026

**Passing the whole transcript to Loynks took a median 2.9 µs on the calling thread.**
The work proportional to the text ran in the background. Nothing in this probe draws a UI.

## Scans

| Input | Caller median / max | Elapsed median / max | Median allocated | Links |
| --- | ---: | ---: | ---: | ---: |
| Message, 211 characters | 5.2 / 20.0 µs | 0.128 / 0.612 ms | 16.4 KiB | 8 |
| Transcript, 5,220,890 characters | 2.9 / 3.5 µs | 155 / 320 ms | 39.0 MiB | 192,000 |
| Same transcript before reuse | 1.9 / 6.5 µs | 913 / 1,463 ms | 388.9 MiB | 192,000 |

The probe starts its timer before `FindLinksAsync`, takes the caller time on return of the
`ValueTask`, then awaits the result. It counts process-wide managed allocations between those
points, including runtime work. The ten initial message scans warm the code. Each of five rounds
then measures five message scans and one transcript scan. The slowest transcript was the first.
Cancelling after a requested 10 ms delay took a median 0.078 ms from `Cancel` until the caller
observed cancellation, at most 1.49 ms over ten trials.

The text repeats one numbered message 24,000 times. Its ordinary words, qualified method,
positioned path, path with spaces and ambiguous reference repeat exactly. On a scan over
4,096 characters, Loynks remembers up to 4,096 distinct spellings and their matches or misses
for that scan. Each hit still gets its own span. An existing link still resolves from the latest
index on click. The reuse figures are favorable to repetition. A transcript with mostly unique
words will benefit less. The allocations are cumulative, not the size of the retained heap.

## Resolving saved links during edits

Each of ten bursts makes 20 atomic saves in the first worktree. While the writer runs and until
the final position is visible, the caller alternates ten pairs of clicks with a requested 1 ms
delay. The time includes obtaining the complete destination list. Each link was clicked 3,970 times.

| Saved link | Destinations | Median | p95 | Slowest |
| --- | ---: | ---: | ---: | ---: |
| `Sample.Order.Save` | 1 | 0.7 µs | 1.8 µs | 21.8 µs |
| `Dispose` | 251 | 19.4 µs | 48.7 µs | 28.82 ms |

One ambiguous click exceeded 1 ms. That 28.82 ms observation could miss a frame. A second process,
with a GC pause counter around the timer, saw no click over 1 ms in 2,680 pairs and a maximum of
144 µs for the ambiguous link. The original observation has no pause counter, so its cause is unknown.
The timings support keeping clicks synchronous. They provide no worst-case guarantee.

## Reproduction

Use the [live workload setup](README.md) with four trees, then run
`& "$tools/Run.ps1" -Directory $probe -Mode transcript`. [Transcript.cs](Transcript.cs) generates
all inputs. The raw samples are [before reuse](before.jsonl), [with reuse](transcript.jsonl)
and [with the extra pause counter](repeat.jsonl). To reproduce the first run, use this probe
with the library from the live baseline commit `dda0fdf`. Durations in `elapsed` for scans and
cancellation are milliseconds. Click arrays and `callerUs` are microseconds. The extra counter
logs only clicks of at least 1 ms, with elapsed and pause times both in microseconds.
