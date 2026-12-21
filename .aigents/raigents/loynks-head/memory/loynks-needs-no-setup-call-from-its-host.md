---
name: loynks-needs-no-setup-call-from-its-host
description: "Magnus, 2026-12-18: Loynks must not break because the application hasn't configured a library Loynks uses internally; never propose a host call as the fix"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-21T08:07:57.418Z
---

Loynks must work on its first call in a fresh process that references only Loynks. A fix that has the application call
LibGit2Sharp's `GlobalSettings` first is not a fix.

**Why:** Magnus rejected it for relative worktrees, on
[Loynks cannot index Deskmancer with Git’s relative worktrees enabled](cloyt:topic?id=c639b68e9bc042dab4ab776f8287542d&entry=12):
"Loynks breaking of some other app has not made a call to some magical config change in a library that loynks uses
internally... That is about is magical fragile and ugly an implicit dependency as you can have." I proposed the same
again on 2026-12-21 for libgit2's owner check, and the aigent replacing the wrapper caught it.

**How to apply:**

- Loynks doesn't change the process-wide settings of a shared LibGit2Sharp either: they are the application's. The
  package's consumer test checks that.
- What is left is what Git itself offers, such as `safe.directory` for a folder someone else owns, or a change in Loynks.
- Before proposing how to handle a limit of libgit2, read how the last one was settled. See also
  [[use-a-working-library-over-our-own-wrapper]].
