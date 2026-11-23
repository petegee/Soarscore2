# Story — Gate code complexity deterministically

**Started:** 2026-11-24

**Raised:** 2026-11-24 (CodeScene study on code quality and agent token cost; "what more can we run?")

## What
Make "this change did not make the code harder to read" a failing check, not a
review opinion. Three parts, all deterministic static analysis:

1. **Absolute caps on the Roslyn complexity rules we already ship.** Set each
   threshold explicitly in `.editorconfig` (and a `CodeMetricsConfig.txt` for the
   CA rules) and raise the rule to `warning`: cognitive complexity (S3776),
   expression complexity (S1067), nesting depth (S134), parameter count (S107),
   file length (S104), cyclomatic complexity (CA1502), maintainability index
   (CA1505), class coupling (CA1506).
2. **A per-file metrics ratchet.** Run `Microsoft.CodeAnalysis.Metrics` over the
   solution, record per-file worst-method complexity and file size in a baseline
   JSON beside `build/inspection-baseline.json`, and fail when a touched file's
   numbers get worse. This catches slow drift that stays under the absolute caps.
3. **A duplicate-code run** (`dotnet jb dupfinder`, from the ReSharper tool
   already installed) in the same gate, ratcheted per file like the inspections.

Both gates join `build/check-inspections.sh`'s place in the "work is not done"
checklist in `AGENTS.md`.

Out of scope: splitting the over-limit methods and promoting `MA0051` to
`warning` (own story, see below); evaluating CodeScene (commercial, deferred).

## Why it matters
Serves the owner as maintainer and every agent working this repo; no contest-day
user (`docs/users.md`: Organiser, Contest Director, Scorer, Pilot) sees any
change. `AGENTS.md` already makes static analysis "a gate, not advice";
complexity is the gap. The CodeScene study (465 agent-authored PRs; observational
and vendor-authored) found Complex Method and Complex Conditional predicted agent
token cost, while duplication did not. Without a gate, each change can quietly
make a file harder for the next agent to edit.

## Before starting
- **Re-verify (rule 8):** `kanban/tech-debt.md` says 19 methods exceed the `MA0051`
  limit; `build/inspection-baseline.json` lists 20 (`Competition.cs` 5,
  `ScoringService.cs` 2). No S3776, S1067, S134, S107, S104 or CA15xx setting
  exists in `.editorconfig` today, so each is at its analyser default or off.
- **Day-one tension (resolved 2026-11-24: owner confirmed the proposed resolution).** The owner chose absolute caps, and
  chose to split the method-splitting into its own story. If a cap is set at the
  analyser default and existing code already exceeds it, the build fails and
  nothing can merge. **Proposed resolution:** WI-1 measures first; each cap is the
  tightest value today's code passes (no suppressions), and any rule whose
  analyser default would have offenders gets a `kanban/tech-debt.md` item listing
  them, plus the cap tightened in the story that fixes them.
- **Tests are exempt** from the new rules (`MA0051` is already declined in
  `tests/`, decided 2026-10-21): BDD scenarios and fixtures are naturally long.
- **Over-splitting risk.** Hard caps can push agents to chop a long method into
  poorly named fragments that score better and read worse. The code-reviewer's
  judgment in `/finish-story` is the backstop.

## Decisions (owner, 2026-11-24)
**Track:** standard — gate wiring only; no `src/` behaviour changes.

1. Absolute caps on day one for the Roslyn rules (see tension above).
2. Method-splitting and the `MA0051` promotion are a separate story
   (`kanban/backlog/split-over-long-methods.md`).
3. The duplicate-code run is in this story; CodeScene is not.

## Test plan
- **Invariants** (for the per-file ratchet comparison):
  - A file whose worst-method complexity or size is greater than its baseline
    fails the gate; equal or lower passes.
  - A file absent from the baseline is treated as baseline zero growth: a new
    file over the caps fails, a new file under them passes.
  - Improving a file never fails the gate, and `--update-baseline` only ever
    lowers recorded values unless explicitly told to accept a regression.
  - The same tree produces byte-identical metrics output on two runs.
  - Files under `tests/` are never measured.
- **Scenarios:** none. No user-facing behaviour, so no feature file. The
  comparison logic is checked by a script self-test over synthetic metrics
  files kept with the gate script.

## Work items
- **WI-1** Measure: build with each rule enabled at its default and at candidate
  caps; record the counts. Choose each cap per the resolution above.
- **WI-2** Set the caps and severities in `.editorconfig` and
  `CodeMetricsConfig.txt`; add tech-debt items for any offenders.
- **WI-3** Per-file metrics script and baseline, with the self-test for the
  invariants above, wired next to `build/check-inspections.sh`.
- **WI-4** Duplicate-code run with its own baseline in the same gate.
- **WI-5** Add the new gates to the "work is not done until" line in
  `AGENTS.md` (proposed to the owner first, house rule 4) and to CI and the
  git hook alongside the existing inspection gate.

## Acceptance criteria
- `dotnet build` fails when a non-test method breaks any configured cap.
- `build/check-metrics.sh` (name to be settled in WI-3) exits non-zero when a
  file's worst-method complexity or size is above its baseline, and zero on the
  committed tree.
- The duplicate-code run exits non-zero when a file gains duplicated blocks
  beyond its baseline.
- `dotnet format --verify-no-changes`, the tests and the existing
  `build/check-inspections.sh` still pass.
