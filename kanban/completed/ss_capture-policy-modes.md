# Story — New capture-policy modes: CompetitorsOnly and OwnEntryOnly

**Status:** Completed · **Raised:** 2026-10-07 (from SoarscoreUI `kanban/blocked/ss_capture-policy-modes.md`, blocked on this engine change; engine observed at `master` @ `9cab0e1`) · **Shipped:** 2026-10-08 (WI-0..WI-5)
**Decisions settled interactively:** 2026-10-08 — see Decisions below. No open design questions remain.

## What

Add two `CapturePolicyMode` values (names decided):

- `CompetitorsOnly`: allow iff the caller's `PersonId` is a non-withdrawn competitor of the competition. Anyone entered as a competitor may enter scores for anyone (as today under `AnyRegisteredPerson`). Withdrawn competitors are denied. Organisers always pass, whatever the policy says.
- `OwnEntryOnly`: `CompetitorsOnly` plus entry binding — the caller may open, capture and amend only entries of their own competitor. Non-competitors (and withdrawn) are denied entirely. Organisers are unaffected.

`capturers` stays empty/ignored for both modes (extend the existing `capturersIgnored` validation).

## Why it matters

Clubs want tighter control than "anyone registered" without maintaining an allow-list by hand: a competitors-only day where pilots score each other, and a strict self-entry day where each pilot enters only their own card. The second changes score navigation, not just permission — but navigation is the UI's part (follow-up, not this story). Without engine enforcement the UI cannot offer these options honestly (the engine authorises every call; gating without enforcement would be show-only).

## Decisions (settled 2026-10-08, implement as stated)

1. **Competitor lookup: new query method.** Policy calls `ICompetitionsQuery.FindCompetitorForPersonAsync(competitionRef, personId)` returning competitor id + withdrawn state. Keeps the policy read-model-only; no stream fold in the policy. (Alternatives — fold stream in policy, handler-only enforcement — rejected, see below.)
2. **Withdrawn: deny at policy.** Withdrawn competitors get 403 at the policy, same as non-competitors. Admit-with-UI-filtering rejected (show-only; API would still accept captures).
3. **Own scope: any own entry.** Caller may open/capture/amend any live entry whose `CompetitorRef` is their own competitor, regardless of `Original`/`Entitled`/`Filler` role. `Original`-only rejected (breaks make-ups). One person holds at most one competitor per competition (`Competition.cs:2830-2832` `ValidateNotAlreadyRegistered` compares against all, including withdrawn), so the mapping is 0..1.
4. **Binding location: policy-only.** All four commands enforced in `CapturePolicyPolicy` using the index row's `CompetitorRef`. NFR-4 holds: reads are configuration + coordinate (`EntrySummary.CompetitorRef`), never captured state. Split policy+handler rejected (two code paths, blurred authz/domain boundary).
5. **`OpenEntry` no-competitor case: deny.** A caller with no live competitor is denied regardless of whose `competitorRef` is in the body (prevents probing/ghost opens).
6. **Refusal codes: distinct (additive).** `auth.capturePolicy.denied` for CompetitorsOnly (incl. withdrawn) and for OwnEntryOnly non-competitor/withdrawn; `auth.capturePolicy.notOwnEntry` (403) for own-mode entry mismatch (body names another competitor / index row belongs to another competitor). Shared-code-only rejected (UI cannot branch).
7. **Enum names accepted:** `CompetitorsOnly`, `OwnEntryOnly`.
8. **List data: leave as-is.** No `CompetitionSummary`/roster change. Cards show Score optimistically; the area gate + API refuse honestly. Widening rows with person ids rejected (perf/PII; caller-specific flags break the shared read model).

## Verified facts (traced 2026-10-07/08 at `9cab0e1`; re-verify before code)

