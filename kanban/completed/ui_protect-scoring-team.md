# Story — Protect a scoring team in the draw (engine composite)

**Status:** Completed · **Raised:** 2026-10-20 · **Plan fleshed out:** 2026-10-20 ·
**Source:** SoarscoreUI `kanban/blocked/ss_protect-scoring-team.md` (UI at
`7893364`), itself raised out of the UI's
`kanban/backlog/team-protection-link.md` · **Lane truth:** the UI story stays
blocked until this story lands.

## What

Add one Organiser-only engine command that keeps an existing scoring team's
current live members apart in the generated draw:

```
POST /protect-scoring-team
{ "competitionRef": { "value": "<competition id>" },
  "teamRef":        { "value": "<scoring team id>" } }
→ 200 ProtectionGroupId            (or { value, warnings } when it skipped anyone)
```

It ensures the team has **one** protection group whose membership is the team's
current live members: creating the group with a derived name on first press,
adding members that are missing on later presses, never removing anyone, and
recording which team the group was made for. Idempotent top-up; one append for
the whole intent, so a refusal changes nothing.

Today the UI cannot do this. `DefineProtectionGroup` is name-only and
`AddProtectionGroupMember` takes one competitor per command, so a client-side
"protect the team" is N+1 non-atomic commands with no single refusal and no
link it can trust. The team's members only exist after the team does, so this
cannot be a checkbox on the define-team form.

## Why it matters

Club and national events routinely want clubmates both on one scoring team *and*
kept apart in the draw. The organiser currently enters them twice. The engine is
the only place the cross-resource read (team memberships) and write (protection
group) can be made atomic in one append (both live inside the `Competition`
aggregate) — and protection membership freezes the moment a phase
exists, with no delete command for a group, so a half-applied client-side batch
is unrecoverable. See the UI story's §Hand-over to SoarScore2 for the full
argument.

## Decisions inherited from the UI story (settled with the owner, 2026-10-20)

The UI story's D1–D8 are the requirement; this story settles only implementation
mechanics. In brief:

- **D1 — idempotent top-up, never destructive.** Add missing live members; never
  remove. A press with nothing missing is a clean no-op.
- **D2 — the team↔group link is stored, not inferred from the name.** A group
  carries the team it was made for; `GET /competition` exposes it. Not a name
  convention.
- **D3 — derived, auto-uniquified group name.** `"<team> (team)"`, then
  `"<team> (team) 2"`, … Cosmetic only; the stored link is the join.
- **D4 — withdrawn members are skipped and reported as advisories; a team with
  no live members is refused** (`protectScoringTeam.noLiveMembers`) rather than
  creating an empty group. Never fail the whole command for one withdrawal.
- **D5 — the whole command is refused while any live phase exists**
  (`Phases.IsEmpty` not holding — drawn *or* accepted), including a would-be
  no-op. Deliberately stricter than `DefineProtectionGroup`, which has no gate.
- **D6 — a team-linked group is otherwise an ordinary protection group** (same
  freeze, same add/remove controls, same diagnostics). Reverse drift is the UI's
  to display.
- **D7 — not a new domain concept.** `ScoringTeamRef` is authoring provenance
  documented on the field; no glossary entry.
- **D8 — response is `ProtectionGroupId`** (the mint-the-new-entity precedent),
  with skipped members as advisories. No bespoke result view.

## Implementation decisions settled with the owner for this story (2026-10-20)

1. **Generalise the advisory type.** Rename `DrawWarning` → `Advisory`, used by
   both `Result<T>.Advisories` and `PhaseDrawn.Warnings`. The record's shape and
   every JSON payload are unchanged (serialisation is by property name), but
   `DrawWarning` is an OpenAPI **schema component**, so the rename moves the
   served schema's component name to `Advisory` — the UI's generated
   `schema.d.ts` and any `Schema<'DrawWarning'>` reference must be regenerated
   and updated. Additive to the JSON *property* shape, a rename on the *schema*
   surface. The generic pipeline carrier should not carry a draw-specific name
   once a non-draw producer exists.
2. **A new decide owns the whole intent**:
   `Competition.ProtectScoringTeam(teamRef, groupId, at)` returns a decision
   carrying the ordered events (the group define, if creating, then one member
   add per live member missing) plus advisories. The handler mints the group id
   and performs one `AppendAsync`. Find-or-create, name derivation, withdrawal
   skipping and the freeze gate all live in the aggregate — the repo's stated
   pattern. (Rejected: composing `DefineProtectionGroup` +
   `AddProtectionGroupMember` in the handler with a mid-handler fold —
   `LinkSignIn.cs:270-286` — because the checks and name derivation would leak
   into the Application layer.)
3. **Docs reconciliation is approved, class-diagram field only.** Add
   `+scoringTeamId? scoringTeamRef` to `ProtectionGroup` in
   `docs/soaring-domain-class-diagram.md`, labelled authoring metadata. No
   glossary entry (D7); `docs/aggregate-roots.md` does not enumerate the field
   today, so it is unchanged.
4. **Both reads carry the link.** The field is on the aggregate (so
   `GET /competition` serialises it) and `ProtectionGroupRosterView` gains
   `ScoringTeamRef?` for `GET /competition-teams`.
5. **The advisory carries a machine-readable subject; the client owns the
   wording.** `Advisory` gains an optional `Subjects` list, and the
   skipped-member advisory carries the withdrawn member's competitor id in it.
   The engine's `Message` stays — it is the persisted draw-warning audit record
   (`PhaseDrawn.Warnings`, `CompetitionEvents.cs:119`) and is displayed verbatim
   for those — but for this code it is a names-free fallback, and the UI renders
   *its* wording from `Code` + subject. That is the UI's own stated law:
   *"The UI branches on the code, never on the text"*
   (`SoarscoreUI src/organise/explainCommand.ts:6-7`; `DrawWarnings` already
   filters on `warning.code`, `src/organise/DrawPage.tsx:83-89`). The UI needs
   no new read: it already builds a competitor-id → name map
   (`ScoringTeamsPanel.tsx:79`) with a `Competitor #n` fallback (`:101`).

Further mechanics settled here, to be recorded in the plan rather than asked
again:

- **One advisory per skipped member**, code
  `protectScoringTeam.memberSkippedWithdrawn`, carrying the member's competitor
  id as its subject (decision 5).
- **No-op appends nothing** — success returns the existing group id without
  spending `ExpectedVersion.Exact`.
- **A no-op reports the same advisories as a press that added someone** (settled
  with the owner 2026-10-20). The advisory set describes the team's *state* —
  which live members it cannot protect — not the delta this press caused, so it
  depends on nothing about whether events were appended. Suppressing it on a
  no-op would make one unchanged state answer differently on two consecutive
  presses, and would put the press result in conflict with the per-member
  "not kept apart" line the UI derives from its own re-read on the same screen —
  the D1 self-healing gesture would read as "all good" while a member is still
  unprotected. PT-1 and PT-7 both depend on this.
- **Codes:** `protectScoringTeam.teamNotFound`,
  `protectScoringTeam.noLiveMembers`, `protectScoringTeam.drawExists`.
  No `alreadyProtected`, no `nameTaken`.
- **One linked group per team** holds by construction: the link is only ever
  written by this command, which finds by link before creating.

## Verified engine facts (re-verified 2026-10-20; the UI story's line numbers drifted)

Paths relative to this repo. The UI story's `path:line` citations were checked;
every substantive claim holds, but several lines have moved — use these.

- `DefineScoringTeam` decide: `src/Soarscore.Domain/Competitions/Competition.cs:3209`
  (name-only, no gate). `DefineProtectionGroup`: `:3223` (name-only, no gate,
  uniqueness per kind, case-insensitive). `AddProtectionGroupMember`: `:3289`
  with the freeze gate at `:3292`; `RemoveProtectionGroupMember`: `:3311-3325`
  (gate at `:3314`).
- `ProtectionNotFrozen` = `Phases.IsEmpty`:
  `src/Soarscore.Domain/Competitions/Competition.cs:3437-3442`.
- `DeriveProtectedPairs` (the draw's entire view of protection — pairs of live
  members, per group, unioned): `Competition.cs:1412-1431`. The draw field
  excludes withdrawn competitors, so withdrawing later needs no action.
- `CompetitorNotWithdrawn` refuses withdrawn members with
  `<command>.competitorWithdrawn`: `Competition.cs:3427-3430`.
- Records: `ScoringTeam` at `src/Soarscore.Domain/Competitions/Teams.cs:74`,
  `ProtectionGroup` at `:86` (a `required`-property record with `Id` and `Name`
  only), `ScoringTeamMembership` at `:101`,
  `ProtectionGroupMembership` at `:114`. No cross-reference exists today.
- Events: `ProtectionGroupDefined` at
  `src/Soarscore.Domain/Competitions/CompetitionEvents.cs:284`,
  `ProtectionGroupMemberAdded` at `:292`, typed folds at
  `Competition.cs:787` / `:790`, generic replay entry point at `:867`.
- `Advisory` source of record today is
  `DrawWarning(string Code, string Message)` (`CompetitionEvents.cs:104`),
  carried by `Result<T>.Advisories` (`src/Soarscore.Domain/Result.cs:69`;
  `Success(value, advisories)` at `:76`). The endpoint emits `{ value, warnings }`
  (200) when advisories are non-empty and the bare value otherwise — the load-
  bearing lines are `src/Soarscore.Api/Routing/EndpointRouteBuilderExtensions.cs:112-114`
  (`ToHttpResult` spans `:110-122`).
  Precedents: `PrescribeDraw.cs:70`, `DrawPhase.cs:72`.
- Multi-event single-append precedent:
  `src/Soarscore.Application/Commands/People/LinkSignIn.cs:270-286`;
  `IEventStore.AppendAsync` records one actor per append
  (`src/Soarscore.Application/IEventStore.cs:74-79`, doc comment from `:68`).
