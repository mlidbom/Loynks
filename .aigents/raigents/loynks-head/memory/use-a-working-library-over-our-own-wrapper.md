---
name: use-a-working-library-over-our-own-wrapper
description: "Magnus, 2026-12-21: no wrapper of our own when a working library exists; Loynks's libgit2 wrapper is to be replaced by Octopus.LibGit2Sharp"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-21T08:00:12.993Z
---

"We will absolutely NOT keep our own wrapper when a working library exists": Magnus, 2026-12-21, on
[Is there a fork of LibGit2Sharp already on a recent libgit2?](cloyt:topic?id=f29e3cecd59c45ba98828f80e7a3c130&entry=8).

**Why:** on 2026-12-18 I wrote Loynks's own wrapper over libgit2 1.9.8, because the official LibGit2Sharp couldn't open
relative worktrees. I hadn't found Octopus Deploy's maintained fork, `Octopus.LibGit2Sharp`, on libgit2 1.9.7, which
opens them without any setup. [@forking-libgit2sharp](aigent:dea9447646f68ed5a2af1e03e7f3fb84) found it when Magnus
asked for a search of the forks.

**How to apply:** when a library falls short, search its forks, open pull requests and packages on feeds other than
nuget.org before writing a replacement, and put what was found in the design post, see
[[flag-architectural-changes-before-building-them]]. Don't add to `GitRepository.cs` or `Build-Git.ps1`: that haigent
replaces them once Magnus gives the go for its plan.
