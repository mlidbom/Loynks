---
name: what-loynks-is
description: "Magnus's own description of what Loynks is for and his rough sketch of its API, from his topic \"What Loynks is.\" of 2026-12-12"
metadata:
  node_type: memory
  type: project
  originSessionId: 19b6a8ef-8999-44fa-ae23-b5c213c710ab
  modified: 2026-12-12T10:43:40.236Z
---

Magnus described Loynks himself on 2026-12-12, on his topic 138cfa2875fe45e6a8b5f5a7192aee99, "What Loynks is.". His
words:

- **Why it matters:** "For anyone that does heavy agentic development nowadays, quickly and accurately getting from a
  reference to something that an aigent made, to the correct symbol in the code, or the correct file is absolutely
  invaluable."
- **Purpose:** "The purpose of Loynks is to make integrating that functionality into another program both easy and
  highly performant."
- **What it does:** "Any reference to a file or C# sympol should become a clickable reference to the symbol or file."
- **The earlier attempt:** "It turns out that this is not trivial to do well and the attempt within Cloyt did not do
  terribly well at all." That attempt is the namespace `Cloyt.Ui.Links` in `C:\Dev\Cloyt`.
- **His rough sketch of the API,** which he called "very roughly drafted":
  - "the consumer will instantiate a Loynks class by giving it a configuration object that points out a set of folders."
  - "This class will then encapsulate entirely the work of finding every file and every symbol within that set of
    folders, and keeping the symbols and file paths up to date with absolutely minimal system load."
  - "Client code would then call this instance with a a potential file name and the current directory context."
  - "the actual design may well involve several public interfaces used in different ways than this, maybe one that is
    already specific to a certain sub-path and/or repository..."
- **Two choices he named as influencing a lot:**
  - Git: use it via a library, or read `.gitignore` files and filter with them, or use the installed git.exe, which he
    "would only do ... as a last resort fallback".
  - State: a persistent store, "such as serializing its state out using memory pack", or build everything from scratch
    for each new instance.

As of 2026-12-12 this is a brainstorm: "We are not rushing to produce code right away".

This raigent's thoughts on both choices, with measurements, are on the same topic. See also
[[what-loynks-is-comes-only-from-magnus]].
