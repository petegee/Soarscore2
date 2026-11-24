# Story — Split the over-long methods and enforce MA0051

**Started:** 2026-11-24

**Raised:** 2026-11-24 (carved out of `kanban/completed/complexity-gates.md` by the owner)

## What
Split the `src/` methods over the 100-line `MA0051` limit with behaviour-preserving
refactors, then promote `dotnet_diagnostic.MA0051.severity` from `suggestion` to
`warning` in `.editorconfig` so the build blocks any new one. When the last method
is split, delete the matching `kanban/tech-debt.md` item.

## Why it matters
Serves the owner as maintainer and every agent working this repo. Long methods are
what the CodeScene study's Complex Method smell measures; today the rule is advice
only, so the count can grow unnoticed. Flipping the rule to `warning` makes the
build the enforcer so the count cannot grow again.

## Before starting
- **Plan audit (2026-11-24):** WI-1 and WI-5 were corrected against
  `.editorconfig`'s own rules — the header command lists only warning/error
  diagnostics, not `suggestion` sites, and a backlog entry resolves by moving it up
  out of the STYLE BACKLOG, not by flipping severity in place.
- **Re-verify (rule 8):** `kanban/tech-debt.md` and `build/inspection-baseline.json`
  both say **20** MA0051 methods across 15 `src/` files. (2026-11-24: the raised
  stub said "19" in one line and "20" in another; re-counted against the baseline
  JSON and the tech-debt item — **20 is correct**.) The files are `Commands.cs`,
  `Composition.cs`, `CapturePolicyPolicy.cs`, `OpenEntry.cs`, `GetDrawMatrix.cs`,
  `ScoreTaskRound.cs`, `TaskRoundRecording.cs`, `Competition.cs` (5),
  `Entry.cs`, `NormalisationEngine.cs`, `RankingEngine.cs`, `ScoringService.cs` (2),
  `TeamClassification.cs`, `FisherConfig.cs` and `MartenConfig.cs`. Count them again
  before starting; the per-method line numbers in `tech-debt.md` have drifted.
- Delete the matching `kanban/tech-debt.md` item when the last is split (house
  rule 5).
- Splits in the scoring engine and aggregates must leave their red/green tests
  green and unedited — the existing suites are the safety net for a
  behaviour-preserving refactor.
- Guard against over-splitting: each extracted method needs a name that says what
  it does, not `Part2`.

## Decisions (owner, 2026-11-24)
**Track:** standard — behaviour-preserving refactor of `src/` and `.editorconfig`,
no domain behaviour change; tests are written alongside the code (here, the
existing suites are run unchanged as the safety net), not authored red-first.

## Test plan
A refactor's proof is that nothing observable changed. There are no new invariants
to property-test; the invariants are the existing suites staying green and the gate
going on.

- **Invariants (what must hold after each split):**
  - Every existing Domain and Application test (unit + CsCheck property + BDD)
    passes **unedited** — a refactor that needs a test edit has changed behaviour.
  - The `Soarscore.Architecture.Tests` layer/route rules still pass — no split
    moves a type across a project boundary or introduces a forbidden dependency.
  - Each extracted method has a single clear responsibility and a name that states
    it; no `Part2`/`Helper1`/`DoWork` shapes.
  - After the final split, `build/inspection-baseline.json` has no `MA0051` entries
    under `src/`.
- **Scenarios (observable through the gate and the suites):**
  - `build/check-inspections.sh` passes with the baseline cleared of `src/` MA0051
    entries.
  - With `dotnet_diagnostic.MA0051.severity = warning`, `dotnet build` succeeds
    with no MA0051 warnings in `src/`.
  - `dotnet test` is green on both stores, unchanged test sources.

## Work items
- **WI-1 — Re-baseline.** Flip `MA0051` to `warning` locally (suggestion-level
  diagnostics don't appear in console output, so the `.editorconfig` header command
  won't list them) to get the current `file:line` list; confirm it is 20 methods
  across the 15 files above. Correct this story's premises if the count moved
  (dated note).
- **WI-2 — Split the scoring engine and aggregates first** (while their property
  and outcome tests are freshest in mind): `ScoringService.cs` (2), `Competition.cs`
  (5), `NormalisationEngine.cs`, `RankingEngine.cs`, `TeamClassification.cs`,
  `Entry.cs`. Largest first within each file. Each split is a behaviour-preserving
  extraction; run the Domain suite after each file.
- **WI-3 — Split the Application queries/commands and policies:**
  `CapturePolicyPolicy.cs`, `OpenEntry.cs`, `GetDrawMatrix.cs`, `ScoreTaskRound.cs`,
  `TaskRoundRecording.cs`, and the method in `src/Soarscore.Api/Commands/Commands.cs`.
- **WI-4 — Split the composition root.** `Composition.Build` (≈398 lines) and the
  two `*Config.cs` methods (`MartenConfig`, `FisherConfig`) are wiring — prefer
  several `Add*`/`Map*` extension methods over one long `Build`. This is the one
  place a split is most likely to be a restructure; keep it behaviour-preserving
  (same registrations, same order where order matters).
- **WI-5 — Flip the gate.** Promote `MA0051` out of the `STYLE BACKLOG` block in
  `.editorconfig`: change `dotnet_diagnostic.MA0051.severity` from `suggestion` to
  `warning` and move the line up into the settled-`warning` area (per the file
  header, resolving a backlog entry means fixing the code and moving it up out of
  the backlog). Rewrite its comment forward-facing — the 100-line limit and that it
  is enforced, no history; update the `MA0051.maximum_lines_per_method`
  comment above (drop its "src/ stays in the backlog" line); and fix the tests-section
  comment so it no longer points at the `[*.cs]` backlog entry above. Confirm
  `dotnet build` is clean.
- **WI-6 — Clear the baseline and reconcile the board.** Remove the `MA0051`
  `src/` entries from `build/inspection-baseline.json` (leave the test-file entries:
  `MA0041` and `MA0154` are out of scope). Delete the matching `kanban/tech-debt.md`
  item. Run the full gate (`build/check-inspections.sh`, `build/check-complexity.sh`,
  `build/check-duplication.sh`, `dotnet format --verify-no-changes`).

## Acceptance criteria
- No method under `src/` exceeds 100 lines: `dotnet build` emits zero `MA0051`
  warnings and `build/check-inspections.sh` passes with no `src/` `MA0051` entries
  in `build/inspection-baseline.json`.
- `dotnet_diagnostic.MA0051.severity = warning` in `.editorconfig`, so any future
  over-long method fails the build.
- The full Domain + Application + Acceptance suites pass on both stores with test
  sources unchanged.
- `dotnet format --verify-no-changes`, `build/check-inspections.sh`,
  `build/check-complexity.sh` and `build/check-duplication.sh` all pass.
- The matching `kanban/tech-debt.md` item is deleted (the discharging story and
  git history are the record).