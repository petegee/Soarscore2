# Story — A per-round running-total read

**Raised:** 2026-11-12 (owner: the UI's detailed results prints the same final
total on every round table) · **Started:** 2026-11-12

## What

A dedicated read returning each competitor's **cumulative total through every
drawn round** of the competition — round 1's figure is round 1's score, the last
round's is the final total — so a results view can show a running total per round
without the UI adding scores together.

## Why it matters

The Results viewer (`docs/users.md`) reading a finalised competition round by
round has no engine figure for "the total as it stood after round N".
`/competition-result` carries final totals only; `/task-round-result` carries one
round's score. SoarscoreUI's detailed results
(`src/results/DetailedResults.tsx`) therefore repeats the final total on every
round table. Summing the rounds client-side is barred by the UI's law 3 (no score
arithmetic) and would mishandle drops and aggregate penalties, which only the
engine knows. Raised by SoarscoreUI `ss_per-round-totals.md`.

## Before starting

- **Premises to re-verify (rule 8):**
  - `/competition-result` stays final-only: `operational-tie-break-resolution.md`
    D8 forbids extending `CompetitionScoreView`, so this is a **dedicated query**,
    mirroring `GetPendingTieBreaks`.
  - `PhaseAggregator.Aggregate` (`src/Soarscore.Domain/Scoring/PhaseAggregator.cs`)
    applies the drop policy to whatever round set it is handed, so a **prefix**
    re-run yields the "as if the competition ended at round N" figure.
  - `ScoreCompetition` already gathers per-competitor, per-phase task-round scores
    (`scoresByCompetitor`) and the walked `RoundData`; the figure is a projection
    of that walk, no second walk needed.
- **Owner decision:** cumulative penalty treatment (settled below).

## Decisions (owner, 2026-11-12)

**Track:** standard — a read over existing, well-tested aggregation; no new task
or model behaviour. Tests alongside the code.

**Cumulative semantics.** A competitor's cumulative through round N is their
total *as if the competition ended after round N*: the phase aggregate over drawn
rounds 1..N with the drop policy applied to that prefix
(`PhaseAggregator.Aggregate` on the prefix), **less** the competitor's recorded
aggregate-penalty deduction, floored at zero where the class floors totals. On the
last drawn round it equals `/competition-result`'s final score exactly. A round
with no entries carries the previous round's figure. Multi-phase: earlier phases
contribute their full aggregate.

**Shape:** a new query `GetCompetitionProgress` → `GET /competition-progress?CompetitionRef=…`,
returning `CompetitionProgressView { competitors: [{ competitorRef, rounds: [{ phaseOrdinal, roundOrdinal, score }] }] }`.
`CompetitionScoreView` untouched.

## Test plan

- **Invariants:**
  - *Last round = final total.* For any field, every competitor's cumulative on
    the highest drawn round equals `ScoreCompetition`'s final score for them.
  - *No-drop prefix sum.* For a class with no drops and no penalties, cumulative
    through round N equals the sum of that competitor's round scores for rounds
    1..N (a test-computed prefix; test arithmetic is allowed).
  - *Drops honour the prefix gate.* With a drop-worst-1 engaging at K rounds,
    cumulative at N < K is the plain sum; at N ≥ K it is the prefix less the
    worst cell of the prefix.
- **Scenarios:** none new; the acceptance suite gains nothing (no BDD surface for
  a read the UI consumes directly).

## Work items

- **WI-1** — Domain: `RoundTotal` record and `CompetitionResult.RoundTotals`
  (default-empty `init` property, `PendingTieBreaks` precedent); compute the
  per-round prefix aggregates in `ScoringService.ScoreCompetition` and apply the
  aggregate deduction at assembly.
- **WI-2** — Application: `GetCompetitionProgress` query + handler
  (`CompetitionLoader` → `EntryCollector` → `ScoreCompetition` → map
  `RoundTotals`), mirroring `GetPendingTieBreaksHandler`.
- **WI-3** — API: register the handler and map the route in `Queries.cs`.
- **WI-4** — Tests: a domain fact (last round = final; no-drop prefix sum) and a
  handler/store fact; keep them beside the existing scoring tests.
- **WI-5** — `AGENTS.md` repository map needs no change (no new concept); the
  UI's `ss_per-round-totals.md` is discharged once this lands.

## Acceptance criteria

- `GET /competition-progress` returns each competitor's cumulative total for
  every drawn round; the last round's value equals `/competition-result`'s score.
- A class with a drop produces the drop-correct prefix figure (gate honoured).
- Build, tests, `dotnet format --verify-no-changes` and `check-inspections.sh`
  pass.

## As built (2026-11-12)

- **WI-1** — `Soarscore.Domain.Scoring.RoundTotal` and
  `CompetitionResult.RoundTotals` (default-empty `init` property, the
  `PendingTieBreaks` shape). `ScoreCompetition` computes each competitor's
  prefix aggregate per drawn round (the drop policy applied to that prefix,
  each earlier phase added in full) and applies the aggregate-penalty deduction
  at assembly, floored with the final score.
- **WI-2/3** — `GetCompetitionProgress` + `GetCompetitionProgressHandler`
  (`src/Soarscore.Application/Queries/Scoring/GetCompetitionProgress.cs`);
  route `/competition-progress` (`Queries.cs`), DI registration
  (`Composition.cs`), and the `AuthenticatedPolicy` row in both
  `CommandPolicyTable.cs` and the documented table.
- **WI-4** — `CompetitionRoundTotalsTests` (Domain: last round = final total;
  no-drop prefix sum) and `GetCompetitionProgressHandlerTests` (Application).
- **WI-5** — no `AGENTS.md` change (no new domain concept). SoarscoreUI's
  `ss_per-round-totals.md` consumes the read.

**Verification:** Domain 1177/1177, Application 667/667, Architecture 27/27,
Infrastructure 244/244 (sqlite), Acceptance 308/308 · `dotnet format
--verify-no-changes` clean · `check-inspections.sh` all baselined ·
`check-citations.sh` clean. Live on the local engine against the ALES 200
competition `01a1cc68-…`: cumulative totals 991.51 / 2020.95 / 3070.95 (Pete),
1050 / 1855.14 / 2799.79 (Peewee), 949.16 / 1999.16 / 2542.47 (Rowdy),
865.13 / 1308.26 / 2047.24 (FieldRig) — each last round equals
`/competition-result`.
