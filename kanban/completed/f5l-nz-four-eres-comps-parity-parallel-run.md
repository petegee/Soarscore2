# Story — Add four NZ eRES competitions in parity and parallel run

**Started:** 2026-12-04

**Raised:** 2026-12-04 (owner: add every remaining eRES competition in the NZ master,
comps 138, 149, 158 and 169)

## What

Curate four NZ eRES competitions from the NZ master as GliderScore fixtures, build
each oracle with `gs_report.py` (skill `gs-oracle-from-report`), replay each in parity
against its own class definition, and parallel-run each against
`tools/Soarscore.SeedData/json/60-f5l.json` with a landed ledger.

| NZ master comp | Proposed slug | Event | Date, venue | GS class | Registered / flown | Rounds | Flown rows / slots | Drawn group sizes | GS group scoring |
|---|---|---|---|---|---|---|---|---|---|
| 138 | `f5l-nz-soarchamps-2024` | eRES SoarChamps | 2024-10-18, Haumoana | F5L | 11 / 11 | 4 | 44 / 44 | 3-4 | 1000 points |
| 149 | `f5l-nz-nats-2025` | eRES NATs | 2025-01-02, Carterton | DurGeneral | 12 / 12 | 4 | 43 / 48 | 3-5 | none (raw points) |
| 158 | `f5l-nz-soarchamps-2025` | SoarChamps eRES | 2025-10-17, Haumoana | F5L | 17 / 14 | 4 | 56 / 68 | 5-6 | 1000 points |
| 169 | `f5l-nz-nats-2026` | F5L eRES Nats NZ | 2026-01-07, Hawkes Bay | F5L | 18 / 17 | 4 | 68 / 72 | 4-5 | none (raw points) |

## Why it matters

The corpus holds one eRES competition (`f5l-nz-nats-2024`, comp 128), so
`60-f5l.json` has one witness. The Organiser and Pilot (`docs/users.md`) need the
club's other eRES events to score as the club scored them, including the two scored on
raw points. For example, in comp 169 pilot 77 wins on 1396 raw points with pilot 75
on 1392; the parallel run shows what the F5L rulebook's scoring and 1000-point groups
do to a margin that close. Comp 158 is nearly as close on 1000-point groups: 4000
against 3997.

## Premises (rule 8)

Premises read from a fresh extract of `gliderscore/NZContests.mdb`, 2026-12-04
(re-verify, kanban rule 8):

- All four: one task per round, 300 s target, 1 point per second, landing scheme 11
  "F5J Enter Landing" (tape readings 55-100 award 5-50 points), no height or
  late-flight penalty setting. The same settings as comp 128.
- Every flown raw equals flight seconds (times packed mmss), less 1 per second above
  300, plus the scheme-11 award: no mismatch in any of the four. Flights over 300 s:
  8, 6, 8 and 6 rows (comps 138, 149, 158, 169); the longest is 5:12.
- Comps 138 and 158: every flown normalised cell equals raw over the group maximum
  times 1000, rounded half-up to a whole number (`GroupScoreOption` 1). Comps 149 and
  169: normalised equals raw (`GroupScoreOption` 0).
- No penalty, make-up or re-flight row, and no teams.
- No drop fires: `Drop1AtRound` is 6 on comps 138, 158 and 169 and 99 on comp 149,
  over 4 scored rounds. Every drawn round has flown rows.
- Unflown slots (`Updated='False'`): comp 149, five (pilot 104 in rounds 2-4, pilot
  134 in rounds 3-4); comp 158, twelve (pilots 94, 102 and 125 never fly); comp 169,
  four (pilot 125 never flies); comp 138, none.
- Comp 149 is classed `DurGeneral` in GliderScore but is named eRES and carries the
  same duration and landing settings.
- No GliderScore Overall Results CSV for these four was seen in
  `gliderscore/oracle-reports`, so each oracle is `proxy-gs-report` until one is
  exported.

Expected shape, to be measured and not assumed:

- Parity should need no new code: comp 128 covers the arithmetic and drop-free raw
  scoring (`GroupScoreOption` 0) is already replayed by the ALES Radian fixtures.
- The parallel run should differ as comp 128's did: `60-f5l` gives 2 points per second
  up to 390 s (`F5L 5.5.12.11.1`) and a 0-100 landing table (`F5L 5.5.12.11.2`), and
  declares the drop only from six rounds (`F5L 5.5.12.12`, so none fires here). It
  also normalises every group to 1000, which comps 149 and 169 never did. These are
  ledger cells, not a seed edit, and the readings go verbatim on `tape-nz-f3j-side`
  as for comp 128.
- Not yet run: whether the seed run prescribes every drawn group, including the
  groups of three in comps 138 and 149, and whether its minimum of 4 completed rounds
  for a valid phase is met in all four.

## Decisions

**Track:** tests-only — fixtures, registry and ledgers with no `src/` change. A scoring
defect or model gap found in triage stops the story and becomes a new full-track story.

These carry over the owner's decisions for comp 128 and the four NZ F3J competitions:

