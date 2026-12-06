# Story — Curate NZ-master comp 33 and pair it with the NZ F3K GliderScore seed

**Started:** 2026-11-20
**Raised:** 2026-11-19 (split out of `kanban/completed/f3k-gliderscore-fixture-pairing.md`;
the shipped sample comp is not paired, so a real NZ comp is the third witness)
**Refined:** 2026-11-19; premises re-checked 2026-11-20

## What

Curate NZ-master competition 33 (noted earlier as "2019 NI Series 1"; confirm the name
at curation) into a new fixture, then pair it with `85e-nz-f3k-gliderscore`: replay,
ledger every difference, flip the registry row. One comp, not two or three: comp 33 is
the one that adds evidence the two paired fixtures lack, and a further comp would add
none (see the survey).

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need F3K evidence beyond two comps,
and in particular evidence for a **penalised round**: the two paired fixtures have no
penalty rows, so no GliderScore F3K penalty has ever been parallel-run.

Worked example: in comp 33 round 5 is the poker `E`; in group 2 pilot 80 flies a
poker round (raw 418, normalised 793.2) and GliderScore subtracts 300 from their
total. After this story the ledger shows whether Soarscore takes the same 300 off the
same pilot, and whether the 14-pilot, 15-round order matches GliderScore's.

## Survey (2026-11-19)

Scratch extraction of the NZ master (gitignored, never committed), the 25 F3K comps
with scored rows:

- No comp uses a code the two paired fixtures lack. `C(2)`, `C(3)`, `E(2)`, `L(1)`,
  `U10`, `U15` appear in no schedule, and `A(1)` only in the unpaired sample comp.
- Only comps 33 and 52 carry a penalty row besides the sample comp.
- **Comp 33**: 14 pilots × 15 rounds × 3 groups, 210 rows, every pilot in every round,
  no re-flights, one zero row (R8 `G`), `PrelimCompNo = -1` (off), no `CompSeries` rows,
  all `TaskNo = 5`. Schedule: `A(2) B(1) I K E D C(1) G J H F B(2) K E B(2)`. It repeats
  `K`, `E` and `B(2)`; has two poker `E` rounds and one ladder `D` round whose rows use
  the landing/deduction slots in 8 of 14 cases (4 of those also use the deduction
  slot): those slots hold real ladder rungs 6 and 7 stored as minutes-and-seconds (145 is
  1:45, 200 is 2:00), so `85e`'s ladder scores them as GS does. One `Penalty = 300` (R5 G2 pilot 80).
- **Comp 52** (fallback): 16 pilots × 7 rounds × 3 groups; `Penalty = 100` on `E(1)`
  (R4 G1 pilot 101); `D(1) E(1) F G J` only, no ladder or poker-5.
- Not chosen: 15 (no penalty), 84 and 96 (codes already covered by `f3k-june-2020`),
  92 and 132 (nothing the two paired comps lack).

## Before starting

- Depends on `kanban/completed/f3k-gliderscore-fixture-pairing.md` (poker capture and the
  first two ledgers) — landed first, so the harness and ledger form are settled.
- Re-verify (kanban rule 8): comp 33's counts and the penalty row against a fresh
  extraction (`extract.py --tolerant`, as `tests/GliderscoreFixtures/extract/README.md`
  describes). **Re-verified 2026-11-20** against `gliderscore/NZContests.mdb` (gitignored),
  tolerant extraction: comp 33 is named "2019 F3K NI Series 1 3 heats" (`GSCompClass`
  F3K, so the suggested slug `f3k-ni-series-1-2019` stands); 210 score rows, 14 pilots,
  rounds 1–15, 3 groups, every `TaskNo = 5`, no re-flights, one zero row (R8 G3 pilot
  120), and one `Penalty = 300` (R5 G2 pilot 80, raw 418). `PrelimCompNo = -1`.
  Stored GS settings: `GroupScoreOption`, `GroupScoreDecimals`, `RoundOrTruncate`,
  `Drop1AtRound`, `Drop2AtRound` and `DropScoreOption` are null, `Drop3AtRound` is 99
  — the same pattern as `f3k-june-2020`, so GS drops nothing.
- **Re-verified 2026-11-20 against the tree:** `85e` (`SeedNzF3kGliderscore.cs`) declares
  `safetyAreaPersonContact` at 300 (in the `F3K.4.3` exclusion group), and the
  replay driver posts a `Scores.Penalty` row as a post-sum, competition-scope penalty.
  So a 300 from comp 33 is deducted once from the pilot's total, never per round.
- The registry maps a penalty **by GliderScore task number**, not by round or pilot
  (`CorpusReplayRegistry`, `replay.parallelRun.penaltyInfractions`). Comp 33's rows are
  all `TaskNo = 5`, so one entry `{taskNo: 5, infractionType: safetyAreaPersonContact,
  basisRef: <the inferred-from-amount note>}` covers the single row. An undeclared
  infraction fails the run as a mapping gap, which is invariant 1's G4 check.
