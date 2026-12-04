# Story — Add a NZ Class R E-RES 2M seed class and parallel-run the eRES fixtures against it

**Raised:** 2026-12-05 (follow-up to the NZ eRES parallel runs against the FAI F5L seed)

## What

Author the NZMAA national class R, E-RES 2M (Provisional), as a seed class in
`tools/Soarscore.SeedData`, and parallel-run the `tests/GliderscoreFixtures/f5l-*`
fixtures against it, each with a landed ledger. The rule is `NZ.7.9` in
`docs/rules/nz/source-docs/nzmaa-s5-soaring-2024.md`:

- Flight: one launch, no relaunches; timed from leaving the hand to first touching the
  ground; one point per second to 300 s, one point deducted per second over
  (`NZ.7.9(f)(ii)`), whole seconds only (`(f)(iv)`).
- Landing: 50 points within 1 m, 5 less per further metre, 5 at 9-10 m, 0 beyond 10 m
  (`(h)(ii)`). No landing points if the model lands 30 s or more after the 5 minutes,
  or the pilot or helper touches it while landing (`(h)(iv)`). The general rule is
  wider: contact with any person before the model comes to rest forfeits the landing
  points (`NZ.4.10(d)`). The distance rounds up to the next full metre (`NZ.4.13(a)`).
- Zero flight: landing outside the contest field (`(h)(v)`), or launching more than
  30 s after the start signal (`(g)(ii)`). A flight is annulled if the model loses a
  part during launch or flight (`NZ.3.7(a)(ii)`).
- Slots: at least 4 pilots where possible (`(f)(iii)`), each normalised to 1000
  (`(f)(iv)`).
- Contest: minimum 4 rounds (`(f)(i)`); each pilot's lowest score is discarded at five
  or more rounds (`(f)(v)`).
- NDC format: 4 rounds, raw scores, no normalising; at most 350 a round and 1400 in
  total (`(j)`); the CD sets the round duration (`(j)(ii)`).

The motor-run and 100 m altitude-limiter clauses (`(g)(iv)`, `(g)(v)`) are equipment
rules with no stated scoring consequence.

## Why it matters

The Organiser and Pilot (`docs/users.md`) fly E-RES under this national rule, and no
seed class carries it. The corpus compares eRES competitions with `60-f5l.json`, which
scores 2 points per second to 390 s with a 0-100 landing table, so every flown score
differs and nothing shows Soarscore reproducing an eRES result from a rulebook class.

Example from `f5l-nz-nats-2024`: a flight of 4:55 with tape reading 94 is stored by
GliderScore as 340. Class R gives 295 + 45 (1-2 m) = 340. Recomputed on 2026-12-05 over
that fixture's 76 flown rows in rounds 1-6, Class R's time and metre rules give the
stored raw score on all 76. Its scheme-11 readings on the F3J-side tape
(`SeedTapeNzF3JSide.cs`) land in exactly the `(h)(ii)` metre bands.

## Before starting

### Premises to re-verify (kanban rule 8)

- Fixtures. Only `f5l-nz-nats-2024` is in the corpus at the time of writing. Story
  `f5l-nz-four-eres-comps-parity-parallel-run` (in progress on branch
  `f5l-nz-four-eres`) adds `f5l-nz-soarchamps-2024`, `f5l-nz-nats-2025`,
  `f5l-nz-soarchamps-2025` and `f5l-nz-nats-2026`. Start this story after it lands.
- Recomputed on 2026-12-05 from that story's uncommitted extracts: Class R's time and
  metre rules give the stored raw score on every flown row of all five fixtures (287
  rows, `f5l-nz-nats-2024` rounds 1-6). Nothing was replayed through Soarscore.
  Re-verify once the story has landed.

| Fixture | GliderScore group scoring | Scored rounds | `Drop1AtRound` | Predicted Class R pair |
|---|---|---|---|---|
| `f5l-nz-nats-2024` | 1000, whole numbers | 6 | 6 | Class R; one drop on both |
| `f5l-nz-soarchamps-2024` | 1000, whole numbers | 4 | 6 | Class R; no drop |
| `f5l-nz-soarchamps-2025` | 1000, whole numbers | 4 | 6 | Class R; no drop |
| `f5l-nz-nats-2025` | raw points | 4 | 99 | Class R NDC; no drop |
| `f5l-nz-nats-2026` | raw points | 4 | 6 | Class R NDC; no drop |

- Rule edition. The source text is the October 2024 Rev 3.0 edition.
  `f5l-nz-nats-2024` was flown in January 2024. Whether the edition then in force had
  the same Class R text has not been checked.
- `NZ.7.9` carries stale clause numbers: `(j)(iii)` cites "3.17.5 d" for normalising
  (read as `(f)(iv)`), and `(h)(ii)` cites "clause 2.4.5" for the 10 m tape (the table
  it prints matches `NZ.4.13`).
