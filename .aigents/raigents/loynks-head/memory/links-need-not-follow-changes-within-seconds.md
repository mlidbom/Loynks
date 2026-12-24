---
name: links-need-not-follow-changes-within-seconds
description: Magnus doesn't need Loynks to show a change within seconds; prefer low load and simple code over speed of updating
metadata:
  type: feedback
---

Loynks doesn't have to show a changed file within seconds. "10 seconds is nothing. Like I've said several times we do NOT
need to chase updating within seconds" (Magnus, 2026-12-24, on
[Deleting worktrees keeps Loynks busy on a whole processor](cloyt:topic?id=c37c7ff40bec4717abf4270c882a42bf)).
Minutes later, when I suggested an update every 10 seconds: "I would suggest never scanning more than once a minute ever".

**Why:** I had offered a delay of up to 10 seconds as a price, and added a flood detection per worktree only to spare
ordinary changes that delay. He had already said that such speed isn't needed. What he asked for from the start
(2026-12-12) is an index that stays up to date "with absolutely minimal system load".

**How to apply:** when speed of updating competes with load or simplicity, choose low load and the simpler code. Don't
present seconds of delay as a cost, and don't build or measure for milliseconds between a save and its link. How fast a
click or a lookup answers is another matter, which he didn't speak of here.