- Policy rows are explicit and fail-closed; the totality test fails on any
  command without a row. Team/protection rows:
  `src/Soarscore.Application/Auth/CommandPolicyTable.cs:75-83` (eight rows;
  `ConfigureBackToBackPolicy` sits in the same block at `:80`).
- Routes are mapped in `src/Soarscore.Api/Commands/Commands.cs:56-63`; the
  route-shape reflection test enforces GET/POST only.
- `GET /competition` returns the folded `Competition` aggregate
  (`src/Soarscore.Application/Queries/Competitions/GetCompetition.cs:21`), so a
  field on `ProtectionGroup` is exposed with no query change.
  `GET /competition-teams` is `GetTeamRosters` → `TeamRostersView`; the
  protection section is `ProtectionGroupRosterView`
  (`src/Soarscore.Application/Queries/Competitions/GetTeamRosters.cs:30-33`),
  `TeamRostersView` at `:41-43`, projected at `:70-79`.
- The `HandlerRegistrationTests` sanity floor is
  `HaveCountGreaterThanOrEqualTo(60)` at
  `tests/Soarscore.Architecture.Tests/HandlerRegistrationTests.cs:81`; the
  `PolicyTableTotalityTests` floor is `44` at
  `tests/Soarscore.Architecture.Tests/PolicyTableTotalityTests.cs:55`.

### Corrections / additions from this re-verification (2026-10-20)

- **`ProtectionNotFrozen` ends at `:3442`, not `:3444`** — the helper is
  `:3437-3442`; `:3443` is the closing brace.
- **`DeriveProtectedPairs` ends at `:1431`**, not `:1433` (the doc comment above
  it begins at `:1398`).
- **`CommandPolicyTable.cs:75-82` is `:75-83`** — the block contains eight
  registrations, not three, and includes `ConfigureBackToBackPolicy`.
- **`Commands.cs:56-60` is `:56-63`** — the team/protection block also maps
  `/remove-protection-group-member`, `/configure-team-classification` and
  `/configure-back-to-back-policy`.
- **The advisory rename is smaller than the hand-over assumed:** 24 occurrences
  across 8 C# files. Breakdown: `Competition.cs` 11,
  `Result.cs` 3, `ReplayDriver.cs` 3, `CompetitionEvents.cs` 2, `ApiClient.cs`
  2, and one each in `PrescribingADrawSteps.cs`, `CompetitionEventJsonTests.cs`
  and `ScoringResultTypes.cs:152` (a comment). The only other references are in
  the completed `kanban/completed/turn-around-window-score-validation.md` (2,
  historical — do not edit) and this story file.
- **There is one event-alias table, not two.** `src/Soarscore.Infrastructure/SoarscoreEventTypes.cs:36`
  (`All`) is read by both composition roots
  (`src/Soarscore.Infrastructure/MartenConfig.cs:43`,
  `src/Soarscore.Infrastructure/FisherConfig.cs:57`). A new event type is
  **one** line there plus both backends' tests; a missing line fails at runtime
  on *both* stores (LADR-0001 §4.8). This story adds no event type, so no line.
  The `protectionGroupDefined` alias it already carries is `:111`.
- **`Competition` cannot read people.** The comment at
  `Competition.cs:3351-3356` (`ConfigureCapturePolicy`) states the rule: a
  `Competition` decide cannot resolve a person. `Competitor` carries
  `CompetitorNumber`, not a name (`Competition.cs:332-344`). An advisory can
  therefore name a competitor only as `Competitor #n` — D4's UI example
  ("Rangi has withdrawn…") is client-side phrasing.
- **The two JSON paths differ on nulls.** Event JSON sets
  `DefaultIgnoreCondition = WhenWritingNull`
  (`src/Soarscore.Application/EventJson.cs:52-57`), so an unlinked group's event
  payload is byte-identical to today. The API copies only the converters from
  the ingestion options, not the ignore condition
  (`src/Soarscore.Api/Composition.cs:78-91`), so API responses will carry
  `"scoringTeamRef": null` for an unlinked group. Additive, not a break.
- **No checked-in OpenAPI document exists.** `/openapi/v1.json` is generated at
  runtime (`app.MapOpenApi()` at `Composition.cs:417`, document services at
  `:52`); "OpenAPI regenerates" means the served document gains the path (and
  renames the advisory component, above), and the UI regenerates from it.
- **The advisory rename moves an OpenAPI component, not just a CLR name.**
  `DrawWarning` is a schema component in `/openapi/v1.json`; renaming the type
  renames the component. The UI binds it
  (`SoarscoreUI src/api/schema.d.ts:6392,6761`, `src/organise/DrawPage.tsx:83`),
  so the rename is user-visible on the schema surface and the UI must
  regenerate and update — flagged to the UI on unblocking (WI-7). JSON payloads
  are unchanged.
- **The advisory can carry the member's identity without naming anyone, and the
  UI is already built for it** (owner-settled 2026-10-20). Verified in the UI:
  `explainCommand.ts:6-7` states the law *"The UI branches on the code, never on
  the text"*; `DrawWarnings` already filters on `warning.code`
  (`DrawPage.tsx:83-89`); and `ScoringTeamsPanel.tsx:79` already builds a
  competitor-id → name map from `useRoster` with a `Competitor #n` fallback
  (`:101`). So the engine carries a `("competitor", id)` subject and keeps a
  names-free fallback message, and the UI renders the wording. The engine still
  cannot name a person: `Competition.cs:3351-3356` and `:332-344`.
- **`POST` refusal statuses:** `StatusCodeFor` only maps the literal
  `*.notFound` suffix (`EndpointRouteBuilderExtensions.cs:123-125`), so
  `protectScoringTeam.teamNotFound` lands in the **400** default — exactly like
  `assignTeamMembership.teamNotFound` — not 404. The comment at `:164-177`
  explains the dotted boundary for `pilotGroup.memberNotFound`.

### Pre-implementation audit (2026-10-20, board rule 8 / agent QA gate)

An independent audit re-opened every cited file and re-ran the counts. **Verdict:
minor drift, no blocking defects; proceed.** The premises, plan, tests and
binding-constraint checks all hold. Corrections applied below:

- `IEventStore.cs:73-78` → `:74-79` (doc comment `:68`).
- The generic replay switch **opens** at `Competition.cs:868`; `:892` is the
  `ProtectionGroupDefined` arm (cited line was inside the switch, so the claim
  held).
- `ProtectedPair` in `Teams.cs` is `:144-158` (file ends at 158).
- `TeamsDecideTests` fixtures are `:24-81`; `:85-86` is the first `[Fact]`.
- `TeamsEventStoreTests` subclasses are `:257-261`.
- `teams-mvp.md` decision 6 spans `:77-83`.
- `EndpointRouteBuilderExtensions.cs` dotted-boundary comment is `:164-177`.
- `/competition-event-log` route is `Queries.cs:40`; `GetCompetitionEventLog.cs:35-51`
  is the view shape.
- UI `src/api/client.ts`: the `Warning` interface is `:19-22`; `:27` is the
  `warnings: Warning[]` property.
- Header UI revision refreshed to `7893364`.
- "Cross-aggregate" reworded: both `ScoringTeamMemberships` and
  `ProtectionGroups` live **inside** the `Competition` aggregate; the gap the UI
  cannot close is cross-*resource* / non-atomic-over-HTTP.
- Work items amended for: the existing BDD withdrawal step binding
  (`AcceptingTheDrawSteps.cs:154`), the `TeamsDecideTests.cs` edit, the
  `--include="*.cs"` grep, the live-count targets (49 commands / 23 queries),
  the `FakeEventStore` append-failure pattern, `wwwroot/integrators-guide.html`
  (already stale — recorded in `tech-debt.md`, not patched here) and
  `graphify update .`.
- **Cross-repo flag to carry into WI-7's unblock note:** the UI story currently
  says it renders `warning.message` verbatim for advisories and does not switch
  on advisory codes. Decision 5 here is owner-settled and reverses that for this
  advisory specifically; the unblock note must say so explicitly. The
  `explainCommand.ts` "branch on the code" law is about command *failures*, so it
  is corroborating, not the governing precedent, for advisories.

## Plan (fleshed out 2026-10-20)

One new decide, one new command, one new policy row, one new route, one nullable
field, one roster-view field, one optional advisory-subject list, and a
mechanical type rename. No new event type,
no fold change beyond the record payload, no read model, no projection, no
draw-engine change.

### Design

#### Request and response

`src/Soarscore.Application/Commands/Competitions/ProtectScoringTeam.cs`:

```csharp
public sealed record ProtectScoringTeam(
    CompetitionId CompetitionRef,
    ScoringTeamId TeamRef) : ICommand<ProtectionGroupId>;
```

- The body is exactly the two refs; the member list is **not** on the wire. The
  decide reads `ScoringTeamMemberships` at execution time, so a stale client
  cannot mis-protect (UI hand-over §Proposed shape).
- `CompetitionId`/`ScoringTeamId` are single-`Value` record structs
  (`ScoringTeamId` at `src/Soarscore.Domain/Competitions/Teams.cs:21`;
  `CompetitionId` at `src/Soarscore.Domain/Competitions/Competition.cs:26`), so
  the wire shape is
  `{"competitionRef":{"value":"…"},"teamRef":{"value":"…"}}` — the same shape as
  the existing team commands (`AddProtectionGroupMember.cs:15-18`).
- Success is 200 with a bare `ProtectionGroupId`, or the existing
  `{value, warnings}` envelope when the decision carried advisories
  (`EndpointRouteBuilderExtensions.cs:110-114`). D8 settles that there is no
  bespoke view.
- Failure is the existing ProblemDetails mapping. Statuses, unchanged from the
  siblings: `protectScoringTeam.drawExists` 400,
  `protectScoringTeam.noLiveMembers` 400,
  `protectScoringTeam.teamNotFound` **400** (not 404 — see the correction
  above), `competition.notFound` 404, `eventStore.concurrencyConflict` 409.

#### Advisory shape (the generalised carrier)

`src/Soarscore.Domain/Competitions/CompetitionEvents.cs`, replacing `DrawWarning`
(WI-1):

