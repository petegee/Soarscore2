# Story — Zero an NZ flight whose model loses a part

**Started:** 2026-12-05
**Red commit:** db31b25c
**Raised:** 2026-12-05 (the `tech-debt.md` item left by
`kanban/completed/nz-class-r-eres-2m-seed.md`)

## What

A Contest Director (or the organiser acting for them) can record that a model
lost a part during launch or flight in NZ Classes H, M (including its NDC
format), N, P and X5J, and that flight scores zero. Losing a part on landing is
permitted. Today only the two Class R definitions declare the penalty (and Class
Q declares one under its own clause).

## Why it matters

`NZ.3.7(a)(ii)`: a flight is annulled, with no repeat attempt, if the model
loses any part during launch or flight. The Contest Director (`docs/users.md`)
makes mid-contest interventions, but in these classes there is no named penalty
to record, so a pilot whose model sheds a hatch mid-glide keeps the flight and
landing points.

## Before starting

Premises, verified against the tree on 2026-12-05; re-verify at start (kanban
rule 8):

- `80-nz-m-ales200` and `81-nz-m-ndc` declare `launchOutsideBuzzerWindow` and
  `landedOutsideFieldBounds`, and `87-nz-h-thermal-2m` declares
  `landedOutsideFieldBounds`; none declares `lostPart`.
- `83-nz-n-ales123`, `85-nz-p-radian` and `86-nz-x5j` declare no penalties.
- No class text for H, M, N, P or X5J (`NZ.5.5`, `NZ.7.4`–`NZ.7.7`) restates or
  overrides `NZ.3.7`. `NZ.7.4(e)(i)` mentions shed parts only to say they do not
  make an out-of-field landing in-bounds.
- A zeroing penalty goes through the same engine path whether it is `ZeroFlight`
  or `ZeroRound` (`PenaltyEngine.cs:108`). The zeroed result takes no part in
  finding the group winner and gets no after-normalising points
  (`NormalisationEngine.Steps.cs:65`).
- All six score one flight per task-round (`SingleFlight`; `LastFlight` in H),
  so annulling the flight is zeroing the task-round. In H this also zeroes a
  repeat attempt recorded in the same entry, as `NZ.3.7(a)` requires. None of
  the six drops a score.
- Recording scope decides the reach. A task-round-scoped record zeroes every
  entry the pilot has in that task-round, a granted re-flight included; a
  flight- or entry-scoped record zeroes only the entry it is on.

## Decisions (owner, 2026-12-05)

**Track:** full — it changes what penalties do to scores in six definitions. No
new public surface, so the contract step is empty.

- X5J (`NZ.7.6`) is in scope, although the debt item did not name it.
- The penalty is `lostPart` with a zero-flight effect, as in the Class R
  definitions: data only, no `src/` change (NFR-1).
- A loss on landing is the Contest Director not recording the penalty; nothing
  is captured for it.
- `NZ.3.7` states no mid-air collision exception. Any re-flight stays under each
  class's existing re-flight rule.

Out of scope: `NZ.3.7(a)(i)` (non-conforming model) and `(a)(iii)` (frequency
control); the FAI classes flown in NZ; Classes Q and R.

## Test plan

- **Invariants:**
  - In each of `80`, `81`, `83`, `85`, `86` and `87`, a task-round with a
    recorded `lostPart` scores zero whatever the flight time and landing
    distance, including Class M's landing points added after normalising.
  - In Class M, a pilot zeroed for a lost part never sets the group's 1000: the
    others score as if that pilot had no result.
  - In `81`, `83`, `85`, `86` and `87`, which sum raw scores, recording
    `lostPart` against one pilot changes no other pilot's score.
  - For a pilot with one entry in the task-round, recording `lostPart` at entry
    scope or at task-round scope gives the same results.
  - Recording `lostPart` changes no other task-round of the same pilot.
  - With no `lostPart` recorded, each of the six definitions scores a contest
    exactly as the same definition without the `lostPart` declaration does.
- **Scenarios** (new `NzLostPart.feature`):
  - A Class M pilot whose model loses a part scores nothing, landing included,
    and the next best pilot takes the 1000
  - A flight that loses a part scores zero in each other NZ class (outline over
    M NDC, N, P, X5J and H)

## Work items

- **WI-1** Declare `lostPart` in `SeedNzHThermal2m.cs`, `SeedNzMAles200.cs`,
  `SeedNzMNdc.cs`, `SeedNzNAles123.cs`, `SeedNzPRadian.cs` and `SeedX5j.cs`,
  each citing `NZ.3.7(a)(ii)` in words; correct the "no penalty definitions"
  comments in the N, P and X5J seeds; regenerate the JSON.
- **WI-2** Update the six recorded hashes in `DurationFlagHashTests.cs`.
- **WI-3** In `corpus-registry.json`, correct the `ales-radian-nz-nats-2022`
  reason, which says the Class P definition declares no penalty infraction (its
  50-point deduction still replays as a discretionary penalty); regenerate the
  generated corpus files. *Widened 2026-12-05 (plan audit, owner approved):*
  also correct the two hand-written ledger notes that regeneration leaves
  alone: `ales-radian-nz-nats-2022/parallel-run/85-nz-p-radian.json` (Class P
  "declares no infraction") and
  `ales-sample-comp/parallel-run/80-nz-m-ales200.json` (lists two Class M
  zeroing penalties, citing the superseded `NZ.3.12.1 h` and `NZ.3.12.4 a` for
  `NZ.7.4(b)(viii)` and `NZ.7.4(e)(i)`).
- **WI-4** Delete the lost-part item from `kanban/tech-debt.md`.

*2026-12-06, owner approved:* the test lock was lifted after the red phase to
clear inspection findings in the locked test files. The edits are style only; no
assertion changed.

## Acceptance criteria

- [x] Through the API, recording `lostPart` for a task-round is accepted in
      `80`, `81`, `83`, `85`, `86` and `87`, and that task-round scores zero.
- [x] The Test plan invariants and scenarios pass on both stores.
- [x] The seed drift guard and the corpus registry validation pass, and no
      parity or parallel-run ledger difference changes.
- [x] No file under `src/` changes.