1. Source is the NZ master only; commit each comp's own rows, never the `.mdb`.
2. Each fixture's own class definition mirrors GliderScore, as `f5l-nz-nats-2024`'s
   does: flight seconds to 300 less 1 per second above, plus the scheme-11 lookup keyed
   by tape reading. Comps 138 and 158 normalise per group to 1000, half-up to whole
   numbers; comps 149 and 169 score raw points with no group scaling. The drop is as GS
   stores it and never fires. `minPerGroup` is the smallest drawn group (3, 3, 5, 4).
3. The parallel run declares `tape-nz-f3j-side` for `landingDistance` and submits the
   readings verbatim. No new tape and no seed edit.
4. Every difference from `60-f5l` is a named ledger cell with a rule ref (local
   variation: the club's eRES scoring against the F5L rulebook's).
5. Comp 149 is included although GliderScore classes it `DurGeneral`; its `why` and
   provenance say so.

## Test plan

- **Invariants:**
  1. Each oracle is reproduced byte for byte by `gs_report.py <fixture> --write`, and its
     round cells equal persisted `Scores.NormalisedScore` over rounds 1-4.
  2. Parity is exact: every raw, normalised and ranking cell equals GS, ledger size 0.
  3. No pilot drops a round on either side in any of the four.
  4. Comps 149 and 169 normalised cells equal raw cells in parity.
  5. Every landing reading is accepted verbatim on `tape-nz-f3j-side`; the seed awards
     the reading and GS the scheme-11 points for it.
  6. Unflown drawn slots score 0 and a never-flown pilot is still ranked.
  7. The seed run prescribes every drawn group with no draw, binding or capture refusal.
  8. Each parallel-run ledger is complete and minimal in strict mode.
- **Scenarios:** registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`,
  parity and parallel-run for each fixture, on both stores. No new feature file.

## Work items

- **WI-1** — Slice comps 138, 149, 158 and 169 into their fixture folders, cut as
  `f5l-nz-nats-2024` was.
- **WI-2** — Build each oracle, class definition and `provenance.json`.
- **WI-3** — Register each fixture and make parity exact.
- **WI-4** — Add each parallel run against `60-f5l` and triage its ledger.
- **WI-5** — `corpus.py regen`, `validate.py --registry`, the extract unit tests and the
  story gate on both stores.

## Acceptance criteria

- [x] Four new active fixtures, each passing parity on sqlite and postgres with an empty
      ledger.
- [x] Each replays against `60-f5l` with no refusal and every difference explained;
      counts and placings are in the completion note.
- [x] Comps 169 and 158 record how the seed run orders their two closest pilots.
- [x] `index.md` and `parallel-run-mapping.md` show the four fixtures (regenerated).
- [x] `gliderscore/NZContests.mdb` stays untracked; nothing under `docs/` or `src/` changes.

## Completion note (2026-12-05)

| Comp | Raw / normalised cells compared (each) | Parity ledger | Parallel run: entries / cells (raw + normalised + ranking) | Pilots who move | Draw warnings |
|---|---|---|---|---|---|
| 138 | 44 | none | 3 / 92 (44 + 36 + 12) | 4 | 0 |
| 149 | 48 | none | 3 / 107 (43 + 43 + 21) | 7 | 0 |
| 158 | 68 | none | 3 / 116 (56 + 48 + 12) | 4 | 0 |
| 169 | 72 | none | 3 / 166 (68 + 68 + 30) | 10 | 0 |

| Comp | GS top three (pilot, total) | Seed top three (pilot, total) |
|---|---|---|
| 138 | 77 4000, 75 3994, 82 3980 | 75 4000.00, 77 3991.40, 95 3977.15 |
| 149 | 102 1339, 75 1315, 96 1296 | 77 3984.31, 75 3915.11, 105 3899.99 |
| 158 | 77 4000, 123 3997, 80 3966 | 77 3997.14, 123 3977.24, 80 3961.50 |
| 169 | 77 1396, 75 1392, 82 1384 | 105 4000.00, 77 3994.27, 75 3985.61 |

Close pairs on the seed run:

- Comp 158, pilots 77 and 123 (closest pair): order kept, the gap grows from 3 to 19.90.
- Comp 169, pilots 77 and 75 (the top two): order kept at 2nd and 3rd behind 105, the
  gap grows from 4 to 8.66. The closest pair in that comp is 100 and 96 (GS 1165 and
  1163, 11th and 12th); the seed keeps their order (3412.28 and 3377.61, 12th and 13th).

Every ledger entry is local variation between the club's eRES scoring and the F5L
rulebook; no draw, binding or capture refusal. Comp 169 pilots 163 (Ted Bealing) and
166 (Ian Sheppard) are entered by hand (owner, Option A): the reader extracts them
blank.

Full gate passed: build, all tests, acceptance on both stores, format, inspections,
complexity and duplication. QA verify: three gaps in ledger and registry wording, all
fixed; the replay cases (60, SQLite) and corpus checks passed again afterwards.
Follow-ups in `kanban/tech-debt.md`: the extractor's pilot names, and the libraries the
inspection gate fails to load.

