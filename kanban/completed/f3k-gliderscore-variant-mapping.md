# Story — Add an NZ F3K seed class carrying GliderScore's F3K task table

**Started:** 2026-11-19
**Red commit:** 32b50d3d
**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types; the NZ master holds many F3K events)
**Re-refined:** 2026-11-18 (owner direction, below; parked 2026-11-16 in
`blocked/`, moved back to `backlog/` 2026-11-18)

## What

Add one new seed Competition Class, `85e-nz-f3k-gliderscore`, copied from the
FAI F3K seed (`tools/Soarscore.SeedData/SeedF3K.cs` → `json/10-f3k.json`) and
extended with the F3K tasks that the FAI seed lacks and that GliderScore's own
task table defines. It is a class of **NZ club practice as GliderScore
implements it**, not a rulebook class. Its catalogue is GliderScore's task
codes (`A(1)`, `A(2)`, `B(1)`, …), each task's arithmetic copied from the
matching FAI F3K task, so a GliderScore F3K schedule can be drawn against it
without any code translation. The three F3K fixtures the corpus already holds
then have a seed they can pair with (the pairing itself is the follow-on story
`kanban/in-progress/f3k-gliderscore-fixture-pairing.md`).

## Why it matters

F3K is the most-flown class in the NZ master (33 competitions with a task
schedule, 25 with scored rows). The **Organiser** and **Pilot**
(`docs/users.md`) run these events with GliderScore's codes (`A(2)`, `B(1)`,
`C(1)` …). Every F3K fixture is refused today at gate G1
(`prescribeDraw.taskNotInCatalogue`) because no seed carries those codes, so no
GliderScore F3K round has ever been parallel-run. Until a seed carries them we
cannot tell whether a score difference is a Soarscore defect.

Worked example: in `f3k-june-2020` round 1 is `B(1)` and round 7 is `A(2)`.
`10-f3k.json` has tasks "B" and "A" but not `B(1)` or `A(2)`, so the draw
refuses before a single flight is scored. With this class both are tasks, and
`A(2)` is FAI Task A (last flight counts, 300 s cap) with a 7-minute window.

## Decisions (owner, 2026-11-18)

**Track:** full — it adds scoring task definitions (new task catalogue with
its arithmetic locked to GliderScore's), so it is test-first: red tests locked
before the seed is written.

1. **Build a new NZ F3K seed class from the FAI F3K seed (owner direction,
   2026-11-18).** It adds the tasks the FAI seed lacks, derived from the
   GliderScore VB source. This **replaces** the earlier owner questions 1–3
   (where the mapping lives, whether to widen the seed, whether to supersede
   gs_08) and **reverses** the earlier Appendix A.5 recommendation, which set
   aside a shared "GliderScore F3K" class. That recommendation was written
   from fixture shape alone and without the source; it no longer stands.
2. **Label: GliderScore / NZ club practice, not a rulebook.** The NZMAA
   rulebook covers only the NDC tasks B, D, G, H
   (`NZ.2.2` / `NZ.2.3`, already `85b-nz-f3k-ndc`); nothing under `docs/rules/nz/`
   defines `A(2)`, `C(1)`, `E(2)`, `L(1)` or the other variants. The class
   `Version` says so (see WI-1). `docs/rules/` is not edited.
3. **Class codes are GliderScore's task codes, literally** (owner confirmed,
   2026-11-18; the alternative, FAI letters plus per-round settings, was
   declined: it would need a code-to-letter table in the harness, and this class's
   `D` and `E` then still could not share names with the FAI `D` and `E`). No parameters are
   needed for the mapped tasks: each variant's working time, cap and launch
   count is a literal on its own task, copied from the FAI task it equals.
4. **The ladder `D` is in this class** (owner, 2026-11-19; supersedes the
   2026-11-18 decision to leave it out). The ladder flight selection landed in
   `kanban/completed/gliderscore-ladder-flight-selection.md` (`LadderFlights
   { StartTarget, Step, Count }`), and that story hands the class entry to this
   one. `D` is `LadderFlights { StartTarget = 30, Step = 15, Count = 7 }` with a
   600 s window (4 of the 25 scored comps use it). Rounds naming `X` or `O`
   still refuse at gate G1.