- **Enum:** `src/Soarscore.Domain/Competitions/CapturePolicy.cs:14` — 3 values only; header `:1-8` states the configuration-only shape.
- **Evaluation:** `src/Soarscore.Application/Auth/Policies/CapturePolicyPolicy.cs:38-130` — D10 steps 1–6 first-match-wins; organiser pass `:48-51` precedes all reads; null policy ⇒ `OrganisersOnly` `:105-108`; unlinked deny `:113-118`; entry-scoped competition resolved via `IEntryQuery.FindAsync` single-key lookup `:61-86` with entry-not-found allow-through `:80-83`; fail-closed `:87-99`.
- **Validation:** `src/Soarscore.Domain/Competitions/Competition.cs:3143-3164` — empty-`AllowList` defect + `capturersIgnored` defect for other modes; null-tolerant `:3149`.
- **Command mapping:** `src/Soarscore.Application/Auth/CommandPolicyTable.cs:83-86` — `OpenEntry` competition-scoped, `OpenFlight`/`CaptureMeasurement`/`AmendMeasurement` entry-scoped; rulings stay `OrganiserPolicy` (`:87-88`).
- **Policy read port:** `ICompetitionsQuery.FindCapturePolicyAsync` (`src/Soarscore.Application/Queries/Competitions/ICompetitionsQuery.cs:27`); adapter folds no stream, in-memory id filter (`src/Soarscore.Infrastructure/Competitions/DocumentCompetitionsQuery.cs:46-51`).
- **Competitor shape:** `Competitor { Id, PersonRef, CompetitorNumber, RegisteredAt, WithdrawnAt }` (`Competition.cs:332-344`); 1 person → ≤1 competitor (`:2830-2832`); `CompetitorRef` on `Entry` immutable after opening (`src/Soarscore.Domain/Entries/Entry.cs:204`, set once at `:244`).
- **Index row carries what the policy needs:** `EntrySummary(Id, CompetitionRef, Phase/ Round/TaskRoundOrdinals, GroupRef, CompetitorRef, Role)` (`src/Soarscore.Application/Queries/Entries/EntrySummary.cs:28-36`) — coordinate and nothing else by design.
- **`OpenEntry` shape:** `(CompetitionRef, PhaseOrdinal, RoundOrdinal, TaskRoundOrdinal, GroupRef, CompetitorRef, Role = Original, CountsForRoundOrdinal?, Reason?)` (`src/Soarscore.Application/Commands/Entries/OpenEntry.cs:68-72`), `ICompetitionScopedCommand`.
- **Configure handler:** people-existence check runs only for `AllowList` with non-empty list (`src/Soarscore.Application/Commands/Competitions/ConfigureCapturePolicy.cs:30-40`); decide owns shape.
- **Summary/roster (why no change):** `CompetitionSummary` carries `CapturePolicy?` + `OrganiserRef`, no competitor list (`src/Soarscore.Application/Queries/Competitions/CompetitionSummary.cs:24-56`); roster carries `CompetitorRef` + name + withdrawn, no person ids by design (`src/Soarscore.Application/Queries/Competitions/GetCompetitionRoster.cs:1-40`); full `GET /competition` folds the aggregate incl. `Competitors[].PersonRef` (`GetCompetition.cs:21`).
- **D10/NFR-4 law:** `kanban/completed/authentication-and-authorisation.md:189-214` (shape + ordered evaluation + configuration-and-principal-only), `:750-754` (temporal-blindness property).

## Plan

- **WI-0 — Domain enum + validation.** `CapturePolicyMode` gains `CompetitorsOnly`, `OwnEntryOnly` (`CapturePolicy.cs:14`); extend the `capturersIgnored` arm to cover both (`Competition.cs:3155-3158` — condition is already `Mode != AllowList`, so only message/tests move, but call it out); `ConfigureCapturePolicyHandler` keeps skipping the people-check for non-`AllowList` (`ConfigureCapturePolicy.cs:30`). Unit: `CapturePolicyFoldTests` / `ConfigureCapturePolicyHandlerTests` — empty capturers succeed, non-empty defect `competition.capturePolicy.capturersIgnored` for both new modes; OpenAPI emits the new strings.
- **WI-1 — Competitor read port + projection.** Add `FindCompetitorForPersonAsync(CompetitionId, PersonId, ct) → CompetitorLookup?` (`CompetitorId` + `WithdrawnAt`, or the `Competitor` record) to `ICompetitionsQuery`; implement in `DocumentCompetitionsQuery` (same in-memory id-filter precedent as `:46-51`; competitions table is one row per competition ever); extend `FakeCompetitionsQuery` (`tests/Soarscore.Application.Tests/Shared/Competitions/TestDoubles.cs:72-106`) with a seeded competitor map. Store-backed tests: seeded competition with registered + withdrawn competitors resolves correctly on both stores.
- **WI-2 — Policy evaluation (D10 steps 7–8, first-match-wins after step 6).** `CapturePolicyPolicy`: after the `AnyRegisteredPerson` arm — `CompetitorsOnly`: competitor lookup; missing or `WithdrawnAt is not null` ⇒ deny `auth.capturePolicy.denied` (mode-specific message), else allow. `OwnEntryOnly`: same competitor gate first (same code/message); then entry binding — `OpenEntry` (competition-scoped): body `CompetitorRef` must equal caller's competitor id, else `auth.capturePolicy.notOwnEntry`; entry-scoped (`OpenFlight`/`CaptureMeasurement`/`AmendMeasurement`): index row's `CompetitorRef` must equal caller's competitor id (row already loaded for competition resolution — reuse it, no second query), else `auth.capturePolicy.notOwnEntry`. Entry-not-found allow-through, organiser pass, null-policy default, fail-closed arms unchanged. Comment header gains the two steps + NFR-4 note (coordinate-only reads).
- **WI-3 — D10 doc + glossary.** `authentication-and-authorisation.md` D10 enum, steps 7–8, refusal codes, and the NFR-4 stance (competitor membership is configuration — withdrawal flipping auth is accepted, recorded); glossary "Capture policy" gains the two modes; `docs/users.md` §5 paragraph gains one sentence per mode (no new concept).
- **WI-4 — Tests.** Application `CapturePolicyPolicyTests` truth-table additions: CompetitorsOnly allows live competitor / denies non-competitor + withdrawn + unlinked (ordering: unlinked before competitor lookup) with `auth.capturePolicy.denied`; OwnEntryOnly allows own-competitor `OpenEntry` + own-row entry-scoped / denies other-competitor body + other-competitor row with `auth.capturePolicy.notOwnEntry` / denies no-competitor regardless of body; organiser passes under both modes without reads (bare provider); missing-query-port fail-closed for the new port. Property: extend the WI-10 temporal-blindness property — outcome invariant under insertion/reorder of capture events (competitor + coordinate reads only). Acceptance (both stores): `CapturePolicy.feature` scenarios — configure each mode, competitor captures (200), outsider denied (403 + code), withdrawn denied after `WithdrawCompetitor`, own-mode cross-entry denied, reflight-role own entry allowed. Architecture: policy-table totality still holds (no new commands mapped).
- **WI-5 — OpenAPI + handover.** Regenerate OpenAPI; confirm the new enum strings appear and `npm run api:generate` in SoarscoreUI picks them up cleanly. Record the shipping commit in SoarscoreUI `kanban/blocked/ss_capture-policy-modes.md` acceptance, per that story's handover.