- PII re-check of comp 33's 14 pilots is mandatory at curation, as for every fixture.

## Decisions (owner, 2026-11-19)

**Track:** standard — fixture, registry and ledger data, no harness change
(the penalty mapping and registry pins already exist); no new scoring behaviour and nothing under `src/`.
A real scoring defect found in triage stops the story: the fix is a new **full** story
(house rule 6).

1. **One comp, comp 33**, with comp 52 only if the penalty question below goes against 33.
   Reconfirmed 2026-11-20: no second comp. The filename says "extra-comps" but is kept
   so existing citations survive; a second penalty witness (comp 52) would be its own story.
2. **Ledger, not seed edit**, as in the pairing story: GS rounding, drop slots and
   tie-break differences are ledger entries.
3. **The D ladder rows need no ledger entry (corrected 2026-11-20, owner ruling on the
   plan audit).** The landing and deduction slots hold real rungs 6 and 7, and the replay
   records every non-zero slot as a flight, so `85e` scores all 14 round-6 rows exactly
   as GS does (pilot 80 flew 30/45/60/75/90/105/120 s; GS 525, seed 525; the same held
   for southern-fling round 9). This replaces the earlier plan to ledger 8 rows.

4. **The untyped 300-point penalty is mapped by amount (owner, 2026-11-19, Option A).**
   GS records `Penalty = 300` (R5 G2 pilot 80) with no cause. In F3K, −300 is the
   penalty for airborne contact with a person inside a safety area (`F3K.4.3` 2), and
   `85e` declares exactly that as `safetyAreaPersonContact` (300 points). The row is
   mapped to it through the fixture's `penaltyInfractions` entry in the registry, and
   the provenance states the cause is **inferred from the amount, not recorded**: the
   replay proves the arithmetic (300 deducted once), not the cause. No harness or class
   change. Option B (hold the pair until someone who ran the comp confirms the cause)
   was declined. Comp 52 would not avoid the question: its single 100 is as untyped.

**Expectation to set before replay (2026-11-20).** The seed drops one `ByRound` score
once six rounds are complete; comp 33 has 15. Comp 33's stored GS drop settings are
null or 99 as in `f3k-june-2020` (checked), so GS drops nothing and most totals, and
possibly places, will differ from the seed by the dropped round. That is the expected,
ledgered "drop configuration" cause (invariant 6), not a defect — say so in the ledger
reason. It also means the worked example's "order
matches" holds only if no drop changes a place; the ledger will say which.

## Test plan

- **Invariants** (witness cells pinned; properties where generation helps):
  1. **No refusal at G1 or G4.** Every task code in comp 33's 15 rounds is in `85e`
     and the penalty row's infraction is declared by the seed: no
     `prescribeDraw.taskNotInCatalogue`, no mapping-gap refusal.
  2. **The penalty is exact.** Pilot 80 loses exactly 300 once; no other pilot has a
     deduction; the pilot's total equals the sum of kept normalised cells minus 300.
  3. **Raw grain exact unless ledgered.** Every in-window `(round, group, pilot)` cell
     equals GS's `RawScore`, or is in the ledger with a stated cause.
  4. **The ladder is exact.** Round 6 (`D`) raw equals GS's `RawScore` on all 14 rows,
     including the 8 that use rung 6 and the 4 of those that also use rung 7.
  4a. **Group-minimum warnings are exactly 15.** Each round draws groups of 5/5/4, so
     each records one warning, for group 3 at 4 pilots against the seed's minimum of 5
     (a "should"); no round is refused.
  5. **Ledger is complete and minimal.** Strict ledger mode passes: every difference has
     an entry, every entry names a real difference.
  6. **Normalised and ranking differences have a stated cause**: GS decimals or
     `RoundOrTruncate` for the former; the drop or tie-break configuration for the latter.
  7. **The seed is untouched** (byte-identical `85e`), nothing under `src/` or `docs/`
     changes, and no master data is committed (the fixture holds comp 33 only).
  8. **Registry and index coherence**: `corpus.py regen --check` passes,
     `validate.py tests/GliderscoreFixtures/<slug> --registry
     tests/GliderscoreFixtures/corpus-registry.json` and `validate.py --registry
     tests/GliderscoreFixtures/corpus-registry.json` pass; the fixture appears once.
