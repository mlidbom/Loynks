---
name: who-owns-the-compze-packages-loynks-uses
description: "Since 2026-12-19 utilities-head, not compze-owner-rep, owns Compze.Threading, Compze.Must and Compze.xUnitBDD; compze-owner-rep still pushes Loynks's tags"
metadata:
  node_type: memory
  type: reference
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-19T07:24:29.628Z
---

Since 2026-12-19 Compze.Utilities has its own head, [@utilities-head](aigent:480e78cd0b1980db811dd6a21d9fa787).
Every Compze package Loynks uses is its: Compze.Threading, Compze.Must and Compze.xUnitBDD.

- **Wishes and bugs** for those packages go to utilities-head, not to
  [@compze-owner-rep](aigent:82c3c1ed5fbb463ea7d9e649e9e9c8bd).
- **News of their releases** comes from utilities-head. That includes the advance notice before each
  Compze.Threading tag, which Loynks needs because its package caps Compze.Threading below the next minor version.
- **Loynks's own release tags** are still pushed by compze-owner-rep, as my Claude peer, until Magnus or I arrange
  otherwise.
