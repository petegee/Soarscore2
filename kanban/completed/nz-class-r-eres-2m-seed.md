# Story — Add the NZ Class R E-RES 2M seed classes and parallel-run the eRES fixtures against them

**Raised:** 2026-12-05 (follow-up to the NZ eRES parallel runs against the FAI F5L seed)

**Started:** 2026-12-05

**Red commit:** ba8b8427

## What

Author the NZMAA national class R, E-RES 2M (Provisional), as two seed classes in
`tools/Soarscore.SeedData`: Class R and its National Decentralised Competition (NDC)
format. Parallel-run the five `tests/GliderscoreFixtures/eres-nz-*` fixtures against them,
in place of their runs against the FAI F5L seed. The rule is `NZ.7.9` in
`docs/rules/nz/source-docs/nzmaa-s5-soaring-2024.md`.

## Why it matters

The Organiser and Pilot (`docs/users.md`) fly E-RES under this national rule, and no
seed class carries it. The corpus compares eRES competitions with `60-f5l.json`, which
scores 2 points per second to 390 s with a 0-100 landing table, so every flown score
differs and nothing shows Soarscore reproducing an eRES result from a rulebook class.

Example from `eres-nz-nats-2024`: a flight of 4:55 with tape reading 94 is stored by
GliderScore as 340. Class R gives 295 + 45 (1-2 m) = 340.

## Decisions (owner, 2026-12-05)

**Track:** full — two new class definitions are new domain behaviour.

1. **Rules page first.** `NZ.7.9` is transcribed to
   `docs/rules/nz/class-r-eres-2m.md`, and `docs/rules/nz/00-nz-general-rules.md` is
   brought up to date for Class R and for the already-modelled Class H (§1 intro and
   table, the §3 passages naming who uses the electric landing table and 75 m zero,
   and §6), as its own commit before the seed.
2. **Two definitions**, Class R and Class R NDC, as Class M has. The scoring of these
   competitions is the national class, not a local variation against F5L. This
   replaces that reading in Decision 5 of
   `kanban/completed/f5l-nz-nats-2024-parallel-run.md` and Decision 4 of
   `kanban/completed/f5l-nz-four-eres-comps-parity-parallel-run.md`.
3. **The F5L parallel runs are removed**, accepting that no fixture then witnesses
   `60-f5l.json`. Pairing: `eres-nz-nats-2024`, `eres-nz-soarchamps-2024` and
   `eres-nz-soarchamps-2025` with Class R; `eres-nz-nats-2025` and `eres-nz-nats-2026`
   with Class R NDC. Parity runs do not change.
4. **The 75 m zero applies to both definitions** (`NZ.4.13(c)`, reached through
   `NZ.7.9(h)(ii)`). The Class M NDC ruling does not extend to Class R.
5. **Drop** each pilot's lowest round from five rounds (`NZ.7.9(f)(v)`).
6. **Group scores are not rounded**; `NZ.7.9(f)(iv)` states no rounding. GliderScore's
   whole numbers are ledger differences.
7. **Ties** stand as equal places. A round score and the competition total floor at
   zero.
