# Story — Map GliderScore's F3K task variants so real F3K competitions can be replayed and parallel-run

**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types; the NZ master holds many F3K events)

**Parked:** 2026-11-16 (owner), during refinement. **Blocked on:** an owner
decision on direction (per-code verdicts, widen the seed, or drop) and on how
this relates to gs_08; both are asked under *Owner questions*, and the findings
that prompted them are in *Verification* and *Appendix A*. **Unblocks when:**
the owner answers; then re-refine (track, test plan, work items) and move back
to `backlog/`. Not refined yet: no track, test plan or work items.

## What

Find out exactly what GliderScore's sub-numbered F3K task codes mean (for
example `A(1)`, `A(2)`, `B(1)`, `B(2)`, `C(1)`, `D(1)`, `E(1)`, plus `X` and
`M`), and say, as data, how each corresponds to a task in the F3K class
definition. Then the three F3K fixtures the corpus already holds replay and
parallel-run against `10-f3k.json`, and two or three more F3K comps from the NZ
master can be added.

## Why it matters

F3K is the most-flown class in the NZ master (33 competitions, 26 with scores).
The **Organiser** and **Pilot** (`docs/users.md`) need to see that Soarscore
would have scored an F3K round the way GliderScore did. Today none of that is
shown in parallel-run: every F3K fixture is refused because the harness
cannot match GliderScore's task codes to the seed's catalogue (A–L and N).

Worked example: in 2019 NATS F3K (comp 31) round 1 is `A(2)` and round 7 is
`B(2)`. Soarscore's catalogue has "A" and "B" but not "A(2)" or "B(2)", so the
parallel run refuses before scoring a single flight. Until we know whether
`A(2)` is the same task as catalogue A, a sibling variant or a local
modification, we cannot tell whether a score difference is a Soarscore defect.

## Before starting

Premises to re-verify (kanban rule 8). Counts from a scratch extraction of
`gliderscore/NZContests.mdb` on 2026-11-16 (`extract.py --tolerant`):

- **Every** one of the 26 scored F3K comps uses sub-numbered variants in its
  `F3KTaskByRound` schedule; none uses only plain catalogue letters. So a hunt
  for a plain-letter comp finds nothing, and
  `kanban/blocked/gs_08_fai-conformant-f3k-fixture-hunt.md` (parked 2026-10-26,
  blocked on external evidence) rests on a premise this contradicts. Decide
  whether this story supersedes it; do not edit that story without the owner.
- The corpus already holds three F3K comps (`f3k-sample-comp`,
  `f3k-southern-fling`, `f3k-june-2020`), all registry status `refused` with
  gate G1 (`prescribeDraw.taskNotInCatalogue`). Parity runs for them today; only
  parallel-run is blocked.