5. **`U10` and `U15` are left out** (owner, 2026-11-18); recorded as a settled
   non-decision in `kanban/deferred-decisions.md`.

## Corrections after the start audit (kanban rule 8, 2026-11-19)

- **Ladder `D` is in** (Decision 4, owner 2026-11-19); the table row, invariants,
  scenarios and fixture table below follow.
- The refusal route is `/draw-phase`, so the error is `drawPhase.taskNotInCatalogue`.
- Two pinned counts were missing from WI-2 (`TapeCatalogueTests.cs`,
  `CatalogueDrawPropertyTests.cs`); invariants 1, 2 and 4 now state their input
  ranges; the class is `SeedNzF3KGliderscore`.
- Text below that says the ladder is "held back" or "left out" is superseded by
  Decision 4.

## Corrections to the earlier text (kanban rule 8, 2026-11-18)

- **"The GliderScore source tree is no longer on disk" — wrong.** It is at
  `gliderscore/GliderScore_Master/` (desktop application) and
  `gliderscore/App_Code/` (web side). The F3K task table is
  `GlobalFunctions_MOD.vb` `Create_dtF3KTaskList` (lines ~4975–5300); the
  desktop scoring is `Scoring_MOD.vb` `CalcRawScoreF3K` (:1467–~1890); entry
  validation is `Scoring.vb` (:1718–~2000); the web side is `ShowScores.vb`
  `CalcRawScoreF3K` (:1144–1400). Every claim below cites those.
- **"`A(2)` is a GS task version, not a spelling of seed task A; only `K`
  coincides with the seed" — wrong.** The task table and arithmetic show that
  almost every GliderScore code is an FAI F3K task with FAI parameter values
  (`A(2)` = FAI A with a 7-minute window). The earlier comparison was by fixture
  shape: the fixtures define GS codes as loose "positional sum" tasks with no
  working window, which is a *replay convenience* and says nothing about what
  the GS code means.
- **"`gs_08` rests on a plain-letter hunt" stays refuted** (its own finding 1
  already records that every F3K comp uses variant codes). `gs_08` is left
  untouched (it hunts an external FAI-conformant comp; this story does not
  supersede it).
- **Counts re-extracted 2026-11-18** from `gliderscore/NZContests.mdb`
  (scratch extraction, tolerant mode; the `.mdb` is gitignored and never
  committed): 33 comps have `F3KTaskByRound` rows; 25 have any scored row
  (`RawScore > 0`; the earlier "26" used a looser definition). Comps with
  scored rows using each code: `A(1)` 1, `A(2)` 23, `B(1)` 17, `B(2)` 9,
  `C(1)` 18, `D` 4, `D(1)` 15, `E` 4, `E(1)` 6, `F` 18, `G` 16, `H` 20, `I` 19,
  `J` 17, `K` 16, `L` 7, `M` 6, `N` 3, `X` 1. **Never used in any NZ-master
  schedule: `C(2)`, `C(3)`, `E(2)`, `L(1)`, `U10`, `U15`** (`C(3)` appears only
  in `f3k-sample-comp`, an example-comps export). Re-extract before relying on
  these numbers.
- Confirmed unchanged: seed `10-f3k.json` Preliminary catalogue is A–L and N
  (Flyoff adds M); all three F3K fixtures are `refused` at G1
  (`tests/GliderscoreFixtures/parallel-run-mapping.md`).

## Per-code verdict (from the VB source)

Source for every row: `GlobalFunctions_MOD.vb` task table (name, max scores,
working time) and `Scoring_MOD.vb` `CalcRawScoreF3K` (arithmetic). "FAI" means
the task of that letter in `SeedF3K.cs` (`docs/rules/f3k.md` § Task catalogue,
`F3K.11.x`). A verdict is one of: **maps** (an existing seed task, parameters
fixed as literals), **needs new definition** (arithmetic exists in the
vocabulary, but no seed task carries it), **left out** (needs a concept
the glossary lacks, or a rule the model does not hold), **not a task**.