- Annulment (`NZ.3.7(a)(ii)`): `60-f5l.json` records a `lostPart` flag; no NZ seed
  header cites the clause. Settle how Class R records it at refinement.
- Expressibility looks within the existing model: the NZ ALES seeds already carry
  overrun deduction, recorded exception flags and a separate raw-scored NDC definition.
  A real model gap is raised with the owner, not worked round (NFR-1, NFR-2).

### Open questions for the owner

1. **May `docs/rules/nz/` get a Class R page?** It has none, and it is read-only to the
   software process (house rule 1). **A (recommended):** you approve a transcription of
   `NZ.7.9` as its own rules change, before the seed, so the seed is reviewed against a
   condensed page like Classes M, N and P. **B:** the seed cites the source text only.
   For example, a reviewer checking "4:55 within 2 m = 340" reads either the new page
   or raw clause `NZ.7.9` in the long source file.
2. **When does the drop start?** `NZ.7.9(f)(v)` says five rounds. The fixtures store 6,
   or 99 (never). **A (recommended):** the seed says five, as the rule does, and any
   difference is a ledger cell. **B:** the CD sets it. No current fixture tells them
   apart: on a five-round day, Class R would drop each pilot's worst round and a
   `Drop1AtRound` 6 event would count all five.
3. **Is the raw-points scoring the Class R NDC format?** `f5l-nz-nats-2025` and
   `f5l-nz-nats-2026` have four raw-scored rounds, which fits `NZ.7.9(j)`.
   **A (recommended):** author two definitions, Class R and Class R NDC, as Class M
   does, and pair those two fixtures with NDC. **B:** author Class R only and ledger
   the raw-against-1000 difference. In `f5l-nz-nats-2026` pilot 77 wins on 1396 raw
   with pilot 75 on 1392; under A that margin is compared as flown.
4. **Do group scores round?** `NZ.7.9(f)(iv)` states no rounding; GliderScore rounds to
   whole numbers. **A (recommended):** the seed keeps the exact figure, since the rule
   states no rounding, and differences are ledgered. **B:** round half-up to whole
   numbers as the club does. A 340 against a slot winner of 343 is 991.25 under A and
   991 under B.
5. **Do the F5L parallel runs stay?** **A (recommended):** keep them and add Class R as
   a second pair, because these fixtures are the only witnesses of `60-f5l.json`.
   **B:** replace them, losing that coverage.
6. **How does this sit with the earlier "local variation" ledger?** The owner decided
   in `kanban/completed/f5l-nz-nats-2024-parallel-run.md` (Decision 5) that the club's
   scoring is a local variation against F5L and is not added to the model. Story
   `f5l-nz-four-eres-comps-parity-parallel-run` carries the same reading to four more
   comps, and its working changes already name `NZ.7.9` in the comparison-page text
   (`.claude/skills/gs-ss-comparison/scripts/make_index.py`). `NZ.7.9` shows the scoring is the national Class R rule. **A (recommended):**
   let the in-progress story land as written; this story supersedes the "local
   variation, not in the model" reading, leaves the completed story unedited, and
   rewords the live ledger and registry text to say the F5L differences are Class R
   against F5L. **B:** fold Class R into the in-progress story, which grows it from
   fixtures only to new domain behaviour.
7. **What does Class R leave unsaid?** Recommended, following earlier NZ rulings, to be
   confirmed for this class: ties stand as equal places; the competition total floors
   at zero; a round score also floors at zero, as Classes M, N and P do by local
   practice; the 4-pilot slot minimum warns and never refuses (`f5l-nz-soarchamps-2024`
   has slots of 3); the re-flight scoring that `NZ.7.9(i)` does not state is left to a
   CD ruling.
8. **Does the 75 m zero reach Class R?** `NZ.4.13(c)` zeroes a flight that lands more
   than 75 m from the pilot's spot, and `NZ.7.9(h)(ii)` adopts the electric precision
   landing clause in the way Class M does. Class M NDC drops the 75 m zero by a local
   ruling (`kanban/deferred-decisions.md`). **A (recommended):** apply it as written in
   both Class R and Class R NDC, since no ruling names Class R. **B:** apply it in
   Class R only. A 4:40 flight landing 80 m out, inside the field, scores 0 where the
   rule applies, and 280 with no landing points where it does not.

### Dependencies and scope

- Likely track: **full** (a new class definition is new domain behaviour).
- Goes with the seed: the regenerated seed JSON, the definition count in
  `tools/Soarscore.SeedData/README.md`, the list of classes each landing tape composes
  with (`SeedTapeNzF3JSide.cs`, `SeedTapeNzAlesM10m.cs` headers) and the corpus
  registry's seed pairs.
- `docs/rules/nz/00-nz-general-rules.md` lists three modelled NZ classes. Whether it is
  updated falls under question 1.
- No new domain concept is expected, and no core change.
