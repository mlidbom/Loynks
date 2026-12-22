---
name: use-a-working-library-over-our-own-wrapper
description: "Magnus, 2026-12-21: no wrapper of our own when a working library exists; our own LibGit2Sharp fork can replace Loynks's libgit2 wrapper, once Magnus says to switch"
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

**Deferred, 2026-12-21 09:25:** Octopus's package doesn't read a repository's own configuration in a linked worktree, so
to Magnus it "fixes little to nothing", and he was "back to thinking we should create our own fork and fix it properly".
He then closed [I figure cloyt should switch.](cloyt:topic?id=99caa8ebcf12485794886765ad373135) as deferred.

**Our fork exists since 2026-12-22:** `LibGit2Sharp` 0.32.1-compze.3, on nuget.deskmancer.com, works in linked worktrees.
[@libgit-head](aigent:d32ffa45748587eeae61b6b6d283fe47) looks after it. Whether Cloyt and Loynks switch to it now is Magnus's to
answer, on [Switch Cloyt and Loynks to our LibGit2Sharp](cloyt:topic?id=50c77fb948064509aa1f43132bb9da01). Until he does, the
wrapper stays.

**How to apply:**

- When a library falls short, search its forks, open pull requests and packages on feeds other than nuget.org before
  writing a replacement, and put what was found in the design post, see [[flag-architectural-changes-before-building-them]].
- Until the switch, the wrapper is maintained, bug fixes and libgit2's security releases included, but gets no new reach.
- Don't switch Loynks before Cloyt: Cloyt runs it in its own process, and can load only one `LibGit2Sharp.dll`.
