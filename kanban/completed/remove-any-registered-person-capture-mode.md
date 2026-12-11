# Story — Remove the AnyRegisteredPerson capture-policy mode

**Started:** 2026-12-11

**Red commit:** d83da62d

**Raised:** 2026-12-07 (baseline `/security-review`, `kanban/completed/security-checks-in-the-process.md` WI-4; owner decision to remove it)

## What
Capture policy loses the `AnyRegisteredPerson` mode. Remaining modes: `OrganisersOnly` (the default), `CompetitorsOnly`, `OwnEntryOnly`, `AllowList`. Configuring the removed mode is refused like any unknown mode: it no longer binds, so a client sending it gets the same refusal as a mode that never existed. A stored capture-policy configuration naming the removed mode reads fail-closed — the stream stays readable and the competition evaluates as organisers-only. It appears in `Domain/Competitions/CapturePolicy.cs`, the `AnyRegisteredPerson` branch of `Application/Auth/Policies/CapturePolicyPolicy.cs`, the integrators guide (`Api/wwwroot/integrators-guide.html`), and the Domain, Application and Infrastructure tests that name it.

## Why it matters
- Organiser and Scorer: with open sign-up, this mode lets any Google account holder capture and amend scores in that competition. Say Pete sets the Nationals to `AnyRegisteredPerson` so scorers can pick up a phone; a stranger signs up, finds the competition and zeroes Tama's round 3 flight. The event log records it, but nothing stops it.
- An organiser who wants an open capture list still has `CompetitorsOnly` (anyone entered in that competition) or `AllowList` (named people).

## Decisions
**Owner, 2026-12-07:** the mode is removed outright; closing sign-ups at the Auth0 tenant (deferred-decisions) remains an owner operational step and does not replace this.

**Refinement, 2026-12-11 (proposed, veto before `/start-story`):**
- **Track:** full. Removing a mode changes domain behaviour — a configuration that was accepted becomes refused, and an authorisation arm of the capture path disappears. Standard is for behaviour-preserving work, so it does not fit.
- **Fold/read of the removed mode:** fail-closed, mode-agnostic — a capture-policy configuration whose mode the model does not recognise reads as organisers-only (the D10 safe default), never as an open mode, and the competition stream stays readable. Nothing special-cases the removed mode's name.
- **Docs reconciliation (pending owner approval, house rules 4 and 7):** the mode is also named in `docs/soaring-domain-glossary.md` ("Capture policy"), not just the class diagram and LADR-0004 found at raise time.
- **Deferred-decisions reconciliation:** the 2026-12-07 entry "Open IdP sign-ups are closed in the Auth0 tenant, not in code" says `AnyRegisteredPerson` keeps meaning "any person the IdP lets in" — this story supersedes that sentence, so the superseded sentence moves to "Decisions that have since been taken up", keeping the tenant allow-list decision itself.

## Test plan
Not corpus-affecting: no seed data or GliderScore fixture sets the mode (verified 2026-12-11), so only the smoke corpus tier runs locally; CI runs the rest.

