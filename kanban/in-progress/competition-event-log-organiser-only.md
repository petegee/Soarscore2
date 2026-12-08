# Story — Make the competition event log organiser-only

**Started:** 2026-12-08

**Raised:** 2026-12-08 (owner request; sibling of the person and class-definition audit logs)

## What
`GET /competition-event-log` becomes organiser-only. Today any signed-in caller
can read it (`GetCompetitionEventLog` → `AuthenticatedPolicy` in
`CommandPolicyTable`); the person log is self-or-organiser and the
class-definition log is organiser-only. A non-organiser gets the same refusal
every other organiser-only query gives (403 for a signed-in non-organiser, 401
when not signed in). The response shape is unchanged.

## Why it matters
The log is the audit trail ([Trust model](AGENTS.md)): every mutation, with
actor and time, including rejected draws and penalty rulings. Organisers (who
carry the Contest Director's authority in v1) need it; pilots and Scorers do not,
and a read-only machine client (the results display) should not be able to dump
it. Example: Sam, a pilot with a signed-in account, can today read that the
Contest Director annulled his round-3 flight and who typed it; after this story
Sam gets 403 and the organiser still sees it.

## Cross-references (house rule 2)
- `docs/users.md`: Organiser covers Contest Director authority in v1 — consistent.
  Pilots are "indirect" users; none of the four users needs the raw log.
- NFR-4: reading the log never gated contest progress, and still does not.
- `kanban/deferred-decisions.md` "D4's every query is Authenticated is narrowed":
  this is a third narrowing of the same kind; add it to that entry on completion
  (owner-approved by this story).
- `kanban/backlog/scoped-read-policies-for-integrations.md` lists the event log
  as part of the unscoped `Authenticated` surface — its text needs a dated
  correction when this lands.
- Completed `competition-event-log-endpoint` stands as history; this story's
  access rule wins where they differ.

## Before starting
- Re-verify (rule 8): `CommandPolicyTable.cs:115` still maps the query to
  `AuthenticatedPolicy`; `DocumentedPolicyTable.cs:107` still says `"A"`.
- Test callers were checked at start (2026-12-08 plan audit): none needs
  changing. `DrawingADummySteps`, `ProtectScoringTeamSteps` and `GliderscoreRuns`
  use the acceptance client, which runs with auth off; `DiscretionaryPenaltiesSteps`
  and `CompetitionEventLogRecordedAtTests` already read as Pete, an organiser;
  the Infrastructure tests call the handler directly.
- No new concept, no `docs/` change needed.

## Decisions (owner, 2026-12-08)
**Track:** standard — a one-line policy change plus wiring and test updates; no
domain behaviour. Not corpus-affecting.

## Test plan
- **Invariants:**
  - Every `GetCompetitionEventLog` call by a principal without the Organiser
    role is refused, whatever the competition id (existing or not) and whether
    or not `includePayload` is set.
  - The existing policy-table totality property still holds with the entry
    mapped to `OrganiserPolicy` (documented kind `"O"`).
  - An organiser's response is identical to before the change.
- **Scenarios** (in `Roles.feature`, which already has "A competitor cannot
  read the roster"; the no-token one reuses the anonymous-reader step pattern
  of `TaskRoundEntriesAccessSteps`):
  - Organiser reads a competition's event log
  - A signed-in pilot is refused the competition event log
  - A request with no token is refused the competition event log
  - Optional, in `Integrations.feature`: a bound machine client gets 403 on the log

## Work items
- **WI-1** Map `GetCompetitionEventLog` to `OrganiserPolicy`; update
  `DocumentedPolicyTable` to `"O"`.
- **WI-2** Verified at start: no test caller needs changing (see "Before
  starting"). Nothing to do beyond confirming the suites stay green.
- **WI-3** Add the three scenarios above to `Roles.feature` (steps in
  `RolesSteps.cs`).
- **WI-4** Update `wwwroot/integrators-guide.html`: ~line 271 add "(organiser
  only)" to the auditability sentence; ~line 520 add "Organiser only." to the
  Queries-table row; ~line 1350 say an organiser reads the audit view; ~line
  1546 (§8.5) state the 403 for non-organisers; ~line 1640 (route cheat sheet)
  mark the event-log line organiser only.
- **WI-5** Reconcile the board: add the narrowing to the D4 entry in
  `deferred-decisions.md`, and the dated correction in
  `scoped-read-policies-for-integrations.md`.

## Acceptance criteria
- A pilot's token calling `GET /competition-event-log?id=<guid>` gets 403; no
  token gets 401; an organiser's token gets 200 with the unchanged body.
- The policy-table totality test passes with the new mapping.
- The integrators guide states the route is organiser-only.
- Build, tests, format and the inspection, complexity and duplication gates pass.

## Notes
- 2026-12-08: plan audit corrected WI-2 (no callers break), the scenario home and WI-4's guide locations, with owner approval; re-audit added the cheat-sheet line (~1640), also approved.
