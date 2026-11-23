# Story — Split the over-long methods and enforce MA0051

**Raised:** 2026-11-24 (carved out of `kanban/in-progress/complexity-gates.md` by the owner)

## What
Split the `src/` methods over the 100-line `MA0051` limit with behaviour-preserving
refactors, then promote `dotnet_diagnostic.MA0051.severity` from `suggestion` to
`warning` in `.editorconfig` so the build blocks any new one.

## Why it matters
Serves the owner as maintainer and every agent working this repo. Long methods are
what the CodeScene study's Complex Method smell measures; today the rule is advice
only, so the count can grow unnoticed.

## Before starting
- **Re-verify (rule 8):** `kanban/tech-debt.md` says 19 methods are over the limit;
  `build/inspection-baseline.json` lists 20 across `Commands.cs`, `Composition.cs`,
  `CapturePolicyPolicy.cs`, `OpenEntry.cs`, `GetDrawMatrix.cs`, `ScoreTaskRound.cs`,
  `TaskRoundRecording.cs`, `Competition.cs` (5), `Entry.cs`, `NormalisationEngine.cs`,
  `RankingEngine.cs`, `ScoringService.cs` (2), `TeamClassification.cs`,
  `FisherConfig.cs` and `MartenConfig.cs`. Count them again.
- Delete the matching `kanban/tech-debt.md` item when the last is split.
- Splits in the scoring engine and aggregates must leave their red/green tests
  green and unedited. Probable track: standard.
- Guard against over-splitting: each extracted method needs a name that says what
  it does, not `Part2`.