## Before starting

- Re-verify every path:line in Verified facts (engine moves fast).
- Confirm the `FindCompetitorForPersonAsync` return shape against the projection's stored JSON (strong-typed-id nesting precedent in `DocumentCompetitionsQuery.cs:41-45`) — in-memory filter, no server-side `Where` on nested ids.
- Confirm refusal HTTP mapping: both codes 403 with existing `auth.*` ProblemDetails shape (no new status).

## Alternatives considered and set aside

- **Fold the Competition stream in the policy.** No new read model, but breaks the policy's read-model-only stance and pays a fold per capture. Rejected.
- **Split enforcement (policy coarse-check + handler entry-binding).** Two code paths, authz logic in domain handlers with new defect codes, blurrier NFR-4 story. Rejected — Decision 4.
- **Admit withdrawn at policy, filter in UI.** Simpler engine, dishonest API. Rejected — Decision 2.
- **`Original`-only own scope.** Breaks the `Original` + one reflight-role pairing (`OpenEntry.cs:27-32` header). Rejected — Decision 3.
- **Shared refusal code only.** UI cannot distinguish "not a competitor" from "not your entry". Rejected — Decision 6.
- **Widen `CompetitionSummary`/roster with person ids.** Lets cards gate precisely; widens every row and crosses the roster's no-person-ids PII line (`GetCompetitionRoster.cs:1-21`). Rejected — Decision 8; revisit trigger: UI proves optimistic-gate confusion in the field.

## Follow-up (not this story)

SoarscoreUI's part (`CapturePolicyPanel`, `CompetitionSetupPage`, `canScore`/`scoringRefusal`/`areasFor` + `ScoreGate`, self-only navigation with own-next-group, `fakeEngine` + tests, `npm run api:generate`) lands in its own story after this ships; this story's WI-5 handover is the bridge.

## Acceptance

- [ ] `CapturePolicyMode` has `CompetitorsOnly` + `OwnEntryOnly` with domain validation (empty capturers; non-`AllowList` capturers defected as today).
- [ ] D10 evaluation: organiser always passes; unlinked denied; `CompetitorsOnly` allows live competitors / denies others + withdrawn; `OwnEntryOnly` adds entry binding on `OpenEntry` and all three entry-scoped capture commands, all in the policy, with stable refusal codes (`auth.capturePolicy.denied`, `auth.capturePolicy.notOwnEntry`).
- [ ] Withdrawn-denied-at-policy and any-own-entry (any role) recorded in D10 + tests.
- [ ] Competition-list data decision (leave as-is, optimistic gate) recorded in D10.
- [ ] OpenAPI exposes the new values; SoarscoreUI regenerates cleanly; shipping commit recorded in the UI blocked story.
- [ ] Full suite green on both stores (`SOARSCORE_TEST_STORE=postgres` and `=sqlite`); temporal-blindness property extended and green.
