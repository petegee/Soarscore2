# Story — Add four NZ F3J competitions in parity and parallel run

**Started:** 2026-12-04

**Raised:** 2026-12-04 (owner: add NZ master comps 85, 137, 122 and 164, chosen for
30, 70 and 75 point landings and one dropped round)

## What

Curate four F3J competitions from the NZ master as GliderScore fixtures, build each
oracle with `gs_report.py` (skill `gs-oracle-from-report`), replay each in parity
against its own class definition, and parallel-run each against
`tools/Soarscore.SeedData/json/50-f3j.json` with a landed ledger.

| NZ master comp | Slug | Event | Registered / flown | Rounds scored / drawn | Landings 30 / 70 / 75 |
|---|---|---|---|---|---|
| 85 | `f3j-nz-nats-2022` | 2022-01-03, Carterton | 9 / 8 | 6 / 9 | 1 / 1 / 3 |
| 137 | `f3j-nz-soarchamps-2024` | 2024-10-18, Haumoana | 12 / 11 | 4 / 8 | 1 / 2 / 2 |
| 122 | `f3j-nz-nats-2024` | 2024-01-01, Carterton | 11 / 11 | 7 / 10 | 1 / 1 / 0 |
| 164 | `f3j-nz-nats-2026` | 2026-01-04, Hawkes Bay | 7 / 7 | 10 / 10 | 0 / 0 / 1 |

## Why it matters

The corpus holds one NZ F3J competition (`f3j-nz-nats-2020`), with one 70, one 75 and
no 30 point landing. The Organiser and Pilot (`docs/users.md`) need landing awards in
the lower part of the table to score as the club scored them. For example, in comp 85
round 3 pilot 108 lands for 30 after 7:52.9 and scores 735.1 in the group. Comp 164
checks the dropped round: with it pilot 77 is 2nd on 8847.7 and pilot 80 3rd on
8800.0; without it pilot 80 (9650.8) would beat pilot 77 (9617.7).

## Premises (read from a fresh extract of `gliderscore/NZContests.mdb`, 2026-12-04)

- One task per round, 600 s target, landing scheme 3 "F3J Enter Points" (readings are
  the points: 30-90 in fives, 91-100 in ones, 0 off the tape).
- No penalty, make-up, re-flight or late-landing deduction row, and no flight over
  599 s, in any of the four.
- Every updated raw equals flight seconds plus landing points, rounded to 0.1 s on comp
  122's 29 hundredth-second rows. Corrected 2026-12-04: four stored raws differ from that
  exact decimal by a binary-arithmetic artefact (comp 137 R4 pilot 100,
  495.70000000000005; comp 164 R3 pilot 100, R4 pilot 100 and R9 pilot 100,
  476.79999999999995, 410.20000000000005 and 488.20000000000005).
- Every updated normalised cell equals raw over the group maximum times 1000, truncated
  to 0.1.
- `Drop1AtRound` is 8: only comp 164 reaches it.
- Unflown slots inside the scored window: 6 (comp 85), 5 (122), 6 (137), 0 (164).
- Two rows carry `LandingOver75m` and score 0 with no flight time: comp 122 R5 pilot
  83, and comp 164 R10 pilot 96 (the score that pilot drops).
- Groups are mostly 3-4 with some of 2, under the seed's SHOULD minimum of 6.
- The totals above are a recompute during selection, not the oracle.
- No GliderScore Overall Results CSV is held for any of the four, so each oracle is
  `proxy-gs-report` until one is exported.

## Decisions

**Track:** tests-only — fixtures, registry and ledgers with no `src/` change. A scoring
defect or model gap found in triage stops the story and becomes a new full-track story.

1. Source is the NZ master only; commit each comp's own rows, never the `.mdb`.
2. Each fixture's own class definition mirrors GliderScore (as `f3j-nz-nats-2020`'s
   does), with the landing lookup keyed by the scheme-3 reading.
3. The parallel run declares the existing `tape-nz-f3j-side` for `landingDistance` and
   submits the readings verbatim. No new tape and no seed edit.
4. Every difference from `50-f3j` is a named ledger cell with a rule ref; prediction is
   an empty ledger for all four (measure, do not assume). Corrected 2026-12-04: comps 137
   and 164 carry the four artefact raws above, ledgered `permanent` under the standing
   exact-decimal ruling (owner); nothing is rounded or tolerated to hide them.

## Test plan

- **Invariants:**
  1. Each oracle is reproduced byte for byte by `gs_report.py <fixture> --write`, and its
     round cells equal persisted `Scores.NormalisedScore` over the scored window.
  2. Parity is exact for each fixture apart from GliderScore's stored binary-artefact
     raws: comps 85 and 122 ledger 0; comp 137 one raw cell and comp 164 three, each
     `permanent`; normalised and ranking ledger 0 for all four.
  3. Every landing reading is accepted verbatim on `tape-nz-f3j-side` and awards the same
     points as scheme 3, including every 30, 70 and 75.
  4. Comp 122's hundredth-second times give the same raw on both sides.
  5. Comp 164 drops exactly one round per pilot; comps 85, 122 and 137 drop none.
  6. Unflown drawn rounds are in `excludedRounds` and compare no cell.
  7. Each parallel-run ledger is complete and minimal in strict mode.
- **Scenarios:** registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore`,
  parity and parallel-run for each fixture, on both stores. No new feature file.

## Work items

- **WI-1** — Slice comps 85, 137, 122 and 164 into their fixture folders, cut as
  `f3j-nz-nats-2020` was.
- **WI-2** — Build each oracle, class definition and `provenance.json`.
- **WI-3** — Register each fixture and make parity exact.
- **WI-4** — Add each parallel run against `50-f3j` and triage its ledger.
- **WI-5** — `corpus.py regen`, `validate.py --registry`, the extract unit tests and the
  story gate on both stores.

## Acceptance criteria

- [x] Four new active fixtures, each passing parity on sqlite and postgres with no
      difference but the four binary-artefact raws (invariant 2).
- [x] Each replays against `50-f3j` with no draw, binding or capture refusal, and every
      difference explained; counts and placings are in the completion note.
- [x] Comp 164's replay shows pilot 77 ahead of pilot 80 after the drop.
- [x] `index.md` and `parallel-run-mapping.md` show the four fixtures (regenerated).
- [x] `gliderscore/NZContests.mdb` stays untracked; nothing under `docs/` or `src/` changes.

## Completion note (2026-12-04)

| Comp | Rounds compared (cells) | Parity ledger | Parallel-run ledger | Draw warnings | Top three (pilot, total) | Landings (30/70/75) |
|---|---|---|---|---|---|---|
| 85 | R1-R6 of 9 (54) | none | none | 27 | 75 5996.6, 82 5990.0, 80 5967.3 | 38 (1/1/3) |
| 137 | R1-R4 of 8 (48) | 1 raw cell | 1 raw cell | 24 | 77 4000.0, 75 3991.9, 82 3977.3 | 35 (1/2/2) |
| 122 | R1-R7 of 10 (77) | none | none | 30 | 75 6988.7, 86 6977.1, 105 6964.1 | 69 (1/1/0) |
| 164 | R1-R10 (70) | 3 raw cells | 3 raw cells | 20 | 75 8974.7, 77 8847.7, 80 8800.0 | 66 (0/0/1) |

Every ledger cell is a GliderScore binary-artefact raw; normalised and ranking
differences are zero. The draw warnings are for groups under the seed's SHOULD minimum
of 6. No draw, binding or capture refusal. Full gate passed on both stores (2779 tests,
516 scenarios per store); QA verify found no coverage defect.
