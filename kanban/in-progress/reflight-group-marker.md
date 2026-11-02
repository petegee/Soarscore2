# Story — Mark reflight groups in the group and recording reads

**Raised:** 2026-11-02 (handed over from the SoarscoreUI board's blocked story `ss_reflight-group-marker`, found building its `reflights.md`)

**Started:** 2026-11-02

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
  - The `kind` read back for a group equals the `kind` on the event that appended it, after any number of rebuilds from the event stream.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/ReflightingAGroup.feature`):
  - "A reflight group is marked as a reflight after it is appended"
  - "A drawn group stays a draw after a reflight group is appended to the same task-round"
  - "The reflight marker is still there after the competition is reloaded"

## Work items
- **WI-1** Add `Kind` (`GroupKind`: `Draw`, `Reflight`) to the `Group` record. Set `Draw` at the draw and `Reflight` in `AppendReflightGroup`'s decide function. Persisted `Group` payloads must still read back.
- **WI-2** Expose `kind` on `GroupRecordingView` (`src/Soarscore.Application/Queries/Scoring/TaskRoundRecording.cs`) and on the task-round read.
- **WI-3** Update the wire types in `src/api/schema.d.ts` for `Group` and `GroupRecordingView`, through the OpenAPI generation path, not by hand.
- **WI-4** Tests: the invariants above, the three scenarios, and the event-store round trip (`ReflightGroupEventStoreTests.cs`).

## Acceptance criteria
- A group appended by `AppendReflightGroup` reads back, from the task-round read and the recording read, with `kind` = `Reflight`.
- A group drawn at the draw reads back with `kind` = `Draw`.
- The `kind` survives a reload: it is derived from the event stream, not from client state.

## Before starting
**Premises to re-check when picked up (rule 8):**
- `src/Soarscore.Domain/Competitions/Competition.cs:354` — `Group` record has no kind yet.
- `Competition.cs:672` — `Apply(ReflightGroupAppended)` appends the group.
- `src/Soarscore.Domain/Competitions/CompetitionEvents.cs:140` — `ReflightGroupAppended` carries `Group` and `Reason`.
- `src/Soarscore.Application/Queries/Scoring/TaskRoundRecording.cs:102` — `GroupRecordingView`.
- `src/api/schema.d.ts` — `Group` at 7594, `GroupRecordingView` at 7611.

**Dependencies:** none outside the engine. Blocks `reflights.md` WI-1 to WI-3 in `SoarscoreUI`.

**Note for the owner:** the default for a `Group` stored before this change is `Draw`. A stored reflight group would then read back wrong. The project is green-field with no real data, so no migration is planned. Confirm that is acceptable.