| GS code | What GS says | Verdict | New class task |
|---|---|---|---|
| `A(1)` | Last flight, 300 s max, window 600 s | maps — FAI A, window 600 | `A(1)` |
| `A(2)` | Last flight, 300 s max, window 420 s | maps — FAI A, window 420 | `A(2)` |
| `B(1)` | Last 2, 240 s max, window 600 s | maps — FAI B, maxFlight 240, window 600 | `B(1)` |
| `B(2)` | Last 2, 180 s max, window 420 s | maps — FAI B, maxFlight 180, window 420 | `B(2)` |
| `C(1)` `C(2)` `C(3)` | All up, 180 s max, 3 / 4 / 5 flights | maps — FAI C, launches 3 / 4 / 5 | `C(1)` `C(2)` `C(3)` |
| `D` | Ladder (Not FAI): first target 30 s, +15 s on each target reached, unlimited flights in 10 min, up to 7 scores | needs new definition (Decision 4) — `LadderFlights { StartTarget = 30, Step = 15, Count = 7 }`, window 600; not an FAI task, so no FAI equivalence | `D` |
| `D(1)` | Two flights, 300 s each, 10 min | maps — FAI D | `D(1)` |
| `E` | Poker (Not FAI): up to 5 flights count, pilot chooses targets, 10 min | needs new definition — FAI E with `bestN 5` (FAI E is `bestN 3`); no new concept | `E` |
| `E(1)` | Poker, up to 3 flights, 10 min | maps — FAI E, window 600 | `E(1)` |
| `E(2)` | Poker, up to 3 flights, 15 min | maps — FAI E, window 900 | `E(2)` |
| `F` `G` `H` `I` `J` `K` | same shape as the seed letters | maps — FAI F, G, H, I, J, K | `F` `G` `H` `I` `J` `K` |
| `L` | One flight, max 9:59, 10 min | maps — FAI L, maxFlight 599, window 600 | `L` |
| `L(1)` | One flight, max 6:59, 7 min | maps — FAI L, maxFlight 419, window 420 | `L(1)` |
| `M` | Huge Ladder: 3 / 5 / 7 min in order, 15 min | maps — the seed's `M`, which the FAI seed defines only in its Flyoff phase; here it is a Preliminary task | `M` |
| `N` | Best flight, unlimited flights in 10 min (cap 599) | maps — FAI N | `N` |
| `U10`, `U15` | "User task": all times count, window 10 / 15 min, up to 7 scores | **left out** (Decision 5) — no NZ-master use; "user-defined" is not a task the class model has | none (left out) |
| `X` | "Select a task for this round" placeholder, scores nothing | **not a task** — a round with no task chosen; handled by the pairing story, never a catalogue entry | none |
| `O` | scored as "all count" in `CalcRawScoreF3K` but absent from the task table | not mapped — legacy code, not offered by the UI; no NZ-master use | none |

Why the verdict "maps" holds, code by code, from `CalcRawScoreF3K`:
`A(n)` takes slot 1 capped 300; `B(n)` sums two slots each capped 240/180;
`C(n)` sums the first n slots each capped 180; `D(1)` sums two capped 300;
`E(1)`/`E(2)` sum three entered values (the credited targets); `F`/`G`/`I`/`J`
sum 3/5/3/3 slots capped 180/120/200/180; `H` sorts four slots and clamps to
240/180/120/60 from the longest down; `K` clamps five slots to
60/90/120/150/180 in slot order; `L`/`L(1)`/`N` take one slot capped 599/419/599;
`M` clamps three slots to 180/300/420. These are the same numbers the FAI seed
tasks carry (`F3K.11.1`–`11.14`).

### Arithmetic differences to ledger or know (GS source vs seed task)

All are known, none is a defect of the seed. Each is either already recorded
in `kanban/completed/resolve-gliderscore-scoring-arithmetic.md` or new here.

1. **Over-cap flight.** Desktop `CalcRawScoreF3K` gives the whole round 0 when
   a flight exceeds its per-flight cap (`A(1)`…`C(3)`, `D(1)`, `F`, `G`, `I`,
   `J`, `K`, `M`), and entry validation (`Scoring.vb` :1760+) refuses to accept
   it at all. The web side (`ShowScores.vb` :1144+) clamps instead, as the seed
   does. Recorded GS data cannot contain such a row, so no fixture cell is
   affected; an over-cap flight in Soarscore is clamped.