```csharp
public sealed record Advisory(
    string Code,
    string Message,
    IReadOnlyList<AdvisorySubject>? Subjects = null);

/// <summary>Optional machine-readable identity an advisory is about. Kind is a
/// closed vocabulary token ("competitor"); Id the referenced entity's id.</summary>
public sealed record AdvisorySubject(string Kind, Guid Id);
```

- **`Subjects` is nullable and defaults to `null`, not an empty
  `ImmutableArray`** — the `PhaseDrawn.Warnings` precedent on the same file
  (`CompetitionEvents.cs:111,119`: a *defaulted* `ImmutableArray<T>` throws on
  enumeration, and `WhenWritingNull` omits a null so the payload is unchanged).
  On the **event/log path** every existing draw advisory and every pre-change
  `PhaseDrawn.Warnings` payload therefore serialises **byte-identically**, and
  only an advisory that is *about* something gains the property. On the **API
  path** the ignore condition is not copied (`Composition.cs:78-91`), so a draw
  advisory in a `{value, warnings}` response gains `"subjects": null` — the same
  asymmetry as the unlinked `ProtectionGroup`'s `"scoringTeamRef": null` (risk
  2). Additive; the UI ignores unknown fields and its `Warning` type
  (`src/api/client.ts:19-22`, with the `warnings: Warning[]` property at `:27`)
  gains the optional list.
- **Positional with a default**, so `new DrawWarning(code, message)` becomes
  `new Advisory(code, message)` at every existing call site with no other edit.
- Wire form for this command's advisory:

  ```json
  { "code": "protectScoringTeam.memberSkippedWithdrawn",
    "message": "Competitor #4 has withdrawn, so was not kept apart.",
    "subjects": [ { "kind": "competitor", "id": "<competitor id>" } ] }
  ```

  `id` is the one id on the wire not wrapped in `{value}` — it is a labelled
  tuple (`kind` + `id`), not an id record. `Kind` is a closed token, the
  `TeamClassificationConfiguration.Method` precedent; an unknown token reaching
  a client is a client defect, not a forward-compat branch.
- **`Message` is retained and stays names-free.** Two reasons: it is the
  *persisted* audit record for draw warnings (`PhaseDrawn.Warnings` is
  `IReadOnlyList<Advisory>?` on the event, `CompetitionEvents.cs:119`, and
  `tests/Soarscore.Domain.Tests/BackToBackWarnTests.cs:177` asserts
  `result.Advisories.Should().Equal(result.Value.Warnings!)` — one type, two
  roles); and it keeps `curl`, the log and the acceptance tests
  self-explanatory. For `memberSkippedWithdrawn` it is a fallback the UI may
  ignore.
- **Equality trap:** a `record` with an `IReadOnlyList` member compares that
  member by reference, so two separately-constructed advisories with equal
  subjects are *not* equal. Draw advisories carry `null` subjects and still
  compare by value (which is why `ShouldMinimaWarnTests`' `Should().Equal(...)`
  assertions survive unchanged). New tests assert `Code` and `Subjects`
  **contents**, never whole-object equality on a subject-bearing advisory.

#### Domain decision result type

In `src/Soarscore.Domain/Competitions/Teams.cs` (beside the team records and
`ProtectedPair`; `Competition.cs` is already ~3,440 lines):

```csharp
public sealed record ProtectScoringTeamDecision
{
    public required ProtectionGroupId GroupRef { get; init; }

    public required ImmutableArray<CompetitionEvent> Events { get; init; }
}
```

- `GroupRef` is carried explicitly because the no-op emits no
  `ProtectionGroupDefined` to read an id from; it is the id the handler returns
  either way.
- `Events` is `required` and always assigned — `[]` for a no-op. Never a
  defaulted `ImmutableArray` (the `DrawPhase.cs:14-20` trap: a default struct
  throws on enumeration).
- Advisories are **not** on the decision record. They ride
  `Result<T>.Advisories` (`Result.cs:69,76`), the single channel the endpoint
  already renders; putting them on both would be a second source of truth.

Event ordering, fixed by the decide:

1. **`ProtectionGroupDefined` first, at most once**, with
   `Group.Id == decision.GroupRef` and
   `Group.ScoringTeamRef == teamRef`. On a top-up there is no define event.
2. **Then one `ProtectionGroupMemberAdded` per live member missing from the
   group**, in ascending `CompetitorNumber` order (competitor numbers are never
   reused — `Competition.cs:963-972`). Canonical order makes the event sequence
   independent of the order memberships were assigned in.
3. **Never** a `ProtectionGroupMemberRemoved`, and never a duplicate
   `(CompetitorRef, GroupRef)`.
4. No-op: `Events = []`.

#### Exact decide validation order and defect codes

`Competition.ProtectScoringTeam(ScoringTeamId teamRef, ProtectionGroupId
newGroupId, DateTimeOffset at)` — defect-chain style, first failure wins:

| # | Check | Code | Path | Message |
|---|-------|------|------|---------|
| 1 | `ProtectionNotFrozen("protectScoringTeam")` (`:3437-3442`) | `protectScoringTeam.drawExists` | `$.competitionId` | `Protection membership is frozen once a phase has been drawn; reject the draw first.` (shared helper's message — do not fork it) |
| 2 | a `ScoringTeam` with `teamRef` exists | `protectScoringTeam.teamNotFound` | `$.teamRef` | `No scoring team with this id in this competition.` |
| 3 | resolve the linked group `FirstOrDefault(g => g.ScoringTeamRef == teamRef)` | — | — | — |
| 4 | build candidates from `ScoringTeamMemberships` where `TeamRef == teamRef`, joined to `Competitors`, ordered by `CompetitorNumber`; split live / withdrawn / unresolved | — | — | — |
| 5 | `live` is non-empty | `protectScoringTeam.noLiveMembers` | `$.teamRef` | `This scoring team has no live members to keep apart.` |
| 6 | `missing` = live − current members of the linked group (all live, when there is no group yet) | — | — | — |
| 7 | advisories for withdrawn members **not already in the linked group** | `protectScoringTeam.memberSkippedWithdrawn` | — (advisory) | `Competitor #<n> has withdrawn, so was not kept apart.` (fallback text; the subject carries the competitor id — §Advisory shape) |
| 8 | linked group exists and `missing` is empty | success, `Events = []`, `GroupRef = linked.Id` | — | — |
| 9 | no linked group | `GroupRef = newGroupId`; events = define + adds | — | — |
| 10 | linked group exists, `missing` non-empty | `GroupRef = linked.Id`; events = adds | — | — |

Notes that close the ambiguities:

- **The freeze gate is first**, matching `AddProtectionGroupMember`
  (`Competition.cs:3292`): a frozen competition refuses the same way whatever
  the team state, including a would-be no-op (D5).
- **`noLiveMembers` is literal D4**: a team whose members have all withdrawn is
  refused even if a linked group already exists. The statement is "a team with
  no live members is refused", and a success for such a team would report work
  it cannot do. The group is untouched either way.
- **The team-existence check is the decide's own**, not the `ScoringTeamFound`
  helper: that helper hardcodes `assignTeamMembership.teamNotFound`
  (`Competition.cs:3412-3415`) and would emit the wrong code. The new check must
  produce `protectScoringTeam.teamNotFound`, message
  `No scoring team with this id in this competition.`, path `$.teamRef`.
- **`live`** = membership whose competitor exists and `WithdrawnAt is null`.
  **`withdrawn`** = competitor exists and `WithdrawnAt is not null`.
  **`unresolved`** = membership whose competitor is absent. That is impossible
  through `AssignScoringTeamMembership`, which calls `CompetitorFound`
  (`Competition.cs:3246-3247`); a corrupt stream must not make the decide throw,
  so an unresolved membership is treated as not live and produces **no**
  advisory. Do **not** call `CompetitorNotWithdrawn` here: it uses
  `Competitors.Single(...)` (`:3427-3430`) and assumes existence.
- **Advisory scope**: only withdrawn members that are *not already members* of
  the linked group. A member who withdrew after being protected was kept apart
  once and is ignored by `DeriveProtectedPairs` now; saying "was not kept apart"
  about them would be false. A withdrawn member who is a non-member yields the
  advisory on **every** press (including a no-op) — that is the only way the UI
  can keep explaining why they are missing. Each advisory carries exactly one
  subject: `new AdvisorySubject("competitor", member.CompetitorRef.Value)`.
- **A no-op still carries the same advisories** (settled 2026-10-20). D1's
  "nothing missing is a clean no-op" means no events, not no explanation, and
  the advisory set is a function of state alone: it is the withdrawn team
  members that are not in the linked group. A run that appends and a run that
  does not must answer identically for an identical state, and the press result
  must agree with the per-member line the UI derives from its re-read. The
  handler still skips `AppendAsync`.
- **`Failure` carries no advisories** (`Result.cs:79-80` forces empty), so a
  refusal — including the `noLiveMembers` refusal, which the all-withdrawn state
  reaches — drops the skipped-member list. The UI can still see withdrawals on
  the roster; this is accepted.

#### Derived-name algorithm

Private on `Competition` (beside `ProtectionNotFrozen`):

```
baseName = team.Name + " (team)"           // team.Name verbatim: NameNotBlank
                                           // only rejects whitespace-only (:3401-3404)
free(n)  = no ProtectionGroups entry equal under StringComparison.OrdinalIgnoreCase
           // same rule as DefineProtectionGroup (:3226)
if free(baseName) → baseName
else n = 2, 3, … first n with free(baseName + " " + n)
```

- The suffix is the **smallest free integer ≥ 2**, re-derived from the base each
  time; numbering does not continue from the size of the team or reuse gaps.
- No cap on `n` and no `nameTaken` failure: the loop terminates because
  `ProtectionGroups` is finite. A fixed cap would invent a failure mode D3 does
  not have.
- Collision checking is case-insensitive and **only against protection groups**,
  matching `DefineProtectionGroup`; a scoring team with the same name is
  irrelevant (`Competition.cs:3200-3202`).
- The name is derived **only when creating**. An existing linked group is found
  by `ScoringTeamRef`, never by name (D2).

#### Fold change to `ProtectionGroup` / `ProtectionGroupDefined`

- `ProtectionGroup` gains one property:

  ```csharp
  public ScoringTeamId? ScoringTeamRef { get; init; }
  ```

  **Nullable and not `required`** — old `protectionGroupDefined` payloads omit
  the property and must deserialise to `null`; System.Text.Json enforces
  `required` members and would throw otherwise.
- `ProtectionGroupDefined(ProtectionGroup Group, DateTimeOffset At)` already
  carries the whole record (`CompetitionEvents.cs:284-286`); **its shape does
  not change**. The fold `Apply(ProtectionGroupDefined)` stores the record as-is
  (`Competition.cs:787-788`) — **no fold change**. The generic replay switch
  (`:892`, the `ProtectionGroupDefined` arm; the switch opens at `:868`) is
  unchanged.
- **No new event type, no `[JsonDerivedType]`, no `SoarscoreEventTypes.All`
  line, no `MartenConfig`/`FisherConfig` change.**
- Event JSON omits the null (`EventJson.cs:52-57`), so unlinked groups' stored
  payloads are byte-identical to today; a linked group gains
  `"scoringTeamRef":{"value":"…"}`.

#### Roster read (`GET /competition-teams`)

`ProtectionGroupRosterView` becomes

```csharp
public sealed record ProtectionGroupRosterView(
    ProtectionGroupId GroupRef,
    string Name,
    ScoringTeamId? ScoringTeamRef,
    ImmutableArray<CompetitorId> Members);
```

and the projection at `GetTeamRosters.cs:70-79` passes `group.ScoringTeamRef`.
Member ordering stays `OrderBy(c => c.Value)`. `GET /competition` needs no
change: `CompetitionView` carries the folded aggregate
(`GetCompetition.cs:21`), so the field is serialised automatically.

#### What the handler does

`ProtectScoringTeamHandler(IEventStore, IClock, ICurrentUser)`:

1. `CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, ct)`;
   propagate failure.
2. `var groupId = ProtectionGroupId.New();`
3. `var decision = competition.ProtectScoringTeam(command.TeamRef, groupId, clock.UtcNow);`
   propagate failure (defects intact, `DefineProtectionGroup.cs:30-34`).
4. **If `decision.Value.Events.IsEmpty`, return
   `Result<ProtectionGroupId>.Success(decision.Value.GroupRef, decision.Advisories)`
   without calling `AppendAsync`** — a no-op must not spend
   `ExpectedVersion.Exact`.
5. Otherwise a **single** `AppendAsync(command.CompetitionRef.Value,
   ExpectedVersion.Exact(version), currentUser.Actor, decision.Value.Events, ct)`
   (`IEventStore.cs:74-79`; multi-event precedent `LinkSignIn.cs:270-286`);
   propagate append failure.
6. Return `Result<ProtectionGroupId>.Success(decision.Value.GroupRef,
   decision.Advisories)` — the same expression on both success paths
   (`DrawPhase.cs:66-72` is the advisory-propagation template).

The minted id is unused on a top-up. That is the settled signature (the handler
mints the id); it costs one `Guid.CreateVersion7()` and nothing else.

### Work items

Sequencing: WI-1 first (it touches every later file), then WI-2, then WI-3;
WI-4 and WI-5 need WI-2 (WI-4 optionally after WI-3); WI-6 needs WI-3; WI-7
last, but in the same story before completion (house rule 7). Take the story
into `in-progress/` before code (board rule 3).

---

**WI-1 — Rename `DrawWarning` → `Advisory`, and give it the optional subject
list (mechanical; no behaviour change).**

- `src/Soarscore.Domain/Competitions/CompetitionEvents.cs:104` (the record) and
  `:119` (`PhaseDrawn.Warnings`); keep the record in this file — the gesture is
  the rename and the added property, not a move. The record becomes
  `Advisory(string Code, string Message, IReadOnlyList<AdvisorySubject>? Subjects = null)`
  and `AdvisorySubject(string Kind, Guid Id)` lands beside it (§Advisory shape).
  The defaulted positional keeps every existing `new DrawWarning(code, message)`
  call site compiling as `new Advisory(code, message)`.
  `src/Soarscore.Domain/Result.cs:45,69,76`;
  `src/Soarscore.Domain/Competitions/Competition.cs:463,1359,1587,1648,1674,1835,1879,1886,1924,1940,1966`;
  the comment at `src/Soarscore.Domain/Scoring/ScoringResultTypes.cs:152`.
- Tests: `tests/Soarscore.Acceptance.Tests/Support/ApiClient.cs:40,52`,
  `tests/Soarscore.Acceptance.Tests/Steps/PrescribingADrawSteps.cs:173`,
  `tests/Soarscore.Acceptance.Tests/Support/Gliderscore/ReplayDriver.cs:1814,1815,1834`,
  `tests/Soarscore.Application.Tests/CompetitionEventJsonTests.cs:326`.
- Do **not** edit `kanban/completed/turn-around-window-score-validation.md:202,253`
  (historical record, board rule 5). Update only live C# comments.
- Tests that prove it: the existing advisory behaviour suites are the proof of
  no behaviour change — `tests/Soarscore.Domain.Tests/ShouldMinimaWarnTests.cs`
  (esp. `:120,142,274-275`), `BackToBackWarnTests.cs:152-195`,
  `PerTaskGroupSizesDecideTests.cs:152-178`,
  `tests/Soarscore.Application.Tests/Commands/Competitions/DrawPhasePropertyTests.cs:106,163`,
  and the acceptance `PrescribingADrawSteps` envelope assertions (`:165-186`).
  They must pass **unchanged** apart from the type name.
- New assertions for the added property (extend
  `tests/Soarscore.Application.Tests/CompetitionEventJsonTests.cs` beside `:326`):
  a draw advisory's **event** JSON is byte-identical to before — `Subjects` is
  absent, not `[]`; a hand-written old-shape `PhaseDrawn` payload with no
  `subjects` deserialises to `null` and re-emits unchanged; and an advisory with
  a subject round-trips `{"kind":"competitor","id":"…"}`. The **API** response
  path is asserted separately (WI-6): the envelope's warning carries
  `"subjects": null` for a draw advisory and the subject list for this command's.
- Validate: `grep -rn "DrawWarning" src tests --include="*.cs"` → no hits (the
  `--include` keeps `bin/`/`obj/` binaries out); `dotnet build
  Soarscore.sln` (0 warnings — `TreatWarningsAsErrors` is on,
  `Directory.Build.props:7`); full suite green.

---

**WI-2 — Domain: the field, the decision type, the decide, the name derivation.**

- `src/Soarscore.Domain/Competitions/Teams.cs`: add
  `ScoringTeamId? ScoringTeamRef` to `ProtectionGroup` (`:86-91`) and
  `ProtectScoringTeamDecision` after `ProtectedPair` (`:144-158`); add
  `using System.Collections.Immutable;` if absent.
- `src/Soarscore.Domain/Competitions/Competition.cs`: add the decide after
  `RemoveProtectionGroupMember` (`:3311-3325`) and the private name helpers near
  `ProtectionNotFrozen` (`:3432-3442`), exactly as §Design specifies. No change
  to `Apply`, the generic switch, `DeriveProtectedPairs`, `DefineProtectionGroup`
  or the add/remove decides.
- Tests (new) `tests/Soarscore.Domain.Tests/ProtectScoringTeamDecideTests.cs`.
  `TeamsDecideTests`' fixtures (`UndrawnF3J`/`DrawnF3J`, `WithScoringTeam`,
  `WithProtectionGroup`, `:24-81`) are `private static` and **cannot be reused**
  by another class: either promote them to a shared internal helper (this edit
  to `tests/Soarscore.Domain.Tests/TeamsDecideTests.cs` is part of WI-2) or
  rebuild the equivalent fixtures in the new file in the same style. Prefer the shared helper if the fixtures move
  cleanly; otherwise copy the style. Then see §Test coverage for the full list.
- Tests (extend) `tests/Soarscore.Domain.Tests/TeamsFoldTests.cs`: a
  `ProtectionGroupDefined` carrying `ScoringTeamRef` folds the link; one without
  it folds `null`.
  `tests/Soarscore.Domain.Tests/TeamsEventJsonTests.cs`: linked round-trip;
  unlinked JSON unchanged; **old-shape literal payload** (hand-written JSON with
  no `scoringTeamRef`) deserialises to `null` and re-emits without the field.
- Validate: `dotnet test tests/Soarscore.Domain.Tests --filter
  "FullyQualifiedName~ProtectScoringTeam|FullyQualifiedName~Teams"`.

---

**WI-3 — Application + API: command, handler, DI, policy, route, roster view.**

- New `src/Soarscore.Application/Commands/Competitions/ProtectScoringTeam.cs`
  (record + handler per §Design; header comment cites this story).
- `src/Soarscore.Api/Composition.cs`: `AddScoped` beside the protection handlers
  (`:168-178`, after `:173`).
- `src/Soarscore.Application/Auth/CommandPolicyTable.cs`: one `OrganiserPolicy`
  row in the team block (`:75-83`).
- `src/Soarscore.Api/Commands/Commands.cs`:
  `app.MapCommand<ProtectScoringTeam, ProtectionGroupId>("/protect-scoring-team");`
  in the team block (`:56-63`, after `:61`).
- `src/Soarscore.Application/Queries/Competitions/GetTeamRosters.cs`: the view
  field and projection (§Design).
- Tests (new)
  `tests/Soarscore.Application.Tests/Commands/Competitions/ProtectScoringTeamCommandHandlerTests.cs`
  — see §Test coverage. Add an `AppendCallCount` (and its increment) to the
  shared `tests/Soarscore.Application.Tests/Shared/Competitions/TestDoubles.cs:24-57`
  so "one append" and "no append on a no-op" are directly observable.
  `FakeEventStore` has no append-failure hook: the append-failure test copies
  the private `StaleReadEventStore` pattern already used in the Competitions
  test files rather than inventing a hook.
