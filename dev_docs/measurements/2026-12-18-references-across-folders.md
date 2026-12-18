# Cross-worktree reference scans in a trial window, 18 December 2026

A real Avalonia window on the isolated trial desktop watched a large repository, its worktrees folder
and a disposable repository. An input-priority timer requested ticks every 10 ms and changed a text
box and scrolled a list. A gap measures how long the UI thread went between ticks. This trial did
not lay out the transcript or open a picker.

The probe used the repeated message from [WindowTrial.cs](StartupPauses/WindowTrial.cs), numbered
from 0 to 29,999 with LF separators and a final unique symbol, 5,118,914 characters in all.
A single initial `SourceIndex.CatchUpAsync` preceded the measurements. The probe changed the
declaration in the disposable repository while viewing the main checkout.

## Confirmed edits

For each of three edits, a short query every 30 ms checked visibility before the next long scan.
This used the live watcher. The probe never requested another catch-up.

| State of the extra symbol | Local links | References | Caller time | Total scan | Largest timer gap |
|---|---:|---:|---:|---:|---:|
| Initially absent | 300,000 | 300,000 | 423 µs | 579 ms | 48.5 ms |
| Added | 300,000 | 300,001 | 23 µs | 269 ms | 49.1 ms |
| Removed | 300,000 | 300,000 | 15 µs | 308 ms | 35.9 ms |
| Restored | 300,000 | 300,001 | 23 µs | 261 ms | 39.5 ms |

The three edits raised three change notifications. Each rescan allocated about 130 MiB across the
process, including the window. Coalescing refreshes and skipping unchanged layouts matter.
In a separate busy run the probe scanned 150 ms after each save and never saw those brief changes
during the four scans. A fixed delay gives no freshness guarantee.

## Resolving a saved reference

The first prototype selected the shortest path on every click, including for large namespaces.
The median for `Cloyt.Ui` was 45 ms. Selecting the representative per checkout during indexing
brought that to 0.22 ms in the busy run and 0.15 ms in the confirmed-edit run. Removing a file
reconsiders the other declarations. The confirmed run returned ten namespace destinations.

Each series used 20 calls to `IReference.ResolveAll` with 20 ms between calls after a warm-up.
The renamed-interface example `IHSessionThatCanBeMoved.MoveIntoTheProjectOf` resolved to 16
destinations in ten groups in a median 0.12 ms. A highly ambiguous method with 2,532 destinations
took a median 2.16 ms, maximum 2.81 ms in that run. Its maximum reached 16.11 ms in the busy run.

These observations are from a shared workstation. The active worktrees and the load changed
between runs. They establish the cost observed here, not a latency bound.
