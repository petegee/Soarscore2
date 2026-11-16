# Story — Map GliderScore's F3K task variants so real F3K competitions can be replayed and parallel-run

**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types; the NZ master holds many F3K events)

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
- Related: `kanban/backlog/f3b-nz-parallel-run-fixtures.md` (same master,
  same curation route). Adding fixtures needs only the folder and registry
  entry; `corpus.py regen` refreshes the generated files.
- NZ master data is gitignored and must never be committed.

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