- Tests (extend)
  `tests/Soarscore.Application.Tests/Queries/Competitions/GetTeamRostersHandlerTests.cs`:
  a linked group carries `ScoringTeamRef`, a manual group carries `null`, and the
  linked group's members are exactly the live team members.
- Automatic gates: `tests/Soarscore.Architecture.Tests/HandlerRegistrationTests.cs`
  (route must resolve; floor 60 still holds) and
  `tests/Soarscore.Architecture.Tests/PolicyTableTotalityTests.cs` (row
  required; floor 44).
- Refresh the two live-count comments the new surface invalidates — keep the
  floors, correct the claims to **49 commands / 23 queries**:
  `HandlerRegistrationTests.cs:75-80` (says 48 commands / 23 queries as of
  2026-10-19) and `PolicyTableTotalityTests.cs:53-55` (says 42 commands / 16
  queries). They already disagree with each other; both say to re-check when
  `Commands.cs`/`Queries.cs` grows (smaller-items.md item 7), and this story
  grows `Commands.cs` by one.
- Validate: `dotnet test tests/Soarscore.Application.Tests` and
  `dotnet test tests/Soarscore.Architecture.Tests`; then `dotnet test
  Soarscore.sln --filter "Category!=Storage"`.

---

**WI-4 — Store-backed proof (both backends): the link survives serialisation.**

- Extend the abstract `tests/Soarscore.Infrastructure.Tests/TeamsEventStoreTests.cs`
  (`:30-254`) with one fact: append a `CompetitionCreated` +
  `ProtectionGroupDefined` whose group carries `ScoringTeamRef` + one
  `ProtectionGroupMemberAdded`; read the stream back and assert the link is
  present on `ProtectionGroupDefined.Group.ScoringTeamRef` and on the folded
  aggregate. Both subclasses (`:257-261`) inherit it, so it runs on PostgreSQL
  (`Category=Storage`) and SQLite.
- No registration change: the event type and alias already exist
  (`SoarscoreEventTypes.cs:111`; both configs read the table). If a new event
  type is ever introduced instead, it needs exactly one line in
  `SoarscoreEventTypes.All` (`src/Soarscore.Infrastructure/SoarscoreEventTypes.cs:36`)
  — which both `MartenConfig.cs:43` and `FisherConfig.cs:57` read — and this
  test extended to round-trip it.
- Validate: `dotnet test tests/Soarscore.Infrastructure.Tests` (SQLite in the
  fast loop; PostgreSQL with `--filter "Category=Storage"` and Docker).

---

**WI-5 — CsCheck property tests for the named invariants.**

- New `tests/Soarscore.Domain.Tests/ProtectScoringTeamPropertyTests.cs`; see
  §Property invariants (PT-1…PT-7). Generators build a competition through the public
  decides/`Apply` (the `TeamsDecideTests` fixture style), with a small name
  alphabet so collisions are frequent (including `"<team> (team)"` and
  `"<team> (team) 2"` in mixed case).
- Validate: `dotnet test tests/Soarscore.Domain.Tests --filter
  "FullyQualifiedName~ProtectScoringTeamPropertyTests"`; iter ≥ 100 for the
  cheap invariants, 50 for the collision/determinism ones.

---

**WI-6 — BDD acceptance on both stores.**

- New scenario in `tests/Soarscore.Acceptance.Tests/Features/ScoringTeams.feature`
  and steps in `tests/Soarscore.Acceptance.Tests/Steps/ScoringTeamsSteps.cs`
  (the file already owns the team fixtures, `:159-182`). Scenario below.
- Assertions use `ApiClient.PostCommandWithWarningsAsync` (`ApiClient.cs:40-57`)
  for the envelope, `GET /competition` (`ScoringTeamsSteps.cs:486`) and
  `GET /competition-teams` for the link, `/draw-diagnostics` for separation
  (`:262-279`), and `/competition-event-log` (route `Queries.cs:40`, view
  `GetCompetitionEventLog.cs:35-51`)
  to prove the no-op appended nothing. Add one Then that reads
  `/openapi/v1.json` and asserts the path exists (precedent:
  `ServingTheTapeCatalogueSteps.cs:57-60`).
- Scenario: *"Protecting a scoring team keeps its live members apart and tops up
  as the team grows"* — 18 F5J competitors (MinPerGroup 6 → 3 groups), team
  **Kahu** with competitors 1 and 2; competitor 4 is assigned to Kahu then
  withdraws; first press creates the group with 1 and 2 and one advisory of code
  `protectScoringTeam.memberSkippedWithdrawn` whose subject id is competitor 4's
  id (the BDD step asserts the envelope's `code` and `subjects`, not the wording
  — the UI owns the words); a second press returns the same group id and leaves
  the competition stream length unchanged; competitor 3 joins Kahu and a third
  press
  adds only 3; the draw for 4 rounds produces no Kahu pair in a group and
  `/draw-diagnostics` is empty; pressing again after acceptance is refused with
  `protectScoringTeam.drawExists` (400) and changes nothing.
- Write the steps fresh: do **not** reuse `ResolveGroupIdAsync`'s
  `group.CompetitorRefs.Should().HaveCount(_competitors.Count)` — that scenario
  has one group holding all 18; this one has 3 groups of 6 and asserts
  separation, not group size.
- **Step-binding collision:** `AcceptingTheDrawSteps.cs:154` already binds
  `^competitor (\d+) withdraws from the competition$`. Use distinct step text
  for this scenario (e.g. *"competitor N withdraws before the draw"*) or hoist
  the binding to a shared step file; do not duplicate the attribute.
- Validate: `SOARSCORE_TEST_STORE=sqlite dotnet test
  tests/Soarscore.Acceptance.Tests --filter "FullyQualifiedName~ScoringTeams"`
  and the same with `SOARSCORE_TEST_STORE=postgres` (CLAUDE.md's one-store-per-run
  rule).

---

**WI-7 — Docs and board hygiene (approved gesture only).**

- `docs/soaring-domain-class-diagram.md:84-87`: add
  `+scoringTeamId? scoringTeamRef` to `ProtectionGroup`. Nothing else in
  `/docs`: no glossary entry (D7, glossary `:37-39` unchanged), no
  `docs/aggregate-roots.md` change (it does not enumerate team fields), no
  `docs/users.md` / NFR change (§Cross-reference).
- No `CLAUDE.md` repository-map/count change: no new aggregate, concept or
  project.
- `src/Soarscore.Api/wwwroot/integrators-guide.html` is already stale (it omits
  `/configure-back-to-back-policy` and the pilot-group commands). Do **not**
  patch it here; add a `[ ]` entry to `kanban/tech-debt.md` to regenerate the
  endpoint map so this story does not add a second kind of drift.
