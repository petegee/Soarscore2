---
name: prose-to-test
description: Sweep the prose that agents are fed (AGENTS.md, CLAUDE.md, skills, subagents, docs, memory) for code qualities left to agent judgement that a deterministic unit test could enforce, prove each proposed test works with no false positives, and report the proven list to the owner. Read-only on the repository. Use whenever the owner asks to sweep, audit or mine rules for tests, to make the process more deterministic or less reliant on judgement, to find "rules that should be tests" or "what could be an architecture test", or asks whether a written convention can be checked automatically.
---

# Prose to test

Every rule an agent has to remember is a rule it can forget. This sweep finds the
ones a unit test could hold instead, and proves each test before offering it. An
unproven idea is worth little: a check that cries wolf gets suppressed, and one
that never fires gives false comfort.

**Read-only.** Change nothing in the repository: no tests, no edits to the prose,
no stories, no commits. All prototyping happens in a copy under the scratchpad.
The owner decides what gets built.

If the owner names a file or topic, sweep only that. Otherwise sweep everything.

## 1. Inventory

Run `scripts/inventory.sh` (paths here are relative to this skill's folder). Read
every file it lists that states standing rules about this repo; skim and skip
generic third-party guidance (SDK install, framework how-tos). Say which you
skipped.

## 2. Collect candidates

For each rule, record `file:line` and the sentence. The same rule is often stated
in several places: record them all, as one candidate. Note contradictions between
statements — the owner needs to hear about those whether or not a test follows.

Keep a rule only if all of these hold:

- It is a quality of something in the repository (code, project files, seed JSON,
  feature files, board, docs), not of how an agent behaves. "Ask the owner first"
  leaves nothing to inspect.
- A pure function of the checked-out files and built assemblies can decide it:
  no network, clock, store, git history or model call.
- Pass and fail need no taste. "Short comments" is not testable until a number
  exists. Do not invent the number: list it under *Needs your decision*, with
  what the tree would score at two or three thresholds.

A rule is often testable in part. "Culture-invariant formatting" as a whole may
need judgement while "no `ToString(\"N2\")` without a provider" does not. Propose
the narrow, exact part and say what is left to judgement.

## 3. Drop what is already enforced

Check `tests/Soarscore.Architecture.Tests/`, `.editorconfig`, the analysers in
`Directory.Build.props`, `build/check-*.sh`, `build/git-hooks/`,
`build/agent-hooks/` and CI. An existing gate that covers the rule means no new
test; note the prose as a candidate for trimming. Where the gate covers less than
the prose claims, the gap is the candidate. Where a compiler or analyser setting
would do the job better than a test, say so rather than writing the test.

## 4. Choose how to check it

Prefer the check that sees meaning over the one that sees characters:

| The rule is about | Use |
|---|---|
| Dependencies between layers or types | ArchUnitNET |
| Shape of types, attributes, signatures | reflection over the built assemblies |
| Syntax (a construct, a call, a loop) | Roslyn syntax tree |
| What a name resolves to (which overload, which type) | Roslyn semantic model, or a banned-API analyser |
| Wiring, routes, DI | build the app with `Composition.Build`, as `RouteShapeTests` does |
| Project files, JSON, features, markdown | parse the format; regex only for flat text |

Regex over C# matches comments and strings; use it only when the rule really is
about the text. Read `ForLoopTests.cs` and `ClassAgnosticismTests.cs` first and
follow their shape (and skim every other test in that folder for coverage): a pure scan over explicit paths, self-tests that plant
samples, a proof the scan reaches real files, and an allowlist only if needed,
which can only shrink.

## 5. Prove it

```bash
.claude/skills/prose-to-test/scripts/sandbox.sh <scratchpad>/prose-sandbox
```

In the copy, write each prototype as it would be committed, in
`tests/Soarscore.Architecture.Tests/`, one class per rule, and run:

```bash
dotnet test --project tests/Soarscore.Architecture.Tests/Soarscore.Architecture.Tests.csproj
```

(from the copy's root, never from elsewhere, or the runner setting is lost; add `--filter-class '*NameTests'` to run one). Run the
existing tests once first, so a broken sandbox is not mistaken for a result.

Warnings are errors here, so a prototype must satisfy the analysers to run at all
— that is part of "can be implemented". A planted file often trips unrelated
analysers; for runs with plants only, add
`-p:TreatWarningsAsErrors=false -p:CodeAnalysisTreatWarningsAsErrors=false`.
Read the failure and confirm it is your rule naming your plant: a build error
looks like a failed run and proves nothing.

A candidate is **proven** only with all five:

1. **Current tree.** Open every hit and call it: real violation or false
   positive. One false positive means tighten and rerun, or reject. Do not
   allowlist a false positive.
2. **Catches planted violations.** Plant the break in more than one form (alias,
   fully qualified name, split over lines, a different folder, whatever applies).
   Include one planted in the real tree, not only a temp-file self-test, so that
   path filtering is exercised too. For reflection and ArchUnitNET rules the
   plant must compile into the product assembly.
3. **Ignores near-misses.** Plant legitimate code that looks like a violation:
   the word in a comment or string, a similar name, the permitted exception.
   This is the real false-positive evidence; a clean current tree only shows the
   rule has not been tempted yet.
4. **Cannot pass emptily.** The test asserts it saw files, types or routes.
5. **Repeatable.** Three runs (one with `LC_ALL=tr_TR.UTF-8`), identical result by exit code and counts (the runner translates its own
   output under another locale, so do not grep for English); output sorted; no dependence on
   file enumeration order, culture, working directory or machine-local files.

Keep planted cases as self-tests inside the prototype where possible, so the
evidence travels with the code. Delete real-tree plants before judging the next candidate:
one rule's plant must not fail another's test.

Never report a candidate as proven from reasoning alone. Anything not run is
listed as unproven, with why.

## 6. Report

Plain language, decision first, each candidate readable without opening anything.

1. One line: how many proven, rejected, needing a decision.
2. Table, best first (rule broken often or costly to miss, cheap to check):
   rule in a sentence · verdict · violations today.
3. Per proven candidate:
   - **Rule** and where it is written (`file:line`).
   - **Test**: what it checks, technique, full path of the prototype.
   - **Evidence**: current-tree hits; planted caught n/n; near-misses ignored
     n/n; runtime. When the tree has many violations, give the count and a few
     read examples, and propose a per-file baseline that only shrinks.
   - **Example**: a concrete line of code it would fail.
   - **Misses**: forms it does not catch. The prose can only be trimmed for what
     the test actually holds.
   - **Existing violations**: fix first, or allowlist that only shrinks.
   - **Prose to trim** once it lands.
4. *Needs your decision* — thresholds, contradictions, exceptions.
5. *Rejected* — one line each with the reason, so the next sweep does not retry
   them without cause.
6. What was not swept.

End by asking which to turn into a story. Prototypes live in the scratchpad,
which a reboot clears; say so.
