# Story — Stop any signed-in user reading who did what in a competition's event log

**Raised:** 2026-12-07 (baseline `/security-review` of the whole tree, `kanban/completed/security-checks-in-the-process.md` WI-4)

## What
`GET /competition-event-log` is open to any signed-in caller (`CommandPolicyTable.cs`, `[typeof(GetCompetitionEventLog)] = new AuthenticatedPolicy()`). For every event in the competition and its entries it returns the `Actor`: kind, `PersonId`, and the raw sign-in `Provider` and `Subject` (for example `google-oauth2|1234…`), plus the full payload with `IncludePayload=true`. The sibling audit reads are already gated: `GetClassDefinitionEventLog` is Organiser-only ("actor audit data"), `GetPersonEventLog` is self-or-organiser, and the D4 amendment in `deferred-decisions.md` narrowed `GetPerson` so the raw provider/subject links are not readable by any token. This read is the one that was missed.

## Why it matters
- Organiser: sign-ups are open, so anyone with a Google account can read the sign-in identifiers of every organiser and scorer who touched a competition.
- Contest Director and Pilot: a competitor who wants to see "who entered this score" still has the penalty list, results and roster; they do not need the raw identity.

## Before starting
- **Option A chosen (owner, 2026-12-07).** The worked example: say Tama, a pilot with no organiser role, opens the audit trail of the Nationals. **Option A (recommended):** the whole log is Organiser-only, matching the class-definition log; Tama sees results, roster and penalties but not the trail. **Option B:** keep the log readable by everyone but drop `Actor` (and payload) unless the caller is an Organiser; Tama sees what happened and when, not who. A is one policy-table row; B changes the view and its tests.
- **Re-verify (kanban rule 8):** the policy row and that `StreamView` copies `recorded.Actor` into `EventLogEventView` (`GetCompetitionEventLog.cs`). No earlier story recorded a decision that competition audit is public (`competition-event-log-endpoint.md` is silent).
- **Track (proposed):** standard. An authorization-policy change plus a "competitor cannot read the competition event log" scenario in `Roles.feature`. Not corpus-affecting.
- **Related, for the owner (not a defect):** `CapturePolicyMode.AnyRegisteredPerson` combined with open Google sign-up means any Google account holder can capture and amend scores in that competition. The mode is organiser-set, but `deferred-decisions.md` does not record the combination. The owner chose to remove the mode: `kanban/in-progress/remove-any-registered-person-capture-mode.md`.

## Decisions (owner, 2026-12-07)
**Track:** standard — one policy-table row and a scenario; not corpus-affecting.
- `GetCompetitionEventLog` becomes Organiser-only (Option A), matching `GetClassDefinitionEventLog`. Roster, results, penalties and score reads stay open to any signed-in caller.
- `AnyRegisteredPerson` capture mode is removed (owner, 2026-12-07), in its own story: `kanban/in-progress/remove-any-registered-person-capture-mode.md`.
