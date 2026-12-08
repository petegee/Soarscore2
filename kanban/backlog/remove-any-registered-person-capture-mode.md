# Story — Remove the AnyRegisteredPerson capture-policy mode

**Raised:** 2026-12-07 (baseline `/security-review`, `kanban/in-progress/security-checks-in-the-process.md` WI-4; owner decision to remove it)

## What
Capture policy loses the `AnyRegisteredPerson` mode. Remaining modes: `OrganisersOnly` (the default), `CompetitorsOnly`, `OwnEntryOnly`, `AllowList`. Configuring the removed mode is refused like any unknown mode. It appears in `Domain/Competitions/CapturePolicy.cs`, the `AnyRegisteredPerson` branch of `Application/Auth/Policies/CapturePolicyPolicy.cs`, the integrators guide (`Api/wwwroot/integrators-guide.html`), and the Domain, Application and Infrastructure tests that name it.

## Why it matters
- Organiser and Scorer: with open sign-up, this mode lets any Google account holder capture and amend scores in that competition. Say Pete sets the Nationals to `AnyRegisteredPerson` so scorers can pick up a phone; a stranger signs up, finds the competition and zeroes Tama's round 3 flight. The event log records it, but nothing stops it.
- An organiser who wants an open capture list still has `CompetitorsOnly` (anyone entered in that competition) or `AllowList` (named people).

## Before starting
- **Docs need owner approval before any edit (house rules 4, 7):** `docs/soaring-domain-class-diagram.md:337` lists the mode in the capture-policy enum, and `docs/ladr/ladr-0004-authentication.md:116,123` records it in the enum and the decision order. Draft both changes for the owner; the story carries them as a work item once approved. Completed stories are history and are not edited.
- **No data to migrate:** green-field, no live competitions. A competition event stream that already holds a capture-policy event with this mode would fail to fold; confirm none exist in the seed data and test fixtures (`tools/Soarscore.SeedData`, `tests/GliderscoreFixtures`) and decide whether the fold ignores or refuses an unknown mode.
- **Companion UI story:** `SoarscoreUI` has a backlog stub to drop the option from its capture-policy panel and access rules. Land the engine change first or together, so the UI never offers a mode the engine refuses.
- **Track (proposed):** standard. An enum member, one policy branch, docs and tests; no scoring behaviour. Not corpus-affecting unless a fixture sets the mode.
- **Also noted:** the competition event log read becomes Organiser-only in `kanban/backlog/competition-event-log-organiser-only.md`; the two stories are independent.
