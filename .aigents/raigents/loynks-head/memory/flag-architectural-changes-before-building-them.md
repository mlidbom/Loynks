---
name: flag-architectural-changes-before-building-them
description: "An approved fix that turns into a significant architectural change goes to Magnus on its topic before it is built, even when the release itself needs no separate go"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-21T08:00:14.667Z
---

When an agreed fix grows into a change of a different size, such as replacing a dependency, say so on the topic
before building it: what would be replaced, why, and what Loynks takes on to maintain.

**Why:** for relative worktrees (0.3.3-alpha, 2026-12-18), Magnus approved "Loynks must work standalone". I replaced
LibGit2Sharp with Loynks's own wrapper over a private build of libgit2 1.9.8 and shipped it, and he first learned of
it from the release post: "I just would have liked to be told in advance, when you change something like that". He let
the wrapper stand then ("We do only use a tiny section of git"), and decided on 2026-12-21 that it goes, see
[[use-a-working-library-over-our-own-wrapper]].

**How to apply:** the standing release approval in `role.md` still covers publishing agreed work. It does not cover
choosing an architecture Magnus hasn't seen. Post the design, then keep working on what doesn't depend on it.
