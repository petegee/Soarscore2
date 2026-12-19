# Story — Close the test gaps the mutation runs found

**Raised:** 2026-12-20 (owner, from the full Mutato runs on branch `story/mutation-testing-with-stryker`)
**Track:** tests-only — adds and hardens tests, changes no `src/` behaviour. A gap that turns out to be a real bug stops the story: the fix is a new full-track story (house rule 6).

## What
Three full Mutato runs over Domain and Application planted about 3,400 small faults. Roughly a quarter went unnoticed by every test: 546 in Domain, 255 in Application (run of 2026-12-20). Each one is a place where a one-line change to the code leaves the whole suite green. This story records them and closes the ones that matter, out of band from the mutation gate.

## Why it matters
The Scorer, Contest Director and Pilot rely on the draw, scoring and penalty code being right. A suite that stays green when `>` becomes `>=` in a draw search cannot catch a future slip there. Most survivors are noise, but the real gaps sit in exactly the code where a wrong comparison costs a pilot a place.

## The gaps found

**Known real gaps (found by hand, certain)**
- `Competitions/Teams.cs`: six `Guid.TryParse` mutants in `ScoringTeamId` and `ProtectionGroupId` have no covering test. Nothing checks that a team or protection-group id string parses to the right value, or that a bad string is refused.
- `Competitions/Teams.cs` `ProtectedPair`: flipping `<= 0` to `> 0` makes `A` the larger id and every test still passes. Nothing asserts that `A` is the smaller one. (The `<= 0` to `< 0` flip is equivalent: equal ids give the same pair.)

**Uncovered code (no test runs it at all), by file**
- Domain (94 mutants): `Competition.cs` 18, `ParameterResolver.cs` 13, `Result.cs` 12, `ParameterReferenceConverters.cs` 8, `Teams.cs` 6, `Competition.Draw.cs` 5, `InstrumentSetCheck.cs` 5, `ReflightSelector.cs` 5.
- Application (95 mutants): `EventLogSummariser.cs` 32, `ClassDefinitionValidation.cs` 10, `RejectDraw.cs` 7, `CompetitionProjection.cs` 7, `TaskResolver.cs` 5, `TapeIntegrity.cs` 5, `PrescribeDraw.cs` 4.

**Weakly asserted code (tests run it but would not notice a change), highest counts**
- Domain: `Competition.cs` 179, `ReadingScale.cs` 37, `Competition.Penalties.cs` 33, `ScoringService.Walk.cs` 32, `Entry.cs` 25, `ParameterResolver.cs` 18, `Competition.Draw.cs` 16, `FlightMetricResolution.cs` 16, `PilotGroup.cs` 15, `Person.cs` 14, `ReflightSelector.cs` 14, `GroupCandidates.cs` 13.
- Application: `ClassDefinitionValidation.cs` 47, `EventLogSummariser.cs` 34, `OpenEntry.Guard.cs` 11, `CompetitionProjection.cs` 9, `LinkSignIn.cs` 8, `ClassDefinitionIngestion.cs` 7, `RejectDraw.cs` 7, `ScoreTaskRound.cs` 7.
- By kind: 283 of the 546 Domain survivors are string mutants (error and message text). 95 of the 255 Application ones are too. Many of these are low value; some are not (a validation message a client matches on).

**Known to be noisy, so triage before writing a test**
- Some survivors are equivalent mutants, where the change cannot alter behaviour. Those need a recorded reason, not a test.
- About 34 Domain verdicts in the draw and scoring files (`GroupCandidates.cs`, `ScoringService.Walk.cs`, `RoundSearch.cs`, `FlightMetricResolution.cs`) flip between runs because heavy property tests time out under mutation. Their counts are not exact.

## Before starting
- The survivor list comes from the mutation gate on branch `story/mutation-testing-with-stryker`, which is not on `master` yet. To regenerate it, run `build/check-mutation.sh --all` on that branch (about 85 minutes) or `--files <file>` for one file (minutes). The counts above are a snapshot; re-run before relying on one (kanban rule 8).
- Triage first, in the order Domain draw, scoring and penalty files, then Application commands and validation, then the rest. For each survivor decide: kill it with a test, accept it with a reason (equivalent or low value), or raise a bug.
- A survivor in scoring, draw or penalty code must be checked against the rules (`fai-rules`) before it is written off. If the code and the rule disagree, that is a bug, and it stops this story.
- Overlap to settle: the mutation story branch carries a stub `team-id-parsing-tests` for the `Teams.cs` items above. Once both are on `master`, keep one. Recommend keeping this story and dropping that stub.
- Not yet refined: the work items, invariants and acceptance criteria come from the `product-owner` refine pass after triage.
