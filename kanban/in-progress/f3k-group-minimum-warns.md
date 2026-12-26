# Story — Let F3K groups smaller than five draw with a warning

**Started:** 2026-12-26 · **Raised:** 2026-12-26 (owner, asking why an F3K draw cannot go below five a group)

## What

The FAI F3K class and the NZ F3K NDC class stop refusing a group of fewer than five
pilots. The draw or prescription succeeds and records a warning, as F3B, F3J, F5J and
the GliderScore F3K class already do. Only class data changes: the minimum stays 5,
and its hardness goes from refuse (`MinEnforcement.Shall`, the default) to warn
(`MinEnforcement.Should`).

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
3. **The two-pilot floor stays.** A lone pilot has nobody to be scored against.

Out of scope: the reflight minimum of 4 (`F3K.9.6`) still refuses, and F3F (10) and
NZ Premier Duration (2) are unchanged.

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

- **Invariants** (each for both classes):
  - INV-1 For any field of 2 to 65 pilots and any round count, drawing with no
    requested size succeeds. Each round carries exactly one `drawPhase.fieldTooSmall`
    warning when the field is below 5, and none otherwise.
  - INV-2 For any requested size from 2 to 4, no larger than the field, the draw
    succeeds with exactly one `drawPhase.groupBelowClassMinimum` warning per round,
    and no group is smaller than the requested size. A requested size of 5 or more,
    within the field, gives no such warning.
  - INV-3 With a field of at least 5, a prescribed group of 2 to 4 is accepted with
    exactly one `prescribeDraw.groupBelowClassMinimum` warning naming that round and
    group. Groups of 5 or more carry none.
  - INV-4 A prescribed group of one is refused with `prescribeDraw.groupTooSmall`.
  - INV-5 Every task in every phase has minimum 5 and hardness `Should`.
  - INV-6 A class whose minimum is `Shall` still refuses, for both draw and
    prescription.
- **Scenarios:**
  - `DrawingACatalogueChoicePhase.feature`: "Eight F3K pilots are drawn in two groups
    of four with a warning"
  - `DrawingACatalogueChoicePhase.feature`: "Four F3K pilots fly as one group with a
    warning"
  - `PrescribingADraw.feature`: "An F3K group of four prescribes with a warning,
    retained on the phase"
  - `PrescribingADraw.feature`: "A below-minimum prescription under a shall-class is
    still refused" — kept, but moved from F3K to F3F (minimum 10)

## Work items

- **WI-1** Set `MinEnforcement.Should` on the F3K minimum in `SeedF3K.cs` and on all
  four in `SeedNzF3kNdc.cs`. The comment says that `F3K.9.1` requires at least 5 and
  that `Should` records NZ club practice, not the rule.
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
- **WI-4** Update the board: the F3K line of the `kanban/deferred-decisions.md` entry,
  and `kanban/backlog/draw-screen-group-size-control.md`, which uses F3K as its example
  of a refusal ("F3K, 12, Y=3 → refused").

## Acceptance criteria

- `POST /draw-phase` for eight F3K pilots with `targetGroupSize` 4 returns 200, two
  groups of four, and one `drawPhase.groupBelowClassMinimum` warning per round.
- `GET /competition` still shows those warnings after the draw.
- The same request succeeds for F3K NDC.
- With no requested size, twelve F3K pilots still draw as 6 + 6 with no group-size
  warning.
- A prescribed group of one pilot is still refused.
- Only the two F3K seed files change under `tools/Soarscore.SeedData/json/`, and
  nothing changes under `src/`.
- The acceptance suite passes on both stores and the full GliderScore corpus passes.
