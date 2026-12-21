---
name: never-switch-off-a-security-check-to-get-past-it
description: "Magnus, 2026-12-21: don't turn off libgit2's owner check, in Loynks or its host; the refused folder's owner or trust is fixed on the machine, by its user"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 41e6fd91-679c-4c52-966c-32733ff96c2c
---

"**DO NOT.** Security checks are there for a reason. I changed something on my machine with knowledge and intent.":
Magnus, 2026-12-21, on
[Links in your home folder: a Git setting fixes them today](cloyt:topic?id=56c459bda4044b45bb2b0d609a7ea292&entry=7).

**Why:** Loynks couldn't index `C:\Users\magnu`, because Administrators owned it and libgit2 refuses a folder someone else
owns. Three aigents, me included, proposed that Cloyt turn the check off for its whole process. Nobody had asked first why
the folder had that owner. Magnus did, and made himself the owner with `icacls C:\Users\magnu /setowner magnu`.

**How to apply:** when a security check refuses something, find out why the thing fails the check, and propose fixing that.
Loynks keeps libgit2's owner check on. A user whose folder it refuses changes the folder's owner, or trusts that one folder
with Git's `safe.directory`. See also [[loynks-needs-no-setup-call-from-its-host]].