- On completion: move this story to `completed/`, set the header, re-point every
  citation (board rule 2's stale-citation sweep), and unblock the UI story —
  which lives in the other repo and is **not** edited from here. The unblocking
  note back to the UI must state the three things its plan does not anticipate:
  the OpenAPI component rename (`DrawWarning` → `Advisory`, so
  `Schema<'DrawWarning'>` in `DrawPage.tsx:83` and the `warnings?` reference in
  `schema.d.ts` must be updated on regeneration); the advisory contract — the
  skipped-member code carries the member's competitor id as a `subjects[].id`,
  so the UI renders its own wording with the name from its existing
  `nameOf` map (`ScoringTeamsPanel.tsx:79`) rather than the engine's
  `Competitor #n` fallback, and `Warning` in `src/api/client.ts:19-22` gains the
  optional `subjects` list; and that `protectScoringTeam.teamNotFound` answers
  **400**, not 404. It must also say that decision 5 **changes** the UI story's
  current assumption that advisories are rendered from `warning.message`
  verbatim and never switched on: for this code the UI must render its own
  wording from `code` + `subjects[].id`.
- Run `graphify update .` (CLAUDE.md graphify rules) after the code lands.
- Validate: docs diff is exactly the one field; `grep -rEoh
  'kanban/(backlog|in-progress|completed|blocked)/[A-Za-z0-9._-]+\.md' …`
  sweep clean (CLAUDE.md "Working the board" 2).

### Property invariants (CsCheck)

Named at planning (CLAUDE.md testing approach). All are stated over a
competition built through the real decides, with no phases unless stated.
`P` = a successful `ProtectScoringTeam` returning decision `d`; `fold` applies
`d.Events` to the input state.

1. **PT-1 Idempotence.** For any state where a press succeeds, applying
   `d.Events` and pressing again yields `Events.IsEmpty`, the same `GroupRef`,
   the same advisories, and a folded aggregate whose
   `ProtectionGroups`/`ProtectionGroupMemberships`/`ScoringTeamMemberships` are
   unchanged. (Two presses cannot create two groups.)
2. **PT-2 Monotone top-up.** For any pair of states `S`, `S'` where `S'` is
   reached from `S` by team-membership edits (`AssignScoringTeamMembership` /
   `ClearScoringTeamMembership`) and/or competitor withdrawal **and the press
   succeeds in both states**, the linked group's member set after pressing in
   `S'` is a **superset** of its member set after pressing in `S`. No sequence of
   presses ever removes a protection membership; no
   `ProtectionGroupMemberRemoved` is ever emitted. States where a press is
   refused — `noLiveMembers`, in particular, which `ClearScoringTeamMembership`
   and withdrawal can reach — are outside the quantifier: a refusal returns no
   decision, so there is no post-press member set to compare. A withdrawal never
   removes a protection membership.
3. **PT-3 Live-member coverage.** After any successful press,
   `{m ∈ group | m is live} ⊇ {m ∈ team | m is live}`. For a *virgin* group
   (created by this command, no manual add/remove and no team edit since),
   equality holds. **Pair equivalence follows by construction**:
   `DeriveProtectedPairs` takes every unordered pair of a group's live members
   (`Competition.cs:1412-1431`), so the virgin group's contributed pair set is
   exactly all unordered pairs of live team members. Equality is **not** claimed
   after manual edits or team departures — those leave extra members by design
   (D1/D6); the invariant there is containment.
4. **PT-4 Determinism.** For a fixed logical state and `teamRef`, the decision is
   invariant under permuting the order of `ScoringTeamMemberships`,
   `ProtectionGroups`, `ProtectionGroupMemberships` and `Competitors` arrays;
   and repeated calls on the same state produce the same name, the same event
   kinds in the same (competitor-number) order, and the same advisories. The
   minted `newGroupId` is an input, so on a create the `GroupRef`/define id
   track it.
5. **PT-5 Name freshness and shape.** When a press creates a group, its name is
   `"{team} (team)"` or `"{team} (team) {n}"` for an integer `n ≥ 2`; it is not
   equal (`OrdinalIgnoreCase`) to any pre-existing protection-group name; and
   the suffix is the smallest free `n` (absent when the base is free).
6. **PT-6 Event well-formedness.** Every event is either
   `ProtectionGroupDefined` (at most one; first; `Group.Id == d.GroupRef`;
   `Group.ScoringTeamRef == teamRef`) or `ProtectionGroupMemberAdded`
   (`GroupRef == d.GroupRef`, member live, no duplicate pair); there are no
   other event kinds; `Events.Length ≤ 1 + live members`; and a top-up contains
   no define.
7. **PT-7 Subject correctness.** After any successful press, every advisory
   carries code `protectScoringTeam.memberSkippedWithdrawn` and exactly one
   subject whose `Kind == "competitor"` and whose `Id` is the competitor id of a
   withdrawn team member that is not a member of the linked group; the advisory
   id set equals exactly that member set (no extra, no missing, no duplicate);
   and when that set is empty the press produces **no** advisories at all. No
   advisory of any other code is produced by this command.

Not property-tested (example-tested instead): the freeze gate is a two-state
condition (drawn/accepted), and `noLiveMembers`/`teamNotFound` are single-path
refusals — see §Test coverage.

### Test coverage plan

**Domain decide — new `tests/Soarscore.Domain.Tests/ProtectScoringTeamDecideTests.cs`**

- First press creates: exactly one `ProtectionGroupDefined` first, then one add
  per live member; `Group.ScoringTeamRef == teamRef`; name `"Kahu (team)"`;
  `GroupRef` is the supplied id; adds ordered by competitor number.
- Second press: `Events` empty, same `GroupRef`, membership unchanged.
- Top-up: assign a new member, press → exactly one add; group/name unchanged.
- Never removes: clear a member from the team, press → no removal event, the
  old membership stays; live coverage still holds.
- Withdrawn member skipped: advisory `protectScoringTeam.memberSkippedWithdrawn`
  carrying exactly one subject `("competitor", <that competitor id>)`, with the
  fallback message naming `Competitor #n`; the withdrawn member is absent from
  memberships. Assert `Code` and `Subjects` contents, not whole-object equality
  (§Advisory shape).
- Withdrawn member already in the group: **no** advisory (the "not skipped" case).
- Empty team and all-withdrawn team: `protectScoringTeam.noLiveMembers`, even
  when a linked group exists (D4's literal rule).
- Unknown team: `protectScoringTeam.teamNotFound`, `$.teamRef`.
- Drawn **and** accepted phase: `protectScoringTeam.drawExists`, including the
  already-fully-protected no-op case; rejected phase reopens (the
  `TeamsDecideTests:388-402` shape).
- Name collisions: base taken (different case) → `… 2`; base and 2 taken → 3;
  2 taken but base free → base; a manually defined unlinked group called
  `"Kahu (team)"` is **not** adopted (a new linked group is created).
- Existing linked group with a non-derived name (built by direct event fold) is
  found by link and topped up, not redefined.
- A member who is also in another protection group is added (multi-group is
  legal, owner decision 3).
- A membership whose competitor is absent from `Competitors` (hand-built event
  fold) is ignored as not live and produces no advisory (the corrupt-stream
  guard).
- Advisories are ordered by competitor number and are identical on a no-op: the
  set is state-derived, so a press that appends nothing still reports the
  withdrawn non-members (PT-1, PT-7).
- Every failure path returns no decision, so no events exist to append.

**Fold / JSON**

- `TeamsFoldTests`: linked `ProtectionGroupDefined` folds
  `ScoringTeamRef`; unlinked folds `null`.
- `TeamsEventJsonTests`: linked round-trip byte-for-byte and the link survives;
  **old-shape payload without `scoringTeamRef`** deserialises to `null` and
  re-emits byte-identically; an unlinked group's JSON is unchanged from the
  old shape (null omitted).
- `tests/Soarscore.Domain.Tests/DrawProtectionPropertyTests.cs` holds the
  existing decide-level protection tests that corroborate PT-3's corollary —
  a protected pair is never co-grouped (`:211-266`), groups union and dedup, and
  a withdrawal drops a member. The **all-pairs** derivation itself is read from
  `DeriveProtectedPairs` (`Competition.cs:1412-1431`), not asserted by an
  existing test; PT-3 asserts the member-set containment, and pair equivalence
  follows from the derivation.

**Application handlers — new `ProtectScoringTeamCommandHandlerTests.cs`**

- First press: `AppendCallCount == 1`, the stream grows by define + N adds,
  result value is the group id.
- Second press: `AppendCallCount` unchanged (still 1), stream length unchanged,
  same id — the no-op does not spend a version.
- Top-up: one append containing exactly the missing adds.
- Advisory propagation: `result.IsSuccess`; the result's advisories carry code
  `protectScoringTeam.memberSkippedWithdrawn` and the skipped member's competitor
  id as a `("competitor", …)` subject.
- Defect propagation: `teamNotFound`, `noLiveMembers`, `drawExists` intact;
  unknown competition → `competition.notFound`.
- Append failure propagates (the fake's `concurrencyConflict` path is enough).

**Query**

- `GetTeamRostersHandlerTests`: after a protect press and a manual group, the
  view carries `ScoringTeamRef` on the linked group and `null` on the manual
  one; the linked group's members equal the live team members; ordering
  unchanged. `GET /competition` needs no query test — `CompetitionView` carries
  the aggregate (`GetCompetition.cs:21`) — but the BDD scenario asserts it on
  the wire.

**Policy and registration**

- `PolicyTableTotalityTests` and `HandlerRegistrationTests` are the totality
  gates; both pass by virtue of WI-3's two one-line additions (no floor change:
  60 and 44 still hold for one more message). WI-3 also refreshes the two
  live-count comments (`HandlerRegistrationTests.cs:75-80`,
  `PolicyTableTotalityTests.cs:53-55`) — they are claims this change falsifies.

**Store-backed**

- `TeamsEventStoreTests` (WI-4) on both fixtures: the linked payload survives
  and replays. **No new event type** — so no `SoarscoreEventTypes` line and no
  `MartenConfig`/`FisherConfig` change. If that decision is reversed, the alias
  goes in the single table (`src/Soarscore.Infrastructure/SoarscoreEventTypes.cs:36`)
  that both configs read (`MartenConfig.cs:43`, `FisherConfig.cs:57`), and this
  test must grow a round-trip for it.

**BDD**

- The WI-6 scenario, run once with `SOARSCORE_TEST_STORE=sqlite` and once with
  `postgres`. It covers create, advisory, no-op (event-log length), top-up,
  both reads, draw separation, and the post-acceptance refusal.

### Risks / traps

1. **`ProtectionGroup` is a `required`-property record.** The new field must be
   nullable and **not** `required`, or every pre-existing
   `protectionGroupDefined` payload throws on deserialisation (STJ enforces
   required members). `ScoringTeamId?` defaults to `null`.
2. **Two JSON paths, two null policies.** Events omit null
   (`EventJson.cs:52-57`); API responses include it (`Composition.cs:78-91`
   copies converters only). So the UI schema gains a nullable field on *every*
   protection group, not just linked ones, **and** `"subjects": null` on every
   draw advisory in a response — both additive but visible in the regenerated
   types.
3. **No new event registration — but the opposite is a runtime failure, not a
   compile error.** One alias table is read by both backends
   (`src/Soarscore.Infrastructure/SoarscoreEventTypes.cs:36`,
   `MartenConfig.cs:43`, `FisherConfig.cs:57`); a missing line fails on both
   stores at runtime
   (LADR-0001 §4.8). Extending `ProtectionGroupDefined` avoids the risk entirely.
4. **`CompetitorNotWithdrawn` assumes the competitor exists** — it uses
   `Competitors.Single(...)` (`Competition.cs:3427-3430`). The new decide joins
   with `FirstOrDefault` and treats an unresolved membership as not live; it
   must not call the helper.
5. **The draw field excludes withdrawn members.** `DeriveProtectedPairs`
   filters to the live field (`:1412-1431`), so adding a withdrawn member would
   be pointless and `AddProtectionGroupMember` refuses it (`:3295`). Hence
   skip + advisory, never failure for one withdrawal.
6. **`Result<T>.Success` advisory path.** Skipped members are a success with
   advisories, not a failure; `Failure` discards advisories
   (`Result.cs:79-80`). The no-op returns success **without** `AppendAsync`.
7. **OpenAPI does not describe the envelope.** `MapCommand` declares only
   `Produces<TResult>` (`EndpointRouteBuilderExtensions.cs:85-95`); clients see
   the bare `ProtectionGroupId` and must accept `{value, warnings}` — the
   existing draw-command limitation (`:17-22`), not new debt.
8. **`teamNotFound` is 400, not 404.** The suffix row requires a literal dotted
   `.notFound` (`EndpointRouteBuilderExtensions.cs:123-125`, `:164-177`); the
   sibling `assignTeamMembership.teamNotFound` is the precedent. Do not promise
   404 to the UI.
9. **`HandlerRegistrationTests` fails if the route has no DI registration**;
   the floor (60) does not need bumping for one route. `PolicyTableTotalityTests`
   fails without the table row; the pipeline would otherwise deny with a 500
   (`auth.policyMissing`).
10. **Concurrent presses.** Two organisers can both decide to create (each with
    its own minted id); `ExpectedVersion.Exact` lets one win and the loser gets
    `eventStore.concurrencyConflict` — never two linked groups. No retry loop
    (the `DrawPhase.cs:62-65` stance). A retry would find the link.
11. **Name derivation is an unbounded search.** It terminates because the set of
    names is finite; do not cap it (a cap invents `nameTaken`, which D3
    explicitly does not have). Use `OrdinalIgnoreCase` exactly as
    `DefineProtectionGroup` does.
12. **A defaulted `ImmutableArray<CompetitionEvent>` throws on enumeration.**
    The decision record must mark `Events` `required` and assign `[]` for a
    no-op (the `DrawPhase.cs:14-20` comment).
13. **Do not infer the link from the name**, and do not add a back-reference to
    `ScoringTeam`. D2's worked example (a manually created `"Kahu (team)"`) is
    a unit test in WI-2.
14. **Do not gate scoring-team commands.** `Assign`/`ClearScoringTeamMembership`
    must stay ungated (teams-mvp decision 6,
    `kanban/completed/teams-mvp.md:77-83`). This command is gated because it
    writes *protection* membership, not because it reads a team.
15. **Withdrawal after protection needs no action.** Do not "clean up"
    memberships on withdrawal; `DeriveProtectedPairs` already ignores them, and
    a cleanup would be a destructive side effect D1 forbids.
16. **`GetCompetition` walking the aggregate is load-bearing.** Do not
    "optimise" it to a read model to expose the field; the field rides the fold
    for free (`GetCompetition.cs:21`).
17. **`/competition-teams` ordering.** Keep `OrderBy(m => m.CompetitorRef.Value)`
    in the roster projection (`GetTeamRosters.cs:70-79`) so the view stays
    deterministic; only add the field.
18. **`ProtectionGroup` equality changes.** The field participates in record
    equality; old payloads fold to `null` and compare equal to
    `new ProtectionGroup { Id, Name }`. Existing fold/JSON tests should need
    only the new assertions, not edits.
19. **`Advisory.Subjects` must be `IReadOnlyList<AdvisorySubject>?`, defaulting
    to `null`** — never a defaulted `ImmutableArray` (a default struct throws on
    enumeration: the `PhaseDrawn.Warnings` comment at
    `CompetitionEvents.cs:111`), and never an eagerly-created empty array, which
    would serialise `"subjects":[]` on every draw advisory and falsify the
    event-path byte-identical claim. `null` is what `WhenWritingNull` omits; the
    API path does not apply that condition, so a response carries
    `"subjects": null` (additive). Second-order:
    a `record` with a list member compares that member by reference, so assert
    this command's advisories on `Code` and `Subjects` contents, not
    whole-object equality (§Advisory shape).
20. **The UI owns the skipped-member wording.** Do not "improve" the engine's
    fallback message into a name — the decide cannot resolve people — and do not
    add `IPeopleQuery` to the handler to enrich it. The id in the subject is the
    contract; the words are the client's (`explainCommand.ts`'s law), and the
    roster join the UI already holds supplies the name.

### Cross-reference (house rule 2)

- **`docs/users.md:36-48` (Organiser).** No new role or privilege: the command
  is contest setup, Organiser-only, exactly like `DefineScoringTeam` and
  `DefineProtectionGroup`. `users.md` unchanged.
- **`docs/non-functional-requirements.md`.** NFR-1/NFR-2: nothing here branches
  on a class — teams and protection are generic competition data. NFR-3: the
  engine returns an id and advisories, no reports/badges. NFR-4: the command
  never touches score capture; its freeze is the pre-existing protection
  lifecycle rule and it runs *before* a draw, so it cannot impose ordering.
  Unchanged.
- **Glossary `:37-39` (Protection Group).** A linked group is still "a
  competition-scoped named set of competitors kept apart" with draw-only
  meaning; `ScoringTeamRef` is provenance, not a concept (D7). No entry, no
  edit.
- **`kanban/deferred-decisions.md` §Teams `:426-440`.** No contradiction: this
  adds no rename/delete, no ongoing sync, no new classification behaviour. It is
  not the refused bulk fan-out (`kanban/completed/pilot-groups.md:139-143`): it
  creates one new thing with its parts, the `CreatePilotGroup(Name, Members)`
  shape — one intent, one append, one refusal.
- **`kanban/completed/teams-mvp.md` decision 6 `:77-83`.** Binding and
  honoured: protection-membership writes are refused while any live phase
  exists; this command writes protection membership, so it takes that gate
  (D5). Scoring-team commands remain ungated.
- **`teams-mvp.md` §Standing exclusions `:524-534`.** No team rename/removal, so
  a stored link cannot dangle; no new draw or classification policy; no
  officials/rosters. The link is the future rename hook, worth stating now (UI
  hand-over §Not requested).
- **`docs/rules/`.** Untouched: protection groups are a software draw
  arrangement, not a rule artefact (house rule 1). No rule is contradicted —
  separation is applied by the existing least-bad draw, unchanged.
- **`kanban/tech-debt.md`.** One entry added (WI-7): the integrators' guide
  endpoint map (`src/Soarscore.Api/wwwroot/integrators-guide.html`) is a
  hand-kept copy of the route list and was already stale before this story —
  it omits `/configure-back-to-back-policy` and the pilot-group commands, and
  now `/protect-scoring-team` as well. It is recorded, not patched here: the
  page is a documentation artefact, and the fix is to generate it or drop the
  list. The OpenAPI envelope gap itself predates this story and is documented
  on the mapping helper, so it is not repeated here.

### Out of scope (house rule 6 — do not silently absorb)

- **No rename or delete of teams or of protection groups.** They are not
  modelled (`teams-mvp.md` §Standing exclusions), so the link cannot dangle
  today. If rename lands later, the stored link is what lets a group follow its
  team.
- **No ongoing sync between team membership and protection membership.** That
  would make `Assign`/`ClearScoringTeamMembership` write protection membership
  and acquire a draw gate by the back door (decision 6). Top-up on demand; the
  UI renders reverse drift (D6).
- **No bulk setup command, and no fan-out over existing entities.** This is one
  compound intent for a new thing with parts, not a "set up the competition"
  batch (`pilot-groups.md:139-143`).
- **No `define-scoring-team { members[] }`.** Members stay one-per-command; the
  team exists before protection can be derived from it.
- **No removal path.** Never remove a protection member, never delete the linked
  group, no "unprotect this team".
- **No `alreadyProtected` / `nameTaken` codes** (top-up is idempotent; the name
  uniquifies) and no bespoke added/skipped result view (D8).
- **No change to `DefineProtectionGroup`'s no-gate behaviour** or to the
  add/remove codes and messages.
- **No draw-engine or diagnostics change.** `DeriveProtectedPairs`,
  `PhaseDraw`, `PrescribeDraw` and `/draw-diagnostics` are untouched; separation
  remains least-bad, never guaranteed.
- **No new event type, read model, projection or store registration.** The link
  rides `ProtectionGroupDefined`.
- **No move of `Advisory`** beyond the rename and the added `Subjects` property;
  no change to `PhaseDrawn.Warnings`' property name or the `{value, warnings}`
  envelope. No advisory gains a subject except this command's skipped-member
  one.
- **No `IPeopleQuery` enrichment of advisories, and no name in the engine's
  message** — the client owns the wording (decision 5).
- **No reverse-drift detection in the engine** ("kept apart but no longer on the
  team") — the UI derives it from the two reads (D6).
- **No UI work in this repo.** The SoarscoreUI story owns the panel, the
  `explainCommand` wording, `fakeEngine` and its tests; it stays blocked until
  this ships.
- **No change to `docs/aggregate-roots.md`, the glossary, `users.md`,
  `non-functional-requirements.md` or `CLAUDE.md`.** One approved class-diagram
  field only.

### Open questions

**None.** Both questions this story raised were settled with the owner on
2026-10-20: the advisory carries a competitor-id subject and the client owns the
wording (decision 5, with the engine's names-free fallback retained), and a no-op
reports the same advisories as a run that appended (§Further mechanics). The
design has no remaining ambiguity: the defect order, the code set, the
case-insensitive numbering, the event order, the fold shape, the handler's
no-append path and the store-registration decision are all fixed above against
existing patterns.

## Acceptance

- [x] `POST /protect-scoring-team { competitionRef, teamRef }` exists, is
      Organiser-only via its own `CommandPolicyTable` row, and answers with the
      group id.
- [x] First press creates one group with a derived, uniquified name and adds
      every live member; one append, so a refusal leaves the competition
      unchanged.
- [x] Second press tops up only what is missing; nothing is ever removed; an
      already-complete team succeeds without appending.
- [x] Withdrawn members are skipped with one advisory each, carrying the member's
      competitor id in `subjects`; a team with no live members is refused with
      no group created.
- [x] A live phase (drawn **or** accepted) refuses the whole command, including
      a would-be no-op, with no group created or changed.
- [x] `ProtectionGroup.ScoringTeamRef` is stored for a team-linked group and
      readable on both `GET /competition` and `GET /competition-teams`.
- [x] `DrawWarning` is renamed `Advisory` and gains the optional `Subjects` list.
      Draw advisories' **event** payloads are byte-identical (`subjects` absent,
      never `[]`; the existing warning suites pass unchanged apart from the type
      name). The `{value, warnings}` response envelope is unchanged in shape, but
      the OpenAPI advisory component renames and a draw warning in a response
      gains `"subjects": null`, so the UI must regenerate `schema.d.ts` and
      update `Schema<'DrawWarning'>` (`SoarscoreUI src/organise/DrawPage.tsx:83`).
- [x] Existing define/add/remove behaviour and codes are unchanged; OpenAPI
      regenerates and documents the new command and the link.
- [x] Class diagram updated per the approved docs gesture (house rule 7).

## Before starting

- Board rule 8: re-verify every citation above; they are claims, not facts.
- The UI story is the requirement of record. Read its §Hand-over,
  §Settled decisions and §Acceptance before planning.
- House rule 2 cross-check: confirm nothing here contradicts
  `kanban/completed/teams-mvp.md` decision 6 (scoring-team commands have no draw
  gate; protection membership edits do), `kanban/deferred-decisions.md` §Teams,
  or the Protection Group glossary entry.
- `DrawWarning`'s rename touches a completed story's code comments
  (`turn-around-window-score-validation.md`); completed stories themselves are
  historical record and must not be edited (board rule 5) — only code comments
  and live citations move.
- Rename scope is 24 occurrences in 8 C# files (2026-10-20 count), not 26 in 9;
  see §Verified engine facts.

## Delivery notes (2026-10-20)

The story is delivered. This section records what actually landed, where the
implementation diverged from the plan as written above, and what the UI story
must know. It is the "as built" half of the story (board rule 6: plans in
`completed/` describe the tree as built).

### What shipped

| Piece | Where |
|---|---|
| `Advisory` + `AdvisorySubject` (the rename and the optional subject list) | `src/Soarscore.Domain/Competitions/CompetitionEvents.cs:106,117`; `PhaseDrawn.Warnings` `:132`; `Result.cs:45,69,76` |
| `ProtectionGroup.ScoringTeamRef` (nullable, not `required`) | `src/Soarscore.Domain/Competitions/Teams.cs:101` |
| `ProtectScoringTeamDecision` | `src/Soarscore.Domain/Competitions/Teams.cs:178` |
| The decide | `src/Soarscore.Domain/Competitions/Competition.cs:3338`; the name helpers `:3563,3581`; the freeze gate `:3546` |
| The command and handler | `src/Soarscore.Application/Commands/Competitions/ProtectScoringTeam.cs` |
| DI, policy, route | `src/Soarscore.Api/Composition.cs:175`; `src/Soarscore.Application/Auth/CommandPolicyTable.cs:84`; `src/Soarscore.Api/Commands/Commands.cs:62` |
| The roster read | `src/Soarscore.Application/Queries/Competitions/GetTeamRosters.cs:33,75` |
| Tests | `tests/Soarscore.Domain.Tests/ProtectScoringTeamDecideTests.cs` (17 facts), `ProtectScoringTeamPropertyTests.cs` (PT-1…PT-7, CsCheck, 100 iterations), `tests/Soarscore.Application.Tests/Commands/Competitions/ProtectScoringTeamCommandHandlerTests.cs` (8 facts), `GetTeamRostersHandlerTests.cs`, `CompetitionEventJsonTests.cs`, `TeamsFoldTests.cs`, `TeamsEventJsonTests.cs`, `tests/Soarscore.Infrastructure.Tests/TeamsEventStoreTests.cs` (both backends), `tests/Soarscore.Acceptance.Tests/Steps/ProtectScoringTeamSteps.cs` + `Features/ScoringTeams.feature` |

No new event type, no fold change, no read model, no projection, no draw-engine
change, no new store registration — as planned.

### Where the implementation diverged from the plan

1. **The BDD steps live in a new file, not in `ScoringTeamsSteps.cs`** (WI-6).
   Reqnroll binds step regexes assembly-wide and a shared regex across two
   classes is an ambiguous match (the existing file's header says so), so the
   scenario's steps are a self-contained `ProtectScoringTeamSteps.cs`.
2. **The BDD fixture registers 19 competitors, not 18** (WI-6). One withdraws,
   so 18 are live and F5J's MinPerGroup 6 draws them to exactly three groups
   of six — the "3 groups of 6" the plan wanted, without a below-minimum
   group.
3. **The two live-count comments read 49 commands / 23 queries** (WI-3). 48
   `MapCommand` routes + the one bodiless `MapBodilessCommand` (the old
   comment counted the bodiless one explicitly; the refresh briefly lost it).
4. **The `$.teamRef` path in the defect table is not observable.** The decide
   builds the Defect with that path, but `Result.Failure(code, message)` drops
   the Defect — exactly as every sibling decide does (`DefineScoringTeam`,
   `AddProtectionGroupMember`). The client sees `title:
   "protectScoringTeam.teamNotFound"` in ProblemDetails, not a path. The
   house pattern was kept rather than diverging for one command.
5. **WI-1's grep now yields two hits**, both intentional and in the BDD
   steps (`"Advisory"` present, `"DrawWarning"` absent in the served OpenAPI
   document). No code reference to `DrawWarning` survives.
6. **Three property invariants were strengthened past the plan's wording**
   (post-implementation review): PT-2 now covers the *clear* and *withdraw*
   transitions as well as *add*; PT-6 now asserts "no other event kinds";
   PT-3's containment half is exercised against a pre-linked group that
   already holds a member who is not on the team (equality holds only for a
   virgin group).
7. **A `noLiveMembers` refusal drops the advisory list** — `Result.Failure`
   carries no advisories, so the all-withdrawn state answers with the refusal
   alone. Accepted at planning (§Design, "Failure carries no advisories").

### Citations that moved because this story changed the files

The plan's `file:line` citations were accurate at planning time. This story
moved the anchors in the files it touched; the ones that matter:

| Plan said | Now |
|---|---|
| `ProtectionNotFrozen` `Competition.cs:3437-3442` | `:3546-3551` |
| `CompetitorNotWithdrawn` `:3427-3430` | `:3536-3539` |
| `ScoringTeamFound` `:3412-3415` | `:3521-3524` |
| `NameNotBlank` `:3401-3404` | `:3510-3513` |
| the capture-policy "cannot read people" comment `:3351-3356` | `:3463-3465` |
| `ScoringTeamId` `Teams.cs:21` | `:23` |
| `ScoringTeam`/`ProtectionGroup`/`ScoringTeamMembership`/`ProtectionGroupMembership` `Teams.cs:74,86,101,114` | `:76,88,112,125` |
| `ProtectedPair` `Teams.cs:144-158` | `:155-169` |
| `DrawWarning` `CompetitionEvents.cs:104` | `Advisory` `:106` (and `AdvisorySubject` `:117`) |
| `PhaseDrawn.Warnings` `CompetitionEvents.cs:111,119` | `:125,132` |
| `ProtectionGroupDefined`/`ProtectionGroupMemberAdded` `CompetitionEvents.cs:284,292` | `:297,305` |
| policy table block `:75-83` | `:75-84` (the new row is `:84`) |
| routes `:56-63` | `:56-64` (the new route is `:62`) |
| DI block `Composition.cs:168-178` | `:168-179` (the new row is `:175`) |
| `GetTeamRosters.cs:30-33,41-43,70-79` | `:30-34,42-44,71-81` |
| floors `HandlerRegistrationTests.cs:81` / `PolicyTableTotalityTests.cs:55` | `:81` / `:58` |
| `TeamsEventStoreTests.cs:30-254`, subclasses `:257-261` | `:30-313`, subclasses `:316-320` |

### Reconciliation

- `kanban/deferred-decisions.md` §Teams gained one bullet (2026-10-20): the
  top-up-on-demand/no-removal-path non-decision, and why an ongoing sync
  would give the scoring-team commands a draw gate by the back door.
- `kanban/tech-debt.md` gained one bullet: the integrators' guide endpoint map
  is a hand-kept copy and was already stale before this story.
- `docs/soaring-domain-class-diagram.md` gained exactly one field
  (`+scoringTeamId? scoringTeamRef`) and one labelling note. No glossary,
  `aggregate-roots`, `users`, NFR or `CLAUDE.md` change — none was needed.
- `graphify update .` run.

### The note back to the UI story (SoarscoreUI `kanban/blocked/ss_protect-scoring-team.md`)

The engine has shipped. Four things that story's plan does not anticipate:

1. **The OpenAPI advisory component is renamed.** `DrawWarning` → `Advisory`
   (the type now carries advisories for a non-draw producer), so the UI must
   regenerate `schema.d.ts` and update `Schema<'DrawWarning'>`
   (`SoarscoreUI src/organise/DrawPage.tsx:83`) and the `warnings?` reference.
   `Warning` in `src/api/client.ts` gains the optional `subjects` list.
2. **The advisory contract is the CODE plus the SUBJECT, not the text.** The
   skipped-member advisory carries code
   `protectScoringTeam.memberSkippedWithdrawn` and the withdrawn member's
   competitor id as `subjects[0] = { "kind": "competitor", "id": "<uuid>" }`.
   The engine's `message` is a names-free fallback (`Competitor #n has
   withdrawn…`) — it CANNOT name a person (`Competition.cs` may not resolve
   people). **This reverses the UI story's "Advisories are rendered from the
   engine's `warning.message`; the UI never switches on an advisory code":**
   for this code the UI must render its own wording from `code` +
   `subjects[].id`, using the competitor-id → name map it already builds
   (`ScoringTeamsPanel.tsx:79`, with the `Competitor #n` fallback at `:101`).
3. **`protectScoringTeam.teamNotFound` answers 400, not 404** — the status
   mapping only catches a literal `.notFound` suffix, exactly like
   `assignTeamMembership.teamNotFound`. The other refusals are 400 too
   (`noLiveMembers`, `drawExists`).
4. **A no-op press still reports the same advisories.** The advisory set
   describes the team's *state* (which live members it cannot protect), not
   the delta that press caused, so two consecutive presses on an unchanged
   state answer identically — and a press that appends nothing still tells the
   UI which member is unprotected. The UI's per-member "not kept apart" line
   must agree with the press result.

Plus two answers to the UI story's open design questions: the atomicity shape
is a **new decide that owns the whole intent** (`Competition.ProtectScoringTeam`),
not a handler-composed fan-out; and the link is exposed on **both** reads —
`GET /competition` (`ProtectionGroup.scoringTeamRef`) and `GET /competition-teams`
(`ProtectionGroupRosterView.scoringTeamRef`).
