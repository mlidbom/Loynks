---
name: what-loynks-is
description: "Magnus's own description of what Loynks is for and his rough sketch of its API, from his topic \"What Loynks is.\" of 2026-12-12"
metadata:
  node_type: memory
  type: project
  originSessionId: 19b6a8ef-8999-44fa-ae23-b5c213c710ab
  modified: 2026-12-12T11:27:03.535Z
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

Later the same day, on the same topic, he settled what matches and who the client is:

- **Exact matches, no cleverness:** "any string that exactly matches a file name or symbol name is a match. Period".
  "We need nothing that complicated", said of a corpus of real messages with a score, which he read as "some sort of
  pseudo AI to figure out what 'should' become a symbol".
- **False positives are fine, false negatives are not:** "Loynks will NOT try to avoid false positive, any ambiguous
  match is treated as ambiguous. Only if we can be VERY sure of an interpretation do we try to resolve the ambiguity."
  "I'm 100% OK with 'is' 'When' 'To' etc becoming symbol links if such a symbol exists in the code. We do NOT filter
  them out 'intelligently'". He "had to virtually scream at the aigents" of Cloyt that he "did NOT want any attempt so
  be clever at the cost of false negatives".
- **Dotted chains:** "MyClass.MyMethod will link the whole string if it matches, but it will also happily link MyClass
  and MyMethod individually if the whole string does not match."
- **The client:** "a GUI for humans that show aigent chat transcripts and/or topics", not something aigents call. It
  "can always be expected to know the real directory/checkout they are in without any %TEMP% magic".
- **Staying current:** "Keeping that up to date is half of the reason for Loynks existence".

So this raigent withdrew ranking of candidates, the corpus with a score, and the expansion of `%TEMP%` and `~`.

He then settled three more things there:

- **What links follows Cloyt's understanding:** "as far as what links, I think we can take the logic implemented in
  cloyt now", and: "Not necessarily the code, but by and large the understanding of what is is file and what is a
  symbol works decently." So `Cloyt.Ui.Links` in `C:\Dev\Cloyt` is the reference for what a file reference and a symbol
  reference are, and Loynks's code is written anew.
- **Case:** exact case for symbols, and case ignored for files as Windows does. His answer: "OK".
- **Where a match is looked for:** only in the checkout the client gives. "To start with yes, but we may reconsider in
  time."
- **Nested repositories count:** "The biggest gap of never hitting was that the cloyt implementation totally ignored
  nested repositories. And the fact that the parent repository excluded the nested repository sure as heck does not
  mean that I'm uninterested in it..." So the checkout the client gives includes every checkout nested in it, such as
  `.claude-shared` and submodules, whatever the parent's `.gitignore` says. Of 89 folders with a `.git` found under
  `C:\Dev` on 2026-12-12, 42 were nested in another checkout. He accepted one limit with "OK": the walk doesn't go
  into an ignored folder that is no checkout itself, such as `bin`, so a repository buried deeper in one isn't found.
- **Full paths link, wherever the file is:** "file paths that are essentially absolute paths should work. We don't go
  looking for a.png across the full computer, but C:\\dev\something.txt links same with %TEMP%\afile.md". So Loynks,
  not the client, owns links to files outside the checkout that a full path names, and a variable such as `%TEMP%`
  needs its value: in Cloyt each aigent has a temporary folder of its own.

As of 2026-12-12 this is a brainstorm: "We are not rushing to produce code right away".

This raigent's thoughts on both choices, with measurements, are on the same topic. See also
[[what-loynks-is-comes-only-from-magnus]].
