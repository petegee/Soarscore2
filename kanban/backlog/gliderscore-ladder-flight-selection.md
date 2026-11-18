# Story — Ladder flight selection (target advances only when reached)

**Raised:** 2026-11-18 (found while re-refining `kanban/backlog/f3k-gliderscore-variant-mapping.md`;
the owner decides whether it is wanted, see that story's open question 2)

## What

GliderScore's F3K task `D` ("Ladder, Not FAI") credits a flight only when it
reaches the current target: the first target is 30 s, each reached target adds
15 s, a miss credits nothing and the pilot retries the same target, with up to
seven credited flights in 10 minutes (`GlobalFunctions_MOD.vb` task table;
`Scoring_MOD.vb` `CalcRawScoreF3K`, `Case "D"`). The flight-selection
vocabulary has no kind that says "the target moves only when it is reached"
(`ExactlyNInOrder` pairs targets to slot positions and counts a miss).

## Why it matters

4 of the 25 scored NZ-master F3K comps use `D`, and two of the three F3K
fixtures (`f3k-sample-comp`, `f3k-southern-fling`) cannot draw until it exists.
The fixtures' present stand-in (`exactlyN` 7 in order, 30…120) scores the same
only when every entered flight reaches its rung.

## Before starting

- **Owner approval first.** This is a new concept: a model change plus glossary
  and class-diagram reconciliation (house rules 3, 4 and 7), so the owner is
  asked before refinement (worked example in the variant-mapping story's open
  question 2). Track will be **full**.
- Not a rulebook task: `docs/rules/f3k.md` and `docs/rules/nz/` do not mention
  it; label any seed use as GliderScore practice.
- Re-verify the GS arithmetic and the landing-distance/deduction slot quirk
  (slots 6 and 7 count as flight times in GS's `D`) before specifying.
