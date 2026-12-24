---
name: how-i-release-loynks
description: "The steps of a Loynks release that the repository doesn't record: what to build and check before the tag, what to verify after it, and the traps (BuildForPackage, NuGet's stale version lists)"
metadata:
  node_type: memory
  type: reference
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
  modified: 2026-12-24T00:29:02.190Z
---

The steps, as of 0.4.0-alpha (2026-12-22):

1. **Prepare on a branch** in a worktree of its own. Build and test `Loynks.slnx` in Release with `BuildForPackage=false`
   and `true`, side by side in two checkouts: they share `obj`.
2. **Pack** with `dotnet pack src/Loynks/Loynks.csproj -c Release --no-build -p:BuildForPackage=true --output packages`, and
   run `.github/scripts/Test-Package.ps1 -PackageDirectory packages`. Since e775793, anything built without
   `BuildForPackage=true` is version 1.0.0 and names no commit.
3. **Date the section in `CHANGELOG.md`:** `## [X.Y.Z-alpha] - YYYY-MM-DD`, ending with "Install `Loynks` from the
   [shared feed](https://nuget.compze.net/index.json)." Released sections keep the old address, which redirects.
4. **Fast-forward main and push.** CI takes 3–5 minutes.
5. **Tag:** a fresh lightweight `vX.Y.Z-alpha` on the commit CI passed, which must equal `origin/main`. Push it myself. Push
   nothing to main while the workflow "Publish Loynks" runs. Never move a tag.
6. **Verify:** the nuspec on the feed, and that the feed's package and the GitHub release's asset have the same SHA-256.
7. **Report** to cloyt-head, naming the versions to take together, and to Magnus on the release's topic.

**Traps:**

- NuGet's version lists are cached for 30 minutes. After a new version of a dependency, restore with `--no-http-cache`, and
  give `Test-Package.ps1` its own cache with `NUGET_HTTP_CACHE_PATH`. A failed restore followed by `--no-build` tests the old
  binaries, and passes.
- `Test-Package.ps1` maps the exact id `Loynks` to the source under test on purpose. It wins over the `*` in `NuGet.Config`.
- Trouble with the feed or its workflow goes to [@compze-head](aigent:82c3c1ed5fbb463ea7d9e649e9e9c8bd), who runs the feed.

See also [[who-owns-the-compze-packages-loynks-uses]] and [[how-i-check-a-version-set-for-cloyt]].
