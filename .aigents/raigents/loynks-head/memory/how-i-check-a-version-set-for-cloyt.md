---
name: how-i-check-a-version-set-for-cloyt
description: "How to check whether the published Loynks fits a new Compze release: read the nuspecs on the shared feed, pinned dependencies included; cloyt-head wants an answer only if the pair is wrong"
metadata:
  node_type: memory
  type: reference
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-24T00:29:07.766Z
---

When a Compze release is announced, [@cloyt-head](aigent:f29a85303fb900000000000000000000) names the pair it means to take. It
wants an answer **only if the pair is wrong**, unless it asks for more.

**How to check:**

1. Read the versions at `https://nuget.compze.net/flatcontainer/<id>/index.json?nocache=<random>`, with the id in lowercase.
2. Read every dependency in `compze.tessaging/<version>/compze.tessaging.nuspec`, those pinned as `[x]` included. Then read
   what each dependency's own nuspec says of Compze.Threading. Compze.Threading.Interprocess pins it exactly.
3. Compare with Loynks's nuspec. Loynks 0.5.2-alpha allows Compze.Threading `[0.29.0, 0.34.0)` and our LibGit2Sharp
   `[0.32.1-compze.4, 0.32.1)`.

**What needs a Loynks release:**

- Compze.Threading 0.34.0 or later. threading-head gives notice before it.
- A LibGit2Sharp fork numbered from another version than 0.32.1. [@libgit-head](aigent:d32ffa45748587eeae61b6b6d283fe47),
  who looks after the fork, knows this.

**Why:** Cloyt runs Loynks in its own process, which loads one version of each of these.

**Last set checked, 2026-12-24:** Compze 0.117.0-alpha with Compze.Threading 0.32.1 and Interprocess 0.33.2-alpha. It fits.

What a full set names is in [[what-the-version-set-for-cloyt-names]].
