---
name: loynks-is-specified-on-real-git-repositories
description: "Magnus's decisions of 2026-12-12 on Loynks's csprojs and specifications - real git repositories, no in-memory git double, Loynks.Git as the sname, no command-line csproj"
metadata:
  node_type: memory
  type: project
  originSessionId: 19b6a8ef-8999-44fa-ae23-b5c213c710ab
  modified: 2026-12-21T07:39:53.647Z
---

Magnus settled these on 2026-12-12, on his topic c2b950ebbba74b48adf753281988d731, "Time to create a solution", in answer
to this raigent's proposal of six csprojs:

- **Specifications run on real git repositories.** "For loynks real git repositories is what we need to test. Unlike in
  Cloyt where the domain is NOT git. There the tests should not be bogged down by running real git. But here... It is
  our domain, not a dependency we should not be testing...."
- **No in-memory git double.** "We are building in-memory git doubles? Do we need that?" If one is ever needed, its
  csproj is `Loynks.Git.TestDoubles`: "AsTold is anything but intutive to me."
- **The csproj that reads git is `Loynks.Git`,** not `Loynks.Checkouts`: "If this is about git it should be Loynks.Git,
  not Checkouts IMO. Checkouts, what checkouts?"
- **No command-line csproj:** of `Loynks.CommandLine`, "I really don't see the point.."

**Why:** git is Loynks's own domain, so reading real repositories right is what its specifications must show.

- **Git decides what is left out, not what exists.** He found it "suspect" that a folder outside every repository would
  have no files or symbols to link, and asked "Is removing that restriction hard?". So a folder that is no repository
  is walked like any other, and files git doesn't track link unless git ignores them.
- **He accepted four csprojs:** "OK. Create the solution according to this sketch. Just the skeleton". They are
  `Loynks`, `Loynks.Specifications`, `Loynks.Git` and `Loynks.Git.Specifications`. `Loynks` walks and watches the
  folders; `Loynks.Git` holds only what git says about a folder.
- **`Loynks.Git.Specifications` is deleted since 2026-12-21.** It never held a specification. Magnus said "delete it" on
  [Loynks.Git.Specifications has never held a specification](cloyt:topic?id=58cb9f592f4b41a2850c9d81f5f36986).
  `Loynks.Specifications` checks git through Loynks's public API, on real repositories.

**How to apply:** the skeleton is commit 56e38c6 on main. The public API is sketched on topic
1bcb5822048e44c2bc73d5200f8f2f08, "Loynks: sketching the public API". See [[what-loynks-is]].