2. **2024 window cut (1 s per flight).** Desktop `CalcRawScoreF3K` zeroes a
   round whose flight-time sum exceeds window minus the count of non-zero
   slots, for `D(1)`, `E(1)`, `E(2)`, `F`, `G`, `H`, `I`, `J`, `K`, `L`, `L(1)`,
   `M`, `N`, `U10`, `U15` (not for `A(n)`, `B(n)`, `C(n)`, `D`, or the old `E`,
   which uses a flat 600 s). Soarscore never changes a score for this: the
   existing warn-through check (`src/Soarscore.Domain/Scoring/WindowPlausibility.cs`)
   warns on a Fixed-window task with two or more selected flights. Difference:
   GS zeroes, Soarscore warns; GS counts non-zero slots across all seven, Soarscore
   counts selected flights. (This is the "applies to some codes" finding; the
   entry-validation list in `Scoring.vb` differs slightly from the
   recalculation list, for instance old `E`, and the scoring list above is the
   one that decides a stored score.)
3. **Positional slots versus rule selection.** GS scores the first N slots the
   scorer entered ("last flight", "3 longest" are the scorer's choice of what
   goes in the slots). The seed selects from all captured flights (last, last
   N, best N). Same score when the scorer entered what the rule selects; they
   differ if more than N flights were entered (GS reads only the first N slots).
   Replay capture (`ReplayDriver.F3KSlotMap`) already encodes the slot layout.
4. **Poker target.** GS stores only the credited target as a slot value; the
   seed's `E` scores `targetTime` when `flightTime >= targetTime`. A replay must
   capture `targetTime` and `flightTime` from the one GS slot value. That is a
   capture-side detail for the pairing story, not a seed difference.
5. **Web side misses codes.** `ShowScores.vb` `CalcRawScoreF3K` has no case for
   `L(1)` or `N`, so GS's published web results score them 0. The desktop
   `Scoring_MOD.vb` (which stored `RawScore` in the database, the fixtures'
   oracle) handles both. Note for any web-page-sourced fixture, not a seed matter.
6. **Normalisation and drops are per-comp configuration in GS.** GS normalises
   per group to 1000 (as the seed does) but rounds to the comp's chosen decimals
   (0–3), and its F3K drop and tie-break rules are configurable (five drop slots,
   a five-rung "highest dropper" chain) where the seed carries the FAI rules
   (round to 0.1, one drop from six rounds, best-dropped-score then fly-off).
   The fixtures already carry their own rounding and drops; the difference
   surfaces as divergences in the pairing story, not here.
7. **Landing-distance and deduction slots count as flight times** in GS's
   all-count paths (`D` ladder, `U10`, `U15`; `ScrArr(5)`, `ScrArr(6)`). Only
   matters for `U10` and `U15` (left out, Decision 5) and the `D` ladder, where
   the quirk is not copied (ladder story Decision 3): the pairing story ledgers
   any `D` score that used slots 6–7.
8. **Existing fixtures' `D` encoding.** The fixtures define the ladder `D` as
   `exactlyN` 7 in order, targets 30…120 (clamping). That equals GS `D` only
   when every entered flight reaches its rung; GS retries the same rung after a
   miss (`D`: target advances only on `ScrArr(x) >= TgtTime`). Not a seed
   difference; the pairing story drops the fixtures' fixed-target `D` in favour
   of `85e`'s ladder `D`.

## Post-red test edits (owner-approved unlock, 2026-11-19)

After the red commit the tests were edited only to add checks or satisfy the
inspection gate, never to weaken one: class renamed and a `char` overload
(inspection findings); a data-driven pin of every code's window and launch
limit (review gap); `E(1)` and `L` rows in the repeating-task scenario and a
`U10` refusal (acceptance gap).

## Test plan