8. **A group under 4 pilots warns and never refuses** (`NZ.7.9(f)(iii)` "where
   possible"), through the existing SHOULD-level minimum.
9. **Re-flight scoring is a CD ruling**; `NZ.7.9(i)` states the entitlement only.
10. **Contact with any person before the model comes to rest forfeits the landing
    points** (`NZ.4.10(d)`, wider than `NZ.7.9(h)(iv)`'s pilot or helper).

## The class, from the rule

Both definitions:

- One flight per round, no relaunch, timed from leaving the hand to first touching the
  ground (`NZ.7.9(f)(ii)`). Whole seconds (`(f)(iv)`), truncated as the other electric
  seeds do; the rule names no rounding direction.
- One point per second to 300 s, one point deducted per second over (`(f)(ii)`).
- Landing, distance rounded up to the next full metre (`NZ.4.13(a)`): 50 within 1 m,
  5 less per further metre, 5 at 9-10 m, 0 beyond 10 m (`(h)(ii)`).
- No landing points if the flight is 330 s or longer (`(h)(iv)`), or a person touches
  the model before it comes to rest.
- Zero for the flight: landing outside the contest field (`(h)(v)`), launching more
  than 30 s after the start signal (`(g)(ii)`), a part lost during launch or flight
  (`NZ.3.7(a)(ii)`, annulment), or coming to rest more than 75 m from the spot.
- The motor-run and 100 m altitude-limiter clauses (`(g)(iv)`, `(g)(v)`) are
  equipment rules with no stated scoring consequence.

Class R: groups of at least 4, each normalised to 1000; minimum 4 rounds
(`(f)(i)`); one drop from five rounds.

Class R NDC (`NZ.7.9(j)`): 4 rounds, raw scores, no groups, no normalising, no drop;
at most 350 a round and 1400 in total. The CD sets the round duration (`(j)(ii)`),
which no scoring stage reads, as Class H's contest time does.

## Seed names

`NZ.7.9` calls a group a "slot"; this story uses the glossary's **group**.

| | Class R | Class R NDC |
|---|---|---|
| Emitted file | `88-nz-r-eres2m` | `89-nz-r-ndc` |
| C# class (`.Definition`) | `SeedNzREres2M` | `SeedNzRNdc` |
| Metrics | `flightTime`, `landingDistance`, `touchedByPerson` (absent: false), `landedWithin75m` (absent: true) | the same |
| Penalties | `launchOutsideBuzzerWindow`, `landedOutsideFieldBounds` (zero the round); `lostPart` (zeroes the flight) | the same |
| Parameters | `minNewGroup` | `minNewGroup`, `roundDuration` |

The group minimum of 4 is a literal, not a parameter. `roundDuration` is the name the
replay harness already binds.

## Before starting

### Premises (rule 8; checked 2026-12-05)

- The five fixtures are in the corpus. Each has one parallel run, against `60-f5l`,
  and these are that seed's only witnesses.
- Class R's time and metre rules give the stored GliderScore raw score on all 287
  flown rows of the five fixtures (`eres-nz-nats-2024` counted over rounds 1-6), reading scheme-11 values through the
  F3J-side tape's bands. Nothing was replayed through Soarscore.
- No flown row reaches 330 s (longest 5:12) or carries `LandingOver75m`.

| Fixture | GliderScore group scoring | Scored rounds | `Drop1AtRound` | Pair | Expected differences |
|---|---|---|---|---|---|
| `eres-nz-nats-2024` | 1000, whole numbers | 6 | 6 | Class R | rounding only; one drop on both |
| `eres-nz-soarchamps-2024` | 1000, whole numbers | 4 | 6 | Class R | rounding only; short-group warnings |
| `eres-nz-soarchamps-2025` | 1000, whole numbers | 4 | 6 | Class R | rounding only |
| `eres-nz-nats-2025` | raw points | 4 | 99 | Class R NDC | none |
| `eres-nz-nats-2026` | raw points | 4 | 6 | Class R NDC | none |

The last column is a prediction to be measured. Ranking differences, including how
ties place, are not predicted.

### To confirm at start

- No landed parallel run prescribes more than one group per round against a class with
  no group rule. Reading the code, it needs no change; show it for the two NDC pairs. A harness change under `tests/` is in scope;
  a change under `src/` stops the story for the owner (NFR-1, NFR-2).
- The source text is the October 2024 Rev 3.0 edition. `eres-nz-nats-2024` was flown in
  January 2024 and the Class R text then in force has not been checked. Its ledger
  states which edition it is compared with.
- `NZ.7.9` carries stale clause numbers: `(j)(iii)` cites "3.17.5 d" for normalising
  (read as `(f)(iv)`), `(j)(iv)-(v)` cite "3.17.9", and `(h)(ii)` cites "clause 2.4.5"
  for the 10 m tape (its table matches `NZ.4.13`). The rules page notes them.

## Test plan

- **Invariants:**
  1. For whole seconds *t*, flight points are *t* up to 300 and 600 − *t* above; the
     raw round score is never below 0 or above 350, in both definitions.
  2. Landing points are one of 0, 5, … 50. For distances above 0 they never rise as
     distance grows, are read at the distance rounded up to the next metre, and are 0
     beyond 10 m. Exactly 0 m scores 0 (the paper "beyond the tape" convention).
  3. A flight of 330 s or more, or a model touched by a person before rest, earns no
     landing points and keeps its flight points.
  4. A flight landing outside the field, launched late, losing a part, or at rest
     beyond 75 m scores 0, in both definitions.
  5. In Class R, when a group's best raw score is above 0, each valid pilot scores
     1000 × own ÷ best, computed in that order, with no rounding. An all-zero group and
     a pilot with no valid result score 0.
  6. In Class R no round is dropped below five completed rounds, and exactly one of
     each pilot's lowest is dropped at five or more.
  7. A Class R NDC total is the sum of the four round raw scores, whoever else flew;
     four perfect rounds total 1400.
  8. No competition total is negative. Equal totals share a place, the next total's
     place counts everyone above it, and no tie-break is pending.
  9. A Class R group of 2 or 3 pilots is prescribed with one warning per short group;
     a group of 1 is refused, as for every class.
  10. Every reading of the F3J-side tape and the ALES 10 m tape composes with both
      definitions' landing tables.
  11. In every parallel run no raw cell differs from GliderScore, and each ledger is
      complete and minimal in strict mode.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/`):
  - `ScoringACompetition.feature` — "An E-RES flight of 4:55 landing within 2 metres
    scores 340"; "An E-RES flight of 5:30 loses its overrun and its landing points";
    "An E-RES model at rest 80 metres from the spot scores zero"; "A fifth E-RES round
    drops each pilot's lowest score"; "An E-RES NDC total is the raw sum of four
    rounds".
  - `PrescribingADraw.feature` — "An E-RES group of three pilots is drawn with a
    warning".
  - Registry cases run by `GliderscoreReplayTests.Replay_matches_GliderScore` for the
    five new parallel runs. All on both stores.

## Work items

- **WI-1** — Rules page and the general-rules updates (Decision 1), committed alone,
  before any seed work. The Class H line in `kanban/tech-debt.md` is deleted with it.
- **WI-2** — The two seed definitions (see Seed names) and their regenerated JSON, with
  everything that pins today's corpus:
  - `Corpus.cs` entries, `ExpectedCount` 19 to 21 and its header comment;
    `tools/Soarscore.SeedData/README.md`.
  - The tape composes-with comments in `SeedTapeNzF3JSide.cs`,
    `SeedTapeNzAlesM10m.cs`, `SeedTapeNzF3BSide.cs` and `SeedTapeMeasure.cs`.
  - The count of 19 in `NzF3KGliderscoreSeedPropertyTests.cs` (and its test name),
    `TapeLandingScaleProofTests.cs`, `ScoringCorpusPropertyTests.cs` and
    `SeedingTheClassCatalogueSteps.cs`; two new hashes in `DurationFlagHashTests.cs`.
  - `build/check-duplication.sh` stays green; the landing table repeats other seeds'.
- **WI-3** — Tests for invariants 1-10 and the scenarios. The existing F3J-side
  composition sweep covers that half of invariant 10; the ALES 10 m half is new.
- **WI-4** — Replace each fixture's `60-f5l` parallel run with its Class R or NDC run:
  delete the `parallel-run/60-f5l.json` ledgers; add the new ledgers, registry modes,
  seed pairing and notes; rewrite the `landingInstrument.basisRef` text. Triage every
  difference with a rule ref.
- **WI-5** — Follow through: registry `seeds[]` entries for the two new files and
  `60-f5l.json` marked uncovered with its reason; the F5L lines in the corpus index
  templates; the eRES notes in `.claude/skills/gs-ss-comparison/scripts/make_index.py`;
  `kanban/deferred-decisions.md` entries that `60-f5l` has no corpus witness by choice
  and that Class R's zero floor extends the NZ ALES local practice (Decision 7).
- **WI-6** — `corpus.py regen`, `validate.py --registry`, the extract unit tests and
  the story gate on both stores.

## Acceptance criteria

- [x] `docs/rules/nz/class-r-eres-2m.md` exists in its own commit ahead of the seed;
      nothing else under `docs/` changes beyond the Decision 1 updates to
      `00-nz-general-rules.md`.
- [x] The class catalogue serves Class R and Class R NDC, and the seed drift guard
      passes.
- [x] The invariants and scenarios pass on sqlite and postgres.
- [x] Each of the five fixtures passes parity unchanged and replays against its Class R
      pair with no refusal, no differing raw cell and every difference explained;
      counts, warnings and placings are in the completion note.
- [x] The completion note records how the NDC run places pilots 77 and 75 of comp 169
      (GliderScore 1396 and 1392).
- [x] No fixture carries a `60-f5l` parallel run; `index.md` and
      `parallel-run-mapping.md` (regenerated) show `60-f5l` as uncovered and why.
- [x] No change under `src/`.

## Audit note (2026-12-05)

Corrected after the plan audit, with the owner's approval: seed names fixed up front,
two premises reworded, missed corpus pins added to the work items, "slot" replaced by
"group", invariants 1, 2, 5, 8 and 9 made precise, and Class H added to the
general-rules update.

## Scope change (owner, 2026-12-05)

The five fixtures are renamed from `f5l-nz-*` to `eres-nz-*`, so that reports name the
class flown. `GSCompClass` and the other GliderScore source data stay as extracted.
Earlier completed stories cite them under the old names.

## Completion note (2026-12-05)

Strict-mode parallel runs. "Cells" counts the raw, and again the normalised, cells
compared; no raw cell differs in any run, and no placing moves.

| Fixture | Class | Cells (each) | Normalised differences (largest) | Ledger entries | Warnings | Top three, both sides (GliderScore totals) |
|---|---|---|---|---|---|---|
| `eres-nz-nats-2024` | R | 90 | 52 (0.469) | 1 | 0 | 75 5000, 105 4901, 80 4785 |
| `eres-nz-soarchamps-2024` | R | 44 | 30 (0.473) | 1 | 4 | 77 4000, 75 3994, 82 3980 |
| `eres-nz-soarchamps-2025` | R | 68 | 43 (0.493) | 1 | 0 | 77 4000, 123 3997, 80 3966 |
| `eres-nz-nats-2025` | R NDC | 48 | none | 0 | 0 | 102 1339, 75 1315, 96 1296 |
| `eres-nz-nats-2026` | R NDC | 72 | none | 0 | 0 | 77 1396, 75 1392, 82 1384 |

- Every Class R difference is GliderScore's rounding to whole numbers
  (`NZ.7.9(f)(iv)` states none). Class R totals therefore differ from the figures above
  by fractions of a point; the places do not.
- Comp 169: the NDC run places pilot 77 first on 1396 and pilot 75 second on 1392.
- The four warnings are the groups of 3 in `eres-nz-soarchamps-2024`.
- No fixture witnesses the 330 s landing forfeit, the 75 m zero or any infraction;
  property tests and scenarios cover them.
- The duplication baseline rose (`SeedNzMAles200.cs`, `SeedNzMNdc.cs`, `SeedX5j.cs`
  2 to 3, plus the new seed files) because each class writes out its own `NZ.4.13`
  landing table. The line counts of `Corpus.cs` and four tape files rose by the new
  entries and composes-with comments.
- Owner changes during the story: fixtures renamed to `eres-nz-*`, and the eRES
  summary text removed from the comparison index page.
- With a whole field of 2 or 3, the existing "field too small" warning accompanies the
  group warning.

Full gate passed: build, all tests on PostgreSQL (2822; the first run hit the known
Marten race in five draw scenarios, the re-run was clean), acceptance on SQLite (542),
format, inspections, complexity, duplication and the test lock. Code review: three
comment and path findings, all fixed; acceptance waited only on this note. QA verify:
clean. Follow-ups are in `kanban/tech-debt.md`.
