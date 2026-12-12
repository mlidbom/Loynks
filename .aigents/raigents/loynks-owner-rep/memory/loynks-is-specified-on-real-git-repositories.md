---
name: loynks-is-specified-on-real-git-repositories
description: "Magnus's decisions of 2026-12-12 on Loynks's csprojs and specifications - real git repositories, no in-memory git double, Loynks.Git as the sname, no command-line csproj"
metadata:
  node_type: memory
  type: project
  originSessionId: 19b6a8ef-8999-44fa-ae23-b5c213c710ab
  modified: 2026-12-12T11:53:30.793Z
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

**How to apply:** the csprojs this raigent then proposed are `Loynks`, `Loynks.Specifications`, `Loynks.Git` and
`Loynks.Git.Specifications`. Whether he accepted those four is on the topic. See [[what-loynks-is]].