- **Invariants** (CsCheck properties, one per line):
  1. **Equivalence with the FAI seed.** For every mapped task (`A(1)`,
     `A(2)`, `B(1)`, `B(2)`, `C(1..3)`, `D(1)`, `E(1)`, `E(2)`, `F`–`K`, `L`,
     `L(1)`, `M`, `N`), for any generated flight list, the task's score equals
     the score of the matching FAI task in `SeedF3K` bound to the stated
     parameters (e.g. `B(2)` ≡ FAI `B` with maxFlight 180, window 420; `C(3)`
     ≡ FAI `C` with launches 5). Flight lists are generated within the
     smaller launch limit of any pair (`C(n)`: at most 3 flights).
  2. **Agreement with the GliderScore arithmetic.** For every catalogue task
     (including `D` and `E`), generate one captured flight per GliderScore
     slot, with exactly that code's slot count (GliderScore reads the first N
     slots; the engine selects from all flights). Slot values stay within the
     code's caps, and their total stays at or below the window minus the count
     of non-zero slots for the codes where GliderScore applies that cut. For
     poker codes, capture `targetTime = flightTime =` the slot value. The
     engine's score equals a reference transliterated from `CalcRawScoreF3K`
     (`Scoring_MOD.vb`), e.g. `H` sorts then clamps 240/180/120/60, `K` clamps
     by slot, `L(1)` caps at 419, `D` retries the same rung after a miss and
     advances the target only on a reached rung.
  3. **Poker-5 bound.** `E` never credits more than five targets, and every
     credited target is one the flight reached; a flight below its target
     credits nothing.
  4. **Window parameters are literals.** `A(1)`/`A(2)` differ only in window
     (600/420); `B(1)`/`B(2)` only in maxFlight and window; `C(n)` only in
     launches; `L`/`L(1)` only in maxFlight and window; `E(1)`/`E(2)` only in
     window. Structural check on the definitions only (the score equivalence
     is invariant 1).
  5. **Catalogue is exactly the verdict table.** The preliminary catalogue's
     codes are exactly the "maps" and "needs new definition" rows of the table
     (including `D`; no `X`, `O`, `U10`, `U15`); codes are
     unique; none is `X`.
  6. **Repeat tasks are allowed.** A schedule that repeats a task across rounds
     draws (GS comps repeat `H`, `G`, `C(1)`); distinct-task-per-round is off.
  7. **The core never learns the class.** No file under `src/` changes; the
     class is data (NFR-1, NFR-2).
  8. **Corpus integrity.** The class adopts through the adoption checks, the
     JSON round-trips byte-identically, and the corpus count is 18.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/`):
  - `SeedingTheClassCatalogue.feature`: *the class catalogue lists the NZ F3K
    GliderScore class* (the existing "every seed class is listed under its
    content hash" scenario now covers 18).
  - `DrawingACatalogueChoicePhase.feature`: *an NZ F3K day repeating a task
    across rounds draws* (a competition on `85e-nz-f3k-gliderscore` with
    rounds `A(2)`, `B(1)`, `H`, `G`, `H`, `C(1)` draws without refusal).
  - `DrawingACatalogueChoicePhase.feature`: *a round naming a task the class
    lacks is refused* (round `X` is refused with
    `drawPhase.taskNotInCatalogue`; the Given step needs a variant that adopts
    `85e`, as the current one is tied to `10-f3k`).
- **Not tested here:** parallel-run of the three fixtures (the pairing story).

## Work items

- **WI-1 — `tools/Soarscore.SeedData/SeedNzF3kGliderscore.cs`** (class
  `SeedNzF3KGliderscore`, matching `SeedNzF3KNdc`). Copy
  `SeedF3K.cs`; keep `FlightMetrics`, penalties, reflight, floor, normalise
  (HalfUp 0.1, winner 1000), `Group` and `FlightValidWhen` as the FAI seed has
  them. Changes, each with a one-line comment stating why:
  - `Name = "RC Hand-Launch Gliders (GliderScore F3K task table)"`,
    `FaiDesignation = "F3K"`,
    `Version = "GliderScore F3K task table, NZ club practice (not NZMAA or FAI)"`.
  - **Catalogue** per the verdict table: build each task with
    `TaskA with { … }` etc. so arithmetic is the FAI task's, setting Code,
    Name (GS's own short name, e.g. `A(2) Last flight, 5 min max, 7 min
    window`), the window literal, caps, launches and flight counts. `M` is a
    Preliminary task here. `E` is `bestN 5` Poker. Comment each task's FAI
    rule ref in words (`F3K.11.x`) and mark `E` "5 flights counting is
    GliderScore practice, not F3K.11.5". `D` is built with `LadderFlights
    { StartTarget = 30, Step = 15, Count = 7 }`, window 600, marked "ladder is
    GliderScore practice, not FAI".
  - **Parameters:** none for mapped tasks; drop `workingTime.*`, `maxFlight.*`,
    `launches.C`, `flyoffSize`, `carryPenalties` (nothing reads them).
  - **Phases:** one Preliminary phase (GS has no fly-off), so no `FinalRanking`;
    `RequireDistinctTaskPerRound = false`; validity and drop copied from the
    FAI seed (`MinRounds 5`, drop 1 from 6 rounds) and tie-breaks copied
    (`BestDroppedScore`, `TieBreakFlyoff`) — all listed in the class header as
    FAI carry-overs the pairing story may ledger against GS's own settings.
  - Task codes with parentheses are proven legal (the fixtures already adopt
    `B(1)`, `D(1)`… through the public commands); WI-3 confirms through the
    adoption checks.
- **WI-2 — corpus wiring.** `Corpus.cs`: `new("85e-nz-f3k-gliderscore",
  SeedNzF3kGliderscore.Definition)` (after `85d-…`; sort order "85d" < "85e" <
  "86"), `ExpectedCount` 17 → 18, header comment. Bump the pinned counts that
  twin it: `tools/Soarscore.SeedData/README.md` ("seventeen"),
  `tests/Soarscore.Domain.Tests/ScoringCorpusPropertyTests.cs` (the `17`
  and the premise comments),
  `tests/Soarscore.Acceptance.Tests/Steps/SeedingTheClassCatalogueSteps.cs`
  (`HaveCount(17)`), `tests/Soarscore.Domain.Tests/TapeLandingScaleProofTests.cs`
  (:270), `tests/Soarscore.Application.Tests/Tapes/TapeCatalogueTests.cs`
  (:63, `HaveCount(17)` on the seed JSON folder) and
  `tests/Soarscore.Domain.Tests/CatalogueDrawPropertyTests.cs` (:349, the
  catalogue-class count `5` → `6`, and its comment listing the classes).
  Re-check by grep for other literal `17`s tied to `Corpus.All`.
- **WI-3 — tests (QA, red first, locked).** Properties 1–6 and 8 in
  `tests/Soarscore.Domain.Tests` with the reference function for invariant 2
  written from `Scoring_MOD.vb` (cited in the test's comment by what it does,
  not by line); the three scenarios above. The existing corpus-wide property
  tests pick the class up automatically; confirm they stay green, including the
  catalogue-choice sanity floor.
- **WI-4 — registry entry.** `tests/GliderscoreFixtures/corpus-registry.json`
  `seeds`: an `85e-nz-f3k-gliderscore.json` entry with `uncoveredReason`
  "pairing owned by `kanban/in-progress/f3k-gliderscore-fixture-pairing.md`", then
  `corpus.py regen` and `validate.py` so `parallel-run-mapping.md` lists the
  seed. The three F3K entries keep `refused` until the pairing story; add to
  each refusal reason (`corpus-registry.json` ~lines 162, 395, 479) that `85e`
  now carries the codes and pairing belongs to
  `kanban/in-progress/f3k-gliderscore-fixture-pairing.md`.
- **WI-5 — emit and verify.** `dotnet run --project tools/Soarscore.SeedData`
  (checked-in `json/85e-nz-f3k-gliderscore.json`; round-trip, source-gen and
  depth checks), then the full gate (build, tests on both stores, format,
  `build/check-inspections.sh`).

## How the existing fixtures pair with it (for the follow-on story)

Schedules, and the codes that now draw against `85e` and the codes that still
refuse:

| fixture | schedule codes | draws against `85e` | still refused |
|---|---|---|---|
| `f3k-sample-comp` | `G, A(1), F, D, C(3), X×4` | `G`, `A(1)`, `F`, `D`, `C(3)` | `X` (no task set) |
| `f3k-southern-fling` | `K, I, A(2), E, H, G, J, C(1), D, F, B(1), H, G, B(2), C(1)` | all 15 (`E` is the 5-flight poker, `D` the ladder) | none |
| `f3k-june-2020` | `B(1), D(1), G, H, M, A(2), E(1), C(1), I, J, K, L, F` | all 13 | none |

So `f3k-june-2020` and `f3k-southern-fling` can run end to end; `f3k-sample-comp`
needs a decision on how a round with no task chosen (`X`) is handled. The registry rows, `F3KSlotMap` poker capture and
divergence ledgers belong to `kanban/in-progress/f3k-gliderscore-fixture-pairing.md`.

## Acceptance criteria

- [ ] `json/85e-nz-f3k-gliderscore.json` exists, is byte-identical on
  regeneration, and `Version` states "GliderScore F3K task table, NZ club
  practice (not NZMAA or FAI)".
- [ ] The class adopts through the public command and appears in
  `GET /class-definitions`; the corpus count is 18 everywhere it is pinned.
- [ ] A competition on the class draws a schedule that repeats a task and uses
  `A(2)`, `B(1)`, `C(1)`, `E(1)`, `L` (checked by the scenarios).
- [ ] A round naming `X`, `U10` or `U15` is refused with
  `drawPhase.taskNotInCatalogue` (the replay harness sees the same refusal as
  `prescribeDraw.taskNotInCatalogue` at gate G1).
- [ ] Invariants 1–6 and 8 pass as property tests; invariant 7 holds (the
  diff touches no file under `src/`).
- [ ] Every difference in "Arithmetic differences" is either a comment in the
  seed, a known item the pairing story ledgers, or recorded here; none is
  silently dropped.
- [ ] No edit under `docs/` or `docs/rules/`.

## Before starting

Premises to re-verify (kanban rule 8):

- The VB references above (line numbers drift): the task table
  (`GlobalFunctions_MOD.vb` `Create_dtF3KTaskList`), `Scoring_MOD.vb`
  `CalcRawScoreF3K`, `ShowScores.vb` `CalcRawScoreF3K`. Re-read before writing
  the WI-3 reference function.
- `ScoringVocabulary.cs`: `LastFlight`, `LastNFlights`, `BestNFlights` (count,
  targets), `ExactlyNInOrder`, `AllFlights`, `SingleFlight` exist; poker's
  `ScoreTerm.When(flightTime >= targetTime)` form exists. A poker of five uses
  the same terms with `Count = 5` (no model change).
- Adoption accepts a definition with no parameters, no Flyoff phase, a
  `TieBreakFlyoff` directive and `RequireDistinctTaskPerRound = false`; adoption
  check 25 holds: `L` and `L(1)` (`SingleFlight`) carry `MaxLaunches = 1`, and
  `A(n)` (`LastFlight`) carries no literal `MaxLaunches = 1`.
- The follow-on counts (33 / 25 / usage by code) come from a scratch
  extraction of the gitignored `.mdb`; NZ master data is never committed.
- Core law: the class is data. If a task seems to need an `if` on a code
  in `src/`, stop and take it to the owner.
- Rule cross-check done (house rule 2): `docs/rules/f3k.md` § Task catalogue
  carries every mapped task and parameter value (A 7/10 min, B 240/180 and
  10/7 min, C 3–5 launches, D two flights, E 10/15 min, L 419/599 and 7/10 min,
  M 900 s). `docs/rules/nz/` defines only NDC B, D, G, H; the ladder, the
  5-flight poker and the user tasks are in neither rulebook (`docs/rules/f3k.md`
  does not mention them; any claim that an older FAI edition had a ladder is
  unverified). No conflict with `docs/users.md`, the NFRs or
  `kanban/deferred-decisions.md`.
- No new glossary concept is needed for the mapped tasks. The glossary's
  "Task" and "Measurements" (declared target time for Poker) cover them. The
  ladder is the one case that needs a new concept (now in the vocabulary, Decision 4).

Related:

- `kanban/in-progress/f3k-gliderscore-fixture-pairing.md` — pairs the three
  fixtures and adds more NZ F3K comps once this class exists.
- `kanban/completed/gliderscore-ladder-flight-selection.md` — the ladder `D`,
  raised with this refinement.
- `kanban/completed/resolve-gliderscore-scoring-arithmetic.md` (F3K section)
  and `kanban/completed/nz-f3k-ndc-seed-class.md` (the NDC precedent,
  `85b-nz-f3k-ndc`; its tasks stay FAI/NZMAA and are untouched).
- `kanban/blocked/gs_08_fai-conformant-f3k-fixture-hunt.md` — untouched.
