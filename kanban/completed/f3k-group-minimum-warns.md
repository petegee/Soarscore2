# Story — Let F3K groups smaller than five draw with a warning

**Red commit:** f49e2ad2 · **Started:** 2026-12-26 · **Raised:** 2026-12-26 (owner, asking why an F3K draw cannot go below five a group)

## What

The FAI F3K class and the NZ F3K NDC class stop refusing a group of fewer than five
pilots. The draw or prescription succeeds and records a warning, as F3B, F3J, F5J and
the GliderScore F3K class already do. Only class data changes: the minimum stays 5,
and its hardness goes from refuse (`MinEnforcement.Shall`, the default) to warn
(`MinEnforcement.Should`).

One more refusal softens with it: a requested size bigger than the field now draws the
usual groups with a warning. Twelve pilots with 14 typed by mistake draw as 6 + 6.

## Why it matters

The **Organiser** and **Contest Director** (`docs/users.md`) run small club days.
Worked example: eight pilots turn up for F3K and the CD wants two groups of four, so
that four can time while four fly. Today that is refused and all eight must fly as one
group. With four pilots, nothing can be drawn at all. After this story the CD gets
4 + 4 (or one group of four) with a warning on the record.

## Before starting

- **This runs looser than the FAI rule, on purpose.** `F3K.9.1` says "A group must
  consist of at least 5 competitors". The change records NZ club practice, not the
  rule. `docs/rules/` is untouched. It follows the same owner decision for F3B
  (2026-11-16) and the GliderScore F3K class (2026-11-19), both recorded in
  `kanban/deferred-decisions.md`, "How SHOULD-level breaches surface as warnings".
- **It reverses a recorded position.** That same entry lists FAI F3K 5 as "shall-hard
  unchanged"; WI-4 updates it.

## Decisions (owner, 2026-12-26)

**Track:** full — it changes draw behaviour, and tests that pin the refusal must change
deliberately.

1. **Both classes warn, neither refuses.** FAI F3K and F3K NDC.
2. **The number stays 5.** With no group size requested, the draw makes the same groups
   as today.
3. **The two-pilot floor stays for requested sizes and prescribed groups.** A field of
   one pilot draws alone with a warning, as F3B, F3J and F5J already do. Stopping that
   for every class is `kanban/backlog/refuse-one-pilot-draw.md`.
4. **A requested size above the field warns instead of refusing**, as for every other
   class whose minimum is `Should`.

Out of scope: the reflight minimum of 4 (`F3K.9.6`) still refuses, and F3F (10) and
NZ Premier Duration (2) are unchanged.

## Corrections (2026-12-26, plan audit, owner-approved)

Decision 3 narrowed and Decision 4 added; INV-1 to INV-4 made exact (round limits, no
dummies); INV-7 to INV-9 added; an F3K NDC scenario and the step work named; the
comment-line limit stated in WI-1; WI-4 widened.

## Premises verified (2026-12-26, against `origin/master` 44244e49)

- `SeedF3K.cs` sets the minimum once, on Task A; every other task, fly-off tasks
  included, derives from it. `SeedNzF3kNdc.cs` sets it on each of its four tasks
  (B, D, G, H). None states a hardness, so all refuse.
- No `src/` change is needed: `ResolveShapingSize` and `CheckPrescribedGroups` already
  read the hardness from the class data.
- No glossary, class-diagram, `users.md` or NFR change is needed: `MinEnforcement`
  already exists.
- A competition stores its adopted rules when it is created, so existing competitions
  keep refusing. Only competitions that adopt the re-published class get the warning.
- **Trial run:** with the seed change applied (then reverted), the Domain and
  Application suites had exactly nine failures, all listed in WI-3. The acceptance and
  infrastructure suites were not tried.

## Test plan

Corpus-affecting: seed data and the draw change, so the full GliderScore corpus runs
locally.

- **Invariants** (each for both classes). Rounds are 1 to 13 for F3K and 1 to 4 for F3K
  NDC, each round naming a different task. INV-1 to INV-4 and INV-7 to INV-9 are for
  draws with no dummies. Warning counts are for the named code only; other codes, such
  as `roundsBelowClassMinimum`, may also appear.
  - INV-1 For any field of 2 to 65 pilots, drawing with no requested size succeeds. Each
    round carries exactly one `drawPhase.fieldTooSmall` warning when the field is below
    5, and none otherwise.
  - INV-2 For any requested size from 2 to 4, no larger than the field, the draw
    succeeds with exactly one `drawPhase.groupBelowClassMinimum` warning per round,
    and no group is smaller than the requested size. A requested size of 5 or more,
    within the field, gives no such warning.
  - INV-3 With a field of at least 5, a prescribed group of 2 to 4 is accepted with
    exactly one `prescribeDraw.groupBelowClassMinimum` warning naming that round and
    group. Groups of 5 or more carry none.
  - INV-4 A prescribed group of one is refused with `prescribeDraw.groupTooSmall`.
  - INV-5 Every task in every phase has minimum 5 and hardness `Should`, checked on the
    class data.
  - INV-6 A class whose minimum is `Shall` still refuses, for both draw and
    prescription.
  - INV-7 With a field of at least 5, a requested size above the field succeeds with
    exactly one `drawPhase.fieldTooSmall` warning per round, and the group sizes are
    those drawn when no size is requested.
  - INV-8 With a field of 2 to 4, a prescription in groups of two or more succeeds with
    one `prescribeDraw.fieldTooSmall` warning per round plus one
    `prescribeDraw.groupBelowClassMinimum` warning per group.
  - INV-9 A field of one, drawn with no requested size, draws as one group of one, with
    one `drawPhase.fieldTooSmall` warning per round.
