# Story — Add NZ F3B competitions to the GliderScore corpus and parallel-run them against the F3B seed

**Raised:** 2026-11-16 (owner: raise confidence by parallel-running more
competition types, F3B first; the NZ master holds many F3B events)

## What

Curate two or three real NZ F3B competitions from the NZ master database into
the GliderScore corpus, replay each against its own class definition (parity),
then parallel-run each against `20-f3b.json` (the F3B seed). Afterwards
`20-f3b.json` is a witnessed seed with landed parallel-run ledgers, and F3B's
Duration, Speed and Distance scoring is checked against what GliderScore
actually scored on the day.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) need to be able to say that
Soarscore would have given an F3B pilot the same score and place GliderScore
did. Today that claim is unproven for F3B: `20-f3b.json` is one of 13 seed
files with no witnessing fixture, and the only F3B competition we know of,
`f3b-international`, is skipped and was never curated. F3B is the one class
with three different tasks in every round, so a defect in Speed or Distance
scoring has nowhere to show up in the corpus.

Worked example: at a North Island series round, the Speed task's fastest pilot
in each group scores 1000 and the others score in proportion. If Soarscore's
speed normalisation or rounding differed from GliderScore's, every pilot's Speed
score, and so every final place, could shift. A parallel run on a real F3B comp
is how we would see it: with 10 pilots over 4 rounds, the difference shows up as
named cells in a ledger instead of as a pilot's surprise on results day.

## Before starting

Premises to re-verify (kanban rule 8). The counts come from a scratch
extraction of `gliderscore/NZContests.mdb` on 2026-11-16 (168 competitions,
`extract.py --tolerant`); re-extract, do not trust them:

- The master holds 36 F3B competitions, 27 with scores: comp 3 (the known
  `f3b-international`, 23 pilots, 6 scored rounds) and 26 NZ events from
  2018–2024 with 6–18 pilots and 1–5 scored rounds. Every one flies all three
  tasks (task numbers 1, 2 and 3) in each round.
- **Candidates, unvetted:** 2019 F3B Series Round 1 (comp 34, 12 pilots, 5
  rounds), F3B Series 2 (comp 173, 10 pilots, 4 rounds), NZ F3B NI Series 3
  (comp 134, 12 pilots, 4 rounds). Vet each for complete scores, drops,
  re-flights and penalties before choosing; prefer comps that between them
  exercise a drop, a re-flight and a penalty.
- The registry says `f3b-international` is refused by the harness with
  `unsupportedRoundComposition` (multi-task rounds). That reason may be stale:
  `kanban/completed/ss_multi-task-round-draws.md` shipped multi-task draws, and
  `src/Soarscore.Domain/Competitions/Competition.cs` still holds the code
  `unsupportedRoundComposition` for narrower cases. **First job:** run a
  multi-task replay and find where, if anywhere, the refusal still fires —
  engine draw, scoring, or the replay harness. If the harness or engine needs
  work, that is a prior story, not part of this one.
- `kanban/deferred-decisions.md` ("Multi-task rounds (F3B)") records that Task C
  starting order is **not modelled**, and that a pair meeting in all three
  task-rounds counts three meetings. Check what GliderScore stores for F3B
  Distance and whether the oracle can be compared without it.
- Rules: F3B scoring, landing and penalty facts come from the `fai-rules` skill
  (`docs/rules/`), never from memory. The NZ master comps are NZ-run events
  under FAI F3B; confirm no NZMAA national F3B rule applies (`docs/rules/nz/`).
- The curation pipeline is `tests/GliderscoreFixtures/extract/README.md`
  "Adding a fixture". Adding the fixtures needs only the fixture folder and its
  registry entry; `corpus.py regen` refreshes the generated files.
- NZ master data is gitignored and must never be committed — slice, don't ship.
- `Category=gliderscore` must stay on any new tests so both store runs pick
  them up.

**Owner questions** (for refinement):

1. **How many comps?** **Option A (recommended):** three — one large-ish, one
   with a drop, one with a re-flight or penalty, so each F3B edge is witnessed
   by a real comp. **Option B:** one — fastest to land, but any F3B quirk in
   that comp becomes the whole proof. Say comp 173 turns out to have no
   re-flight: with B, re-flights stay unwitnessed.
2. **Should the international comp (comp 3) be curated too?** It has the
   largest field (23 pilots) and teams, and is already named in the index.
   **Option A (recommended):** yes, as a fourth fixture once the NZ ones pass,
   because it adds teams and a big field. **Option B:** leave it skipped.

Track suggestion for refinement: **standard** if only fixtures, registry
entries and ledgers are added; **full** if the first job finds engine work
(split that into its own story).
