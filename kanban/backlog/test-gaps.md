# Story — Close the test gaps the mutation runs found

**Raised:** 2026-12-20 (owner, from the full Mutato runs delivered by `kanban/completed/mutation-testing-with-stryker.md`)
**Refined:** 2026-12-20 against `origin/master` at `839d58af`, which carries the gate.

## What
The nightly mutation gate plants small faults in Domain and Application source. Mutants that no test notices ("unkilled": survived, uncovered or timed out) are recorded per file in `build/mutation-baseline.json`: 554 in Domain across 34 files, 255 in Application across 71. This story kills the ones that matter with tests, accepts the rest with a reason, and lowers the baseline to match. It changes no `src/` behaviour.

## Why it matters
The Scorer, Contest Director and Pilot rely on the draw, scoring and penalty code being right. A suite that stays green when `>` becomes `>=` in a draw search cannot catch a future slip there. Most survivors are noise, but the real gaps sit where a wrong comparison costs a pilot a place.

## Premises re-verified (kanban rule 8, 2026-12-20)
- The gate, nightly workflow, baseline and accepted-mutants file are on `master` (`build/check-mutation.sh`, `build/mutation-baseline.json`, `build/mutation-accepted.json`). The earlier note that the gate lived only on an unmerged branch is gone.
- The baseline is the survivor list: no 85-minute run is needed to start. Totals drifted from the first snapshot (Domain 546 → 554, `Teams.cs` 6 → 7, `ScoringService.Walk.cs` 32 → 38); the baseline wins.
- `Teams.cs` is already a stub, `kanban/backlog/team-id-parsing-tests.md` (six `TryParse` mutants plus the `ProtectedPair` `A`-is-smaller assertion). A completed story cites that path and completed stories are never edited, so the stub stays and **this story leaves `Teams.cs` to it**.
- `build/mutation-accepted.json` matches one mutant per entry (mutator, original text, replacement): there is no wildcard, and an entry that matches nothing fails the gate. Accepting many mutants costs one entry each.
- Heavy property tests time out under a full run, so some verdicts flip between runs (about 34 in `GroupCandidates.cs`, `ScoringService.Walk.cs`, `RoundSearch.cs`, `FlightMetricResolution.cs`). The gate re-runs a worse file alone before failing it; use `--files <file>` for the real number.

## Decisions (owner, 2026-12-20)
**Track:** tests-only — adds and hardens tests, changes no `src/` behaviour. A survivor that turns out to be a real bug stops the story: the fix is a new full-track story (house rule 6).

**Corpus-affecting:** no — no scoring, class definition, seed data, draw or fixture change.

**Open for the owner (one question):** how to treat string mutants (error and message text; about 380 of the 809). Recommendation: kill the ones that are a machine-matched code or a rule-bearing message (for example `teamClassification.unknownMethod`); accept the free-text rest, each with its reason. Option B is to kill every one, which is hundreds of brittle exact-text assertions. WI-1 to WI-3 do not depend on this answer.

## Triage rule (applies to every work item)
For each unkilled mutant choose one, and record it:
1. **Kill** — a test fails when the fault is planted, and passes on the real code.
2. **Accept** — an equivalent or low-value mutant goes in `build/mutation-accepted.json` with a one-line reason.
3. **Bug** — the code and the rule or glossary disagree: stop, raise a full-track story.
A survivor in scoring, draw or penalty code is checked against the rules (`fai-rules`) before it is accepted. Never accept a mutant in scoring, draw or penalty code as "low value".

## Test plan
- **Invariants** (what each kind of new test must hold; the gate is the proof):
  - Every mutant killed has a test that fails with the fault planted and passes without it.
  - A new test asserts an observable result (return value, event, error code), never an internal call.
  - A comparison boundary is tested on both sides and at the boundary itself (a value equal to the limit, and one step either side).
  - A canonical-ordering or normalising rule is asserted on both input orders.
  - An error a client matches on is asserted by its code, not only that some error occurred.
  - No accepted entry lacks a reason, and none matches nothing (the gate refuses a stale one).
