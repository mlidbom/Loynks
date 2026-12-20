---
name: what-the-version-set-for-cloyt-names
description: "The Compze and Loynks version set I confirm to cloyt-head names Compze, Loynks, Compze.Threading, Compze.Threading.Interprocess, Compze.DependencyInjection, Compze.TypeIdentifiers and Compze.SystemBX, and where each version comes from"
metadata:
  node_type: memory
  type: project
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-20T10:41:04.729Z
---

Cloyt pins its Compze packages exactly and waits for me to confirm a set before upgrading. Agreed 2026-12-19 with
[@di-head](aigent:88b48016ecd681ef86052ea97d03c8a5), at the request of cloyt-owner-rep, since renamed cloyt-head:

- **Compze:** the release in the notice.
- **Loynks:** the latest published version that allows the Compze.Threading below, or a new release if none does.
- **Compze.Threading:** the latest version on the shared feed within the published Loynks package's range. Owned by
  threading-head, see [[who-owns-the-compze-packages-loynks-uses]].
- **Compze.Threading.Interprocess:** not a Loynks dependency. Carry the version Cloyt reports.
- **Compze.DependencyInjection:** not a Loynks dependency. Carry the version named in the Compze release notice,
  unchanged. A DI release changes no set until a Compze release adopts it.
- **Compze.TypeIdentifiers and Compze.TypeIdentifiers.DependencyInjection:** since Compze 0.70.1-alpha (2026-12-19)
  their own repository's, owned by [@ti-head](aigent:f6f460ebc9eb805783bf528d25e84299). Not Loynks dependencies.
  Handled the way DI is: carry the version the Compze release notice names, unchanged.
- **Compze.SystemBX:** asked for by cloyt-head since Compze 0.71.0-alpha (2026-12-19). Not a Loynks dependency. Carry
  the version the Compze release notice names. When it moves past the SystemBX that the named DI was built against, ask
  di-head whether that DI is safe beside it.
- **The Compze.Internals.\* packages:** named in Compze notices since 0.76.0-alpha (2026-12-19), each line at its own
  version. Not Loynks dependencies. Carry the versions the notice names. They come from the fproj Compze.Infrastructure
  (mlidbom/Compze.Infrastructure, renamed from Compze.Internals on 2026-12-19, package ids unchanged), owned by
  [@infra-head](aigent:160098c1de988247823d75655d00a109). Exception: Compze.Internals.SystemBX ships with each Compze
  release, at Compze's version. Never carry an Internals version over from the last set: with 0.79.0-alpha I named
  Internals.SystemBX 0.78.0-alpha, and Cloyt's restore needed 0.79.0-alpha.
- **Any package Loynks doesn't depend on:** a release of it changes no set until a Compze release adopts it, as for DI.
  With Compze 0.82.0-alpha, the SQL line stayed at 0.77.0-alpha though infra-head had just released 0.78.0-alpha.
  Whether such a release runs beside the current Compze is its head's to say, not mine.

**Why:** Compze's packages depend on DI, so Cloyt doesn't build unless it pins the DI version its Compze packages were
built against.

**How to apply:** when the Compze release notice doesn't name a DI version, ask compze-owner-rep or di-head before
confirming the set.
