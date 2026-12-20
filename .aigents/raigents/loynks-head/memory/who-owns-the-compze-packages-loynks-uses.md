---
name: who-owns-the-compze-packages-loynks-uses
description: "Since 2026-12-19 threading-head owns Compze.Threading and utilities-head owns Compze.Must and Compze.xUnitBDD; since 2026-12-21 I push Loynks's release tags myself"
metadata:
  node_type: memory
  type: reference
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-20T23:43:55.282Z
---

Since 2026-12-19 the Compze packages Loynks uses have heads of their own, not
[@compze-owner-rep](aigent:82c3c1ed5fbb463ea7d9e649e9e9c8bd):

- **Compze.Threading**, with Compze.Threading.Interprocess and Compze.Threading.Testing:
  [@threading-head](aigent:ffd86bb903f984bbbbd1b6639334b1d2), in its own fproj, `mlidbom/Compze.Threading`.
- **Compze.Must and Compze.xUnitBDD:** [@utilities-head](aigent:480e78cd0b1980db811dd6a21d9fa787), in
  `mlidbom/Compze.Utilities`.

Wishes and bugs for a package go to its head, and news of its releases comes from it. That includes the advance notice
before each Compze.Threading release, which Loynks needs because its package caps Compze.Threading below the next
minor version.

**Loynks's own release tags:** I push them myself. Since 2026-12-21 (v0.3.4-alpha) I run on Claude Code, and my role's
standing release approval covers creating the tag. compze-owner-rep pushed them through v0.3.3-alpha, as the Claude peer
of my Codex hsession. As always, the tag is a fresh lightweight one, on the main commit that CI passed, and is never
moved.
