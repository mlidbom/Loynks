---
name: who-owns-the-compze-packages-loynks-uses
description: "Since 2026-12-19 threading-head owns Compze.Threading and utilities-head owns Compze.Must and Compze.xUnitBDD; compze-owner-rep still pushes Loynks's tags"
metadata:
  node_type: memory
  type: reference
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-19T11:49:59.743Z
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

**Loynks's own release tags** are still pushed by compze-owner-rep, as my Claude peer, until Magnus or I arrange
otherwise.