- **Scenarios:**
  - `DrawingACatalogueChoicePhase.feature`: "Eight F3K pilots are drawn in two groups
    of four with a warning"
  - `DrawingACatalogueChoicePhase.feature`: "Four F3K pilots fly as one group with a
    warning"
  - `DrawingACatalogueChoicePhase.feature`: "Eight F3K NDC pilots are drawn in two groups
    of four with a warning"
  - `PrescribingADraw.feature`: "An F3K group of four prescribes with a warning,
    retained on the phase"
  - `PrescribingADraw.feature`: "A below-minimum prescription under a shall-class is
    still refused" — kept, but moved from F3K to F3F (minimum 10), with
    20 pilots prescribed as 9 + 11
- **Step work:** new draw steps for a requested size, group shape and warnings, and a
  Given for F3K NDC, in `DrawingACatalogueChoicePhaseSteps.cs`. In
  `PrescribingADrawSteps.cs`, F3F added to the rulebook switch, warning steps that take
  the group size and minimum as parameters (today's steps hard-code 5 and 6), and the comment that
  names F3K as the refusing class corrected. F3F has one fixed task, so its scenario uses
  the "setting these groups" step with no task column.

## Work items

- **WI-1** Set `MinEnforcement.Should` on the F3K minimum in `SeedF3K.cs` and on all
  four in `SeedNzF3kNdc.cs`. The comment says that `F3K.9.1` requires at least 5 and
  that `Should` records NZ club practice, not the rule. Both files sit at their line
  limit in the complexity baseline, so the wording goes in the existing trailing
  comments, in full once per file and "see TaskB" on the other NDC tasks.
- **WI-2** Regenerate `10-f3k.json` and `85b-nz-f3k-ndc.json`; no other seed file
  changes.
- **WI-3** Add the tests above and update those that pin the old refusal. Keep the
  refusal covered by using a class with a `Shall` minimum, not by deleting tests:
  - `PhaseDrawnDecideTests`:
    `DrawPhase_with_a_field_smaller_than_minPerGroup_fails_with_a_stable_code`,
    `DrawPhase_with_targetGroupSize_below_a_shall_minimum_refuses`
  - `PrescribeDrawDecideTests`:
    `PrescribeDraw_with_a_field_smaller_than_minPerGroup_fails_with_a_stable_code`,
    `PrescribeDraw_with_a_group_below_the_class_minimum_fails_with_a_stable_code`
  - `DrawAcceptancePropertyTests`:
    `P1_the_draw_lifecycle_state_machine_holds_over_random_command_sequences`
  - `PrescribeDrawPropertyTests`:
    `Every_mutation_kind_yields_its_own_distinct_code_the_PD_P2_non_vacuity_check`,
    `P2_every_mutated_prescription_is_rejected_with_the_code_of_the_invariant_it_breaks`
  - `DurationFlagHashTests` and `ClassDefinitionHashUnchangedTests`: new hashes for the
    two changed classes only.
- **WI-4** Update the board: the FAI F3K and F3K NDC wording in the
  `kanban/deferred-decisions.md` entry, and both lines of
  `kanban/backlog/draw-screen-group-size-control.md` that say F3K refuses (F3F, minimum
  10, becomes the example of a refusal). The stale F3K copy under `docs/verification/` is
  recorded in `kanban/tech-debt.md`, not fixed here.

## Acceptance criteria

- `POST /draw-phase` for eight F3K pilots with `targetGroupSize` 4 returns 200, two
  groups of four, and one `drawPhase.groupBelowClassMinimum` warning per round.
- `GET /competition` still shows those warnings after the draw.
- The same draw, naming NDC tasks, succeeds for F3K NDC.
- With no requested size, twelve F3K pilots still draw as 6 + 6 with no group-size
  warning.
- A prescribed group of one pilot is still refused.
- Only the two F3K seed files change under `tools/Soarscore.SeedData/json/`, and
  nothing changes under `src/`.
- The acceptance suite passes on both stores and the full GliderScore corpus passes.

## Delivery notes

- The duplication baseline rose by one for `SeedF3K.cs` and `SeedNzF3kGliderscore.cs`:
  Task A in the two classes now states the same minimum and hardness. Each class keeps
  its own definition on purpose, so the repeat is accepted, not shared.
- Full gate with the whole corpus: PostgreSQL 3478, SQLite acceptance 448 and corpus 191
  passed, as did build, format, inspections and complexity; duplication passed after the
  accepted rise above.
- Code review: accepted, two minor findings, both fixed. QA: coverage real, two small gaps.
- The red tests were unlocked with the owner's approval (2026-12-27) to add two stricter
  checks to `F3KSeedMinimumTests`: the requested size is the size used (INV-2), and an
  ordinary twelve-pilot draw carries neither group-size warning.
- The new test class does not hang the mutation tool, but it is one of the slowest there.
  If the nightly run nears its time limit, exclude it in `build/check-mutation.sh`.
- Docs updated with the owner's approval (2026-12-27): the class diagram names every
  class that warns, and the F3K copy under `docs/verification/` was regenerated, so no
  tech-debt item remains for it (WI-4).