- **Invariants:**
  - every capture policy a competition can hold names one of the four surviving modes;
  - a stored capture-policy configuration whose mode the model does not recognise reads fail-closed — the stream stays readable and the policy evaluates as organisers-only;
  - under every surviving mode, an allowed capturer is always an organiser, a live competitor (own entry only under OwnEntryOnly), or a named allow-list member — no mode grants capture to a merely registered person;
  - a signed-in identity linked to no person is denied under every surviving mode (D10 step 4 survives the removal).
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/CapturePolicy.feature`):
  - "Configuring the removed mode is refused like an unknown mode";
  - "A stored configuration naming the removed mode reads as organisers-only".
  - The four existing mode scenarios (default, allow-list, competitors-only, own-entry-only) keep passing unchanged.

## Work items
- **WI-1** Domain: remove `AnyRegisteredPerson` from `CapturePolicyMode` (`Domain/Competitions/CapturePolicy.cs:15`) and from the file-header list of modes; update the Domain tests that name it (`CapturePolicyDecideTests.cs:62,68,118`, `CapturePolicyFoldTests.cs:56,59`).
- **WI-2** Application: remove the D10 step-5 arm (`CapturePolicyPolicy.cs:98-102`) and renumber the following steps; the unrecognised-mode deny arm stays the final catch-all, after the renumbered allow-list (step 5) and competitor-mode (steps 6–7) arms. Update `CapturePolicyPolicyTests.cs` (the step-5 test and the unlinked test at :192), `AuthorizationPipelinePropertyTests.cs:365` (generator picks a surviving mode), `CompetitionProjectionTests.cs:123`, `ConfigureCapturePolicyHandlerTests.cs:104`, `Infrastructure.Tests/AuthenticationEventStoreTests.cs:291-297` (uses the mode only as a sample; repoint at a surviving one).
- **WI-3** Event JSON: make an unrecognised `CapturePolicyMode` string read fail-closed (organisers-only), mode-agnostically, so a stored configuration naming the removed mode cannot make a competition stream unreadable. Its home is the one source of event-JSON conventions, `Soarscore.Application/EventJson.cs` (`SoarscoreEventJson.Options`, where Marten and Fisher both take their converters), as a `JsonConverter<CapturePolicyMode>` — both stores inherit it, so neither backend can diverge. Observable through the invariant's property test and the "reads as organisers-only" scenario.
- **WI-4** API doc: drop the mode from the capture-policy paragraph of `Api/wwwroot/integrators-guide.html:703`.
- **WI-5** Docs drafts for owner approval (house rules 4, 7 — not applied until approved): `docs/soaring-domain-class-diagram.md:337` (enum member), `docs/ladr/ladr-0004-authentication.md:116,123` (enum and decision order), `docs/soaring-domain-glossary.md` ("Capture policy": drop "any registered person"). Draft the three diffs in this story; apply in the green phase once approved. Completed stories are history and are not edited.
- **WI-6** Board hygiene: move the superseded sentence of the deferred-decisions entry (see Decisions) to "Decisions that have since been taken up", noting this story took it up and the Auth0 tenant allow-list decision itself stands.

## Acceptance criteria
- `POST /configure-capture-policy` with mode `AnyRegisteredPerson` is refused exactly like a never-existent mode (API-level test shows the binding refusal; the enum member is gone from the assembly).
- A competition whose stream holds a capture-policy configuration naming the removed mode reads successfully, and its capture policy evaluates as organisers-only (test writes such an event and reads it back).
- No `AnyRegisteredPerson` branch remains in the capture policy; the property test shows an allowed capturer is always an organiser, a live competitor, an own-entry competitor, or an allow-list member — never a merely registered person.
- The four surviving modes' existing acceptance scenarios pass unchanged.
- The integrators guide and, once the owner approves WI-5's drafts, the class diagram, LADR-0004 and glossary no longer list the mode.
- The deferred-decisions entry is reconciled.

## Before starting
- **Plan audit, 2026-12-11 (`AUDIT: PROBLEMS (3)`, fixes approved by the owner):** WI-3 now names `Soarscore.Application/EventJson.cs` as the tolerant read's home (both stores take their converters from it); WI-2's catch-all stays the final arm rather than moving up; the Decisions bullet now says the superseded sentence moves, matching WI-6.
- **Premises re-verified 2026-12-11:** all cited `file:line`s hold (`CapturePolicy.cs:15`, `CapturePolicyPolicy.cs:99`, class diagram `:337`, LADR-0004 `:116,123`, integrators guide `:703`); no seed data or GliderScore fixture sets the mode; the acceptance feature file names no removed-mode scenario.
- **Docs need owner approval before any edit (house rules 4, 7):** WI-5 drafts them; approval is a green-phase gate, not a silent edit.
- **Refinement decisions are proposals:** track, fold stance, glossary inclusion and the deferred-decisions reconciliation are the 2026-12-11 PO recommendations; veto any of them before `/start-story`.
- **Companion UI story:** `SoarscoreUI` has a backlog stub to drop the option from its capture-policy panel and access rules. Land the engine change first or together, so the UI never offers a mode the engine refuses.
- **Also noted:** the competition event log read becomes Organiser-only in `kanban/backlog/competition-event-log-organiser-only.md`; the two stories are independent.
