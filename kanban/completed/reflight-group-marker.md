# Story — Mark reflight groups in the group and recording reads

**Raised:** 2026-11-02 (handed over from the SoarscoreUI board's blocked story `ss_reflight-group-marker`, found building its `reflights.md`)

**Started:** 2026-11-02

**Completed:** 2026-11-03

## What
A group appended with `AppendReflightGroup` reads back exactly like a group drawn at the draw. Add a `kind` to each group — `Draw` or `Reflight` — so the reads the UI polls say which groups were appended as reflight groups. The kind comes from the `ReflightGroupAppended` event that appended the group, so it survives a reload.

## Why it matters
Serves the **Contest Director** (`docs/users.md`). The CD appends a reflight group, then must come back to it after a reload to assign its spots and open a member's entry. With no durable marker the day board can list only the reflight groups appended in the current visit. The UI would have to keep a copy of server state, which the UI's own law forbids.

Without this, `reflights.md` WI-1 to WI-3 in the UI cannot be built.

## Decisions (owner, 2026-11-02)
**Q1 — Shape: `kind` of `Draw` | `Reflight`**, on `Group` and `GroupRecordingView` (owner's choice; it can grow without a second flag).

**Track:** standard — a read-model and wire change, tests alongside the code. Confirmed as proposed; the change is additive.

**Q2 — flag only, no reason on the group.** The reason stays on `ReflightGroupAppended` and on each reflight-role entry. The UI needs no more to find the group again.

**Q3 — `ordinal` stays the group's identity.** Ordinals are per task-round and already unique across draw and reflight groups. Re-confirm against `reflight-groups` WI-2 when picked up.

## Test plan
- **Invariants:**
  - A group's `kind` is `Reflight` if and only if it was appended by `ReflightGroupAppended`.
  - A group drawn at the draw is `Draw`, whatever later reflight groups are appended to the same task-round.
  - Appending a reflight group does not change the `kind` or `ordinal` of any existing group.
  - A group appended by `ReflightGroupAppended` reads back as `Reflight`, and a drawn group as `Draw`, after any number of rebuilds from the event stream.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/ReflightingAGroup.feature`):
  - "A reflight group is marked as a reflight after it is appended"
  - "A drawn group stays a draw after a reflight group is appended to the same task-round"
  - "The reflight marker is still there after the competition is reloaded"

## Work items
- **WI-1** Add `Kind` (`GroupKind`: `Draw`, `Reflight`) to the `Group` record, defaulting to `Draw` and not `required`, so existing `new Group { … }` sites compile unchanged. `AppendReflightGroup`'s decide function builds the group with `Kind = GroupKind.Reflight`, so the event log records what the group is. `Apply(ReflightGroupAppended)` also stores `@event.Group with { Kind = GroupKind.Reflight }`, so events stored before this change fold to `Reflight`. Old draw groups read as `Draw`.
- **WI-2** Expose `kind` on `GroupRecordingView` (`src/Soarscore.Application/Queries/Scoring/TaskRoundRecording.cs`). `/competition` (`GetCompetition`) already returns the domain `Group`, so WI-1 covers it.
- **WI-3** `/openapi/v1.json` from a running build shows `kind` as a Draw/Reflight enum on `Group` and `GroupRecordingView`. The UI's `schema.d.ts` regeneration belongs to the SoarscoreUI story `reflights.md`, not this story.
- **WI-4** Tests: the invariants above, the three scenarios, and the event-store round trip (`ReflightGroupEventStoreTests.cs`). Add a `CompetitionEventJsonTests` case, in the style of `Legacy_PhaseDrawn_payload_without_Warnings_deserialises_to_null_and_folds_to_empty`: a `ReflightGroupAppended` payload whose group has no `kind` deserialises and folds to `Reflight`. A draw event's group without `kind` folds to `Draw`.
- **WI-5** Add `kind` to `class Group` in `docs/soaring-domain-class-diagram.md` (approved 2026-11-02). Done in this story.

## Acceptance criteria
- A group appended by `AppendReflightGroup` reads back, from `/competition` and `/task-round-recording`, with `kind` = `Reflight`.
- A group drawn at the draw reads back with `kind` = `Draw`.
- The `kind` survives a reload: it is derived from the event stream, not from client state.

## Before starting
**Premises to re-check when picked up (rule 8):**
- `src/Soarscore.Domain/Competitions/Competition.cs:354` — `Group` record has no kind yet.
- `Competition.cs:672` — `Apply(ReflightGroupAppended)` appends the group.
- `src/Soarscore.Domain/Competitions/CompetitionEvents.cs:140` — `ReflightGroupAppended` carries `Group` and `Reason`.
- `src/Soarscore.Application/Queries/Scoring/TaskRoundRecording.cs:102` — `GroupRecordingView`.
- The UI's `schema.d.ts` (SoarscoreUI repo, `src/api/schema.d.ts`) — `Group` at 7594, `GroupRecordingView` at 7611. Not in this repo.

**Audit correction (2026-11-02, plan-auditor):** the `schema.d.ts` path above was wrong for this repo; the reads' wire contract is `/openapi/v1.json`. WI-2 and the first acceptance criterion now name `/competition`, not a "task-round read", which does not exist.

**Owner decisions (2026-11-02, after plan audit):** stamp `Reflight` from the event in `Apply(ReflightGroupAppended)`, with `Kind` defaulting to `Draw` and not `required`; add `kind` to `class Group` in the class diagram (WI-5). The migration note above is withdrawn: stored reflight groups read back as Reflight with no migration.

**Dependencies:** none outside the engine. Blocks `reflights.md` WI-1 to WI-3 in `SoarscoreUI`.