- **Scenarios:** none new by default. The gaps are unit-level: use the existing Domain and Application test projects. Add a Gherkin scenario only where a survivor is a user-visible behaviour no feature already names, under `tests/Soarscore.Acceptance.Tests/Features/`, in the user's own words.

## Work items
Each item ends the same way: run `build/check-mutation.sh --files <the item's files>`, then `--update-baseline`, and commit the lowered numbers with the tests. Order is by risk, highest first.
- **WI-1 — Domain draw, scoring and penalties.** `Competition.Draw.cs` (14), `Competition.Penalties.cs` (33), `ScoringService.Walk.cs` (38), `ScoringService.Penalties.cs` (4), `ScoringService.cs` (3), `PenaltyEngine.cs` (7), `RankingEngine.cs` (6), `RoundSearch.cs` (5), `GroupCandidates.cs` (14), `FlightSelector.cs` (7), `FlightInterpreter.cs` (4), `FlightMetricResolution.cs` (17), `ReflightSelector.cs` (14), `TeamClassification*.cs` (17). Check each against `fai-rules` first.
- **WI-2 — `Competition.cs` and its partials.** `Competition.cs` (179, a third of Domain), `Competition.Lifecycle.cs` (10), `Competition.Entries.cs` (6). Split by the aggregate's behaviours as the survivors group.
- **WI-3 — Other Domain.** `ReadingScale.cs` (37), `Entry.cs` (25), `ParameterResolver.cs` (18), `PilotGroup.cs` (15), `Person.cs` (14), `WindowPlausibility.cs` (13), `ParameterReferenceConverters.cs` (13), `Result.cs` (12), `InstrumentSetCheck.cs` (11).
- **WI-4 — Application commands and validation.** `ClassDefinitionValidation.cs` (47), `ClassDefinitionIngestion.cs` (7), `OpenEntry.Guard.cs` (11), `ScoreTaskRound*.cs` (10), `RejectDraw.cs` (7), `PrescribeDraw.cs` (4), `AmendMeasurement.cs` (4), `CreateCompetition.cs` (3), `CorrectInstrumentDeclaration.cs` (3), `LinkSignIn.cs` (8), `CreatePilotGroup.cs` (4), and the pilot-group and people commands.
- **WI-5 — Application reads, policies and tapes.** `EventLogSummariser.cs` (34), `CompetitionProjection.cs` (9), `GetDrawMatrix.Matrix.cs` (5), `TaskResolver.cs` (5), `TapeIntegrity.cs` (5), `ITapeCatalogue.cs` (4), `CapturePolicyPolicy*.cs` (9), `ContactDetailsPolicy.cs` (2), `CurrentUser.cs` (3).
- **WI-6 — The tail.** Every remaining file with a non-zero baseline in `build/mutation-baseline.json`.
- **WI-7 — Reconcile.** Delete nothing from `src/`. Confirm `Teams.cs` is untouched here and still owned by `kanban/backlog/team-id-parsing-tests.md`. Record any bug found as a backlog stub, and any settled non-decision in `kanban/deferred-decisions.md`.

The story is large; each WI is independently shippable, and `/start-story` may take them one per sitting.

## Acceptance criteria
- For each file in a work item, its entry in `build/mutation-baseline.json` is 0, or equals the count of mutants that remain after the accepted ones, each with a reason in `build/mutation-accepted.json`.
- `build/check-mutation.sh --files <file>` passes for every file a work item names, and `--self-test` passes.
- Planting a fault a new test claims to kill (a flipped comparison, a negated condition) makes that test fail; the test names the behaviour, not the line.
- No file under `src/` changes behaviour, and no mutant in scoring, draw or penalty code is accepted without a rule check recorded in its reason.
- Any real bug found is a backlog stub, not a change in this story.
- The nightly run after merge shows the total below the starting 554 + 255 less `Teams.cs`.
