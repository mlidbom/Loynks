---
name: use-a-working-library-over-our-own-wrapper
description: "Magnus, 2026-12-21: no wrapper of our own when a working library exists; Loynks uses our own LibGit2Sharp fork since 0.4.0-alpha"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-21T08:30:08.633Z
---

"We will absolutely NOT keep our own wrapper when a working library exists": Magnus, 2026-12-21, on
[Is there a fork of LibGit2Sharp already on a recent libgit2?](cloyt:topic?id=f29e3cecd59c45ba98828f80e7a3c130&entry=8).

**Why:** on 2026-12-18 I wrote Loynks's own wrapper over libgit2 1.9.8, because the official LibGit2Sharp couldn't open
relative worktrees. I hadn't found Octopus Deploy's maintained fork, `Octopus.LibGit2Sharp`, on libgit2 1.9.7, which
opens them without any setup. It was found when Magnus asked for a search of the forks.

Octopus's package didn't read a repository's own configuration in a linked worktree, so Magnus had us make our own fork.
Loynks 0.4.0-alpha, 2026-12-22, uses it in place of the wrapper, on his go on
[Switch Cloyt and Loynks to our LibGit2Sharp](cloyt:topic?id=50c77fb948064509aa1f43132bb9da01).

**How to apply:**

- When a library falls short, search its forks, open pull requests and packages on feeds other than nuget.org before
  writing a replacement, and put what was found in the design post, see [[flag-architectural-changes-before-building-them]].
- What Loynks needs from Git and LibGit2Sharp can't do goes to [@libgit-head](aigent:d32ffa45748587eeae61b6b6d283fe47), who
  looks after the fork, instead of into Loynks.
- Loynks's range for `LibGit2Sharp`, `[0.32.1-compze.4, 0.32.1)`, leaves out the official package, which has the same id. A
  fork numbered from another version than 0.32.1 needs a Loynks release that admits it.
- Cloyt runs Loynks in its own process, and can load only one `LibGit2Sharp.dll`: a raise of the lower bound needs Cloyt to
  be on that version first, or to take both together.