- **Do not guess what a variant means.** The evidence is GliderScore's own
  source, manual or configuration (the competition manager's rules/versions) and
  the competition data; renaming letters is not enough. Per the F3K rule docs
  (`docs/rules/f3k.md`, F3K.10–11, via the `fai-rules` skill) and for NZ
  comps the NZMAA / NDC rules (`docs/rules/nz/`), verify flight selection,
  targets, precision and working windows. Keep FAI and NZ separate.
- **Core law:** the mapping is competition-class or fixture data, not code
  that branches on a task code. The test is that adding a variant means editing
  data only. If the core engine needs a new concept, stop and take it to the
  owner (glossary rule).
- Candidates to check first, unvetted: few-variant comps such as 2022 Nats F3K
  GL07 (comp 92) and F3K NI Round 2 (comp 132); large comps such as 2019 NI
  Series 1 3 heats (comp 33, 14 pilots, 15 rounds) and 2020 June F3K (comp 54,
  already in the corpus).
- Related: `kanban/in-progress/f3b-nz-parallel-run-fixtures.md` (same master,
  same curation route). Adding fixtures needs only the folder and registry
  entry; `corpus.py regen` refreshes the generated files.
- NZ master data is gitignored and must never be committed.

**Verification (PO refinement, 2026-11-16)** — premises checked against the
tree; two are wrong and the story's framing changes:

- **Wrong: "gs_08 rests on a plain-letter hunt."** gs_08's own finding 1
  (2026-10-03) already records that all 33 F3K comps use variant codes, and that
  the hunt therefore moved to an NZ NDC scoresheet (route A) and the 2025 WCh
  (route B). The two stories overlap in evidence, not in premise.
- **Wrong in spirit: "variants may just be catalogue letters renamed."** The
  three F3K fixtures already define each GS code as its **own task with GS
  arithmetic** (`f3k-june-2020/class-definition.json`: `B(1)`/`D(1)` are
  "two-flight uncapped sum", `G` is "Best5 2:00max"), proven cell-exact in replay
  (417/417 per that definition's own `version` note). The completed arithmetic
  story (`kanban/completed/resolve-gliderscore-scoring-arithmetic.md`, F3K §)
  shows GS decides each task by a per-code Select Case — positional slots,
  ladders for `D`/`H`, a 2024 "−1 s per flight" window cut on `D(1)`, `E(1)`,
  `E(2)`, `L(1)` and others — with no FAI working-time windows. So `A(2)` is a GS
  task *version*, not a spelling of seed task A, and per the 2026-08-29 diff only
  `K` coincides with the seed.
- **Evidence gap:** the GliderScore source tree that finding rests on
  (`/home/pete/source/gliderscore/GliderScore_Master/`) is no longer on disk, and
  the fixture's own note says names for codes other than `G` and `F` are
  unverified. Any new claim about what `A(2)` means must come from the fixtures'
  proven arithmetic, the NZ master data, or a restored source tree — not memory.
- Confirmed unchanged: seed `10-f3k.json` Preliminary catalogue is A–L and N
  (Flyoff adds M); all three fixtures are `refused` at G1
  (`parallel-run-mapping.md`). The 33 / 26 / 3 counts rest on the 2026-10-03
  and 2026-11-16 scratch extractions; the `.mdb` is gitignored, so re-extract
  before relying on them.

**Consequence:** the expected answer for most variants is "a different task from
any seed task", which makes the story's real deliverable a **per-code
equivalence verdict** (same as seed task X / different, with the arithmetic
difference named), not a lookup table that unlocks all 26 comps.

**Owner questions** (for refinement):

1. **Where does the variant mapping live?** **Option A (recommended):** in the
   fixture's data as a per-comp task-code table, so each comp says how its
   `A(2)` maps. A new comp that uses `A(2)` differently only edits its own
   folder. **Option B:** one shared table in the F3K seed or harness,
   cheaper for the 26 comps but wrong if two comps use `A(2)` differently.
   Check first whether GliderScore's variants are the same across comps.
2. **Do we widen the F3K seed catalogue instead?** If a variant is a real task
   FAI or NZ F3K does not list, adding it to `10-f3k.json` would change the
   seed — a rules question for the owner, not a harness fix.
3. **Supersede gs_08?** **Option A (recommended):** yes, move its useful
   findings here and park it as superseded. **Option B:** keep both, with gs_08
   still hunting for an external conformant comp.

Track suggestion for refinement: **standard** if the mapping is fixture or
harness data only; **full** if it changes how a class definition scores.

## Appendix A — GliderScore F3K tasks vs the seed (2026-11-16)

Read from `tools/Soarscore.SeedData/json/10-f3k.json` (Preliminary phase) and
the `class-definition.json` of the three F3K fixtures. This compares the
*shape* of each task (flight selection, caps, window); it does **not**
recompute scores. GliderScore (GS) source was not on disk when written
(`/home/pete/source/gliderscore/GliderScore_Master/` absent), so what a variant
"means" beyond the fixtures' proven definitions is unverified.

### A.1 Seed tasks (`10-f3k.json`)

All tasks: metric `flightTime`, truncated to 0.1 s; per-flight caps; normalised
per group; Preliminary drop-worst: 1 round, from 6 rounds completed, tie-break
latest.

| Code | Name | Flights counted | Cap / flight | Timing |
|---|---|---|---|---|
| A | Last flight | last | 300 s | Fixed, `workingTime.A` (420/600 s) |
| B | Next to last and last | last 2 | `maxFlight.B` (240/180 s) | Fixed, `workingTime.B` (420/600 s) |
| C | All up, last down | all | 180 s | until all flights complete, 60 s prep, `launches.C` |
| D | Two flights | all (2) | 300 s | Fixed, 600 s, max 2 launches |
| E | Poker | best 3, conditional on target time | none | Fixed, `workingTime.E` |
| F | 3 out of 6 | best 3 | 180 s | Fixed, 600 s, max 6 launches |
| G | Five longest | best 5 | 120 s | Fixed, 600 s |
| H | 1-2-3-4 min targets, any order | best 4 against 60/120/180/240 | none | Fixed, 600 s |
| I | Three longest | best 3 | 200 s | Fixed, 600 s |
| J | Three last | last 3 | 180 s | Fixed, 600 s |
| K | Big ladder | exactly 5, in order, targets 60/90/120/150/180 | none | Fixed, 600 s, max 5 launches |
| L | One flight | single | `maxFlight.L` | Fixed, `workingTime.L`, 1 launch |
| N | Best flight | best 1 | 599 s | Fixed, 600 s |

The Flyoff phase repeats these and adds M.

### A.2 Task definitions the fixtures use for GS codes

Common to all three: timing `UntilAllFlightsComplete` (no working window);
normalise higher-is-better, winner 1000. Sample comp rounds to 1 point and has a
by-task drop of 1 from round 5 (needs 4 results); the other two round to 0.1
and have no drops.

| GS code | Fixture definition (name as recorded) | Fixtures |
|---|---|---|
| A(1) | L1 5max in 10m: single flight, 300 s cap | sample |
| A(2) | one flight, capped at 300 s | june-2020, southern-fling |
| B(1), B(2) | two-slot sum, uncapped | june-2020 (B(1)); southern-fling (both) |
| C(1) | three-slot sum, 180 s cap (never bites the data) | june-2020, southern-fling |
| C(3) | AllUp 3:00 x5: five slots, 180 s cap | sample |
| D | "Ladder (Not FAI)": seven slots, exactly 7 | sample, southern-fling |
| D(1) | two-flight uncapped sum | june-2020 |
| E | five-slot sum, uncapped (old E, no 2024 window reduction) | southern-fling |
| E(1) | three-flight uncapped sum | june-2020 |
| F | Best 3, 180 s cap | all three |
| G | Best 5, 120 s cap | all three |
| H | four slots sorted descending, positional caps 240/180/120/60 | june-2020, southern-fling |
| I | three-slot sum, uncapped | june-2020, southern-fling |
| J | three-slot sum, uncapped | june-2020, southern-fling |
| K | five slots positionally capped 60/90/120/150/180, zeros keep their seat | june-2020, southern-fling |
| L | single flight, uncapped | june-2020 |
| M | three-flight uncapped sum | june-2020 |
| X | "NoTaskSet" placeholder, no flight count | sample |

### A.3 Differences, code by code

- **Every GS task:** no working window, flights are fixed positional slots
  (GS) rather than rule-selected (seed: last / lastN / bestN / exactlyN).
- **A(1)/A(2) vs A:** same single flight and 300 s cap, but the seed selects the
  last flight inside a 7/10 min window; GS takes slot 1.
- **B(1)/B(2) vs B:** GS sums two slots with no cap; seed takes the last two
  flights, each capped at `maxFlight.B`, inside a window.
- **C(1)/C(3) vs C:** `C(1)` is 3 slots and `C(3)` is 5 slots, both capped at
  180 s; seed C is "all up, last down" with a launch-count parameter and 60 s
  preparation time.
- **D vs D:** GS `D` is a seven-slot "Ladder (Not FAI)"; the seed's D is two
  flights capped at 300 s. `D(1)` is two uncapped flights, closer to the seed's
  shape but without the 300 s cap.
- **E, E(1) vs E:** GS sums five (`E`) or three (`E(1)`) slots uncapped; the
  seed's E is poker with a conditional target-time rule.
- **F, G:** the same selection and cap as the seed (best 3 at 180 s; best 5 at
  120 s) in the fixtures, but they are "all" over a fixed slot count, with no
  window and no 6-launch limit on F.
- **H vs H:** the fixtures clamp sorted slots at 240/180/120/60, equivalent in
  intent to the seed's any-order 60/120/180/240 targets; mechanics and window
  differ.
- **I, J vs I, J:** the fixtures sum three slots uncapped; the seed caps at 200 s
  (I) and 180 s (J) and selects best / last three.
- **K vs K:** both use a five-flight 60/90/120/150/180 ladder, so this is the
  nearest match. It is not shown to be arithmetically identical: the seed
  matches targets in order within a 600 s window, GS caps by slot with zeros
  keeping their seat. (A correction to the earlier chat reply that said K looks
  shaped differently.)
- **L vs L, M, X:** GS `L` is a single uncapped flight (seed: capped by
  `maxFlight.L`); GS `M` is three flights uncapped (seed defines M only in the
  Flyoff phase); `X` is a placeholder with no seed counterpart.
- **Drops:** the sample fixture drops by task from round 5; the seed drops 1
  round from round 6; the other two fixtures configure no drop.

### A.4 Not known

- Whether a variant means the same thing in every comp (the three fixtures'
  `A(2)`, `B(1)` and `C(1)` definitions agree, but only three comps are
  compared and `B(2)` appears once).
- Whether the GS variants follow a rule edition (the 2024 window cut recorded in
  the arithmetic story applies to `D(1)`, `E(1)`, `E(2)`, `L(1)` and others),
  a club choice, or GS's historical catalogue.
- Whether any NZ rule calls for them: NZMAA S5 F3K covers only NDC tasks B, D,
  G and H (`docs/rules/nz/source-docs/nzmaa-s5-soaring-2024.md`); a search of
  `docs/rules/` and `docs/` for `A(2)`, `B(1)`, `C(1)` and "Ladder (Not" found
  nothing.
- How the other 23 scored NZ F3K comps use the variants; they were not extracted here.

### A.5 Option considered and set aside: a shared "GliderScore F3K" class

Feasible as data (the fixtures prove it) and needs no new concept. Not
recommended as a shipped seed: it is GS practice, not a rulebook (house rule 1),
and a parallel run against it would only repeat parity replay. If wanted, keep
one shared definition on the corpus side under `tests/GliderscoreFixtures/`,
labelled as GS practice, after confirming each code means the same in every comp.