- **Scenarios** (the seed replay suite in `tests/Soarscore.Acceptance.Tests`, beside the
  pairing story's two):
  - *comp 33 replays against the NZ F3K GliderScore class, poker penalty included.*
  Runs on both stores (`SOARSCORE_TEST_STORE`).

## Work items

- **WI-1 — curate the fixture.** Extract comp 33 (tolerant mode), slice it into
  `tests/GliderscoreFixtures/<slug>/` (suggested slug `f3k-ni-series-1-2019`; confirm the
  comp's name first) with the same files as `f3k-june-2020` (class-definition, competition,
  entries, scores-raw, expected-scores, expected-result, `ladder.py`, provenance,
  divergences, and the `extract/` folder),
  PII re-checked, no master data committed. The fixture's class-definition declares
  `competitionPenalty` with `DeductPoints 300`, in the shape `f3k-sample-comp` uses, so
  the parity replay accepts pilot 80's penalty row. Parity (literal-record) path green.
- **WI-2 — penalty mapping** (Decision 4): a
  `penaltyInfractions` entry for the fixture and a provenance note separating the
  observed 300 from its unrecorded cause.
- **WI-3 — replay and ledger.** Replay all 15 rounds against `85e`, triage every
  difference into `parallel-run/85e-nz-f3k-gliderscore.json`, record the measured
  outcome by grain and cause; include the GS-versus-seed rounding, drop and tie-break
  settings. No round-6 entry is expected (Decision 3).
- **WI-4 — registry.** Edit only `corpus-registry.json` (`index.md` and
  `parallel-run-mapping.md` are generated): add the fixture with a parity mode and a
  parallel-run mode, each pinning `ledgerSize`, the parallel-run mode also its `expect`
  per grain and `warningCount: 15`; add the `penaltyInfractions` entry and `seedPairing`;
  change "two" to "three" in the two `uncoveredReason` notes that count the NZ F3K comps
  (lines ~853 and ~893), and add the new slug to the list line ~893 names
  ("southern-fling, june-2020, <slug>").
  Then run `corpus.py regen` and `validate.py` as in invariant 8.
- **WI-5 — gate.** Full gate on both stores: build, tests, `dotnet format
  --verify-no-changes`, `build/check-inspections.sh`, strict ledger mode,
  `build/check-citations.sh` silent.

## Acceptance criteria

- [ ] Comp 33 exists as a fixture (own folder, PII checked), passes parity, and replays
  against `85e-nz-f3k-gliderscore` with no G1 or G4 refusal, on sqlite and postgres.
- [ ] Its ledger at `tests/GliderscoreFixtures/<slug>/parallel-run/85e-nz-f3k-gliderscore.json`
  passes strict mode with every difference explained.
- [ ] Pilot 80's 300-point deduction is applied once and shown exact; the provenance
  states the cause is inferred from the amount (or the owner's alternative ruling).
- [ ] Round 6 (`D`) raw is exact on all 14 rows, and the registry pins exactly 15
  group-minimum warnings.
- [ ] Registry, index and mapping show the pair `done`; `corpus.py regen --check` and
  both `validate.py` commands in invariant 8 pass.
- [ ] `85e` regenerates byte-identical; the diff touches nothing under `src/` or `docs/`;
  no NZ-master file is committed.
- [ ] The measured outcome (differences by grain and cause) is in the story's completion note.

## Cross-reference (house rule 2)

Checked against `docs/users.md` (Organiser, Pilot: trustworthy standings), NFR-1/2 (class
is data, seed untouched), NFR-4 (a missing score never gates results; no pilot is missing
here) and `docs/rules/f3k.md` § penalties (`F3K.4.3` 2: −300 for airborne contact with a
person inside a safety area). `docs/rules/nz/` has no non-NDC penalty, so ledger reasons
cite GS settings. No new glossary concept. The related backlog story
`kanban/completed/aggregate-penalties-accrue-per-task-round.md` does not bite: there is one
penalty, so once-per-attempt accrual cannot over- or under-count it.

## Completion note (2026-11-20)

Measured outcome of `f3k-ni-series-1-2019` against `85e-nz-f3k-gliderscore`:

- **Raw:** 210 of 210 cells exact, including the round-6 ladder (all 14 rows; 8 use
  rung 6, 4 of those also rung 7) and poker `E` in rounds 5 and 14. No ledger entry.
- **Normalised:** 210 of 210 exact.
- **Ranking:** 8 pilots change place (76, 77, 78, 79, 82, 83, 90, 103), one cause: the
  seed drops each pilot's worst round once six rounds are complete and GS drops nothing
  (stored knobs null/99). Ledger: 8 entries, 24 cells. No Score ties.
- **Penalty:** pilot 80's 300 is deducted once (GS 12935.8 = 13235.8 − 300); the cause
  (`safetyAreaPersonContact`) is inferred from the amount, not recorded by GS.
- **Warnings:** 15 group-minimum warnings (groups of 5/5/4 each round), pinned.
- **Gate:** build, 2593 tests, format, inspections, and the replay suite on sqlite and
  postgres pass. `CorsPreflightSmokeTests` fails intermittently in the parallel
  acceptance run (environment-variable race, already in `kanban/tech-debt.md`).
- **Review:** code-reviewer, ACCEPT: YES; one P3 (a stale story path in the fixture's
  class-definition) fixed.
