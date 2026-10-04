# Blocked — GS 11 follow-up: second Nbr=3 team-witness acquisition

**Status:** Blocked · **Raised:** 2026-10-04 · **Parent:** `kanban/in-progress/gs_11_second-nbr3-team-witness.md` (hunt pass 2026-10-04)

## Scope

Obtain an actual competition export/configuration plus an independent team result
report for a second distinct active competition satisfying the full overlap
condition (`UseTeams=true`, `NbrForTeamScore=3`, populated `CompPilots.Team`),
then curate per the parent story's WI-2C pipeline (`expected-teams.json`,
`extract/validate.py` rule-5 team arm PASS before scenario, real-data acceptance
scenario reusing the exact team-field/population negative checks).

NOT in scope, explicitly not counted:

- f3b-international — satisfies overlap but sits behind the multi-task-round
  skip; latent only.
- NZContests.mdb CompNo 14 — same pilot/team roster as f3b-international (same
  event data), rounds 1–4 drawn but zero scored cells, same F3B multi-task
  config/same skip. Recorded in parent hunt state; not a distinct witness.
- Any catalogue listing or totals-only PDF — a listing alone does not establish
  overlap; an inaccessible fixture is not counted.

## Unblock routes (in order)

1. **Webmine gate:** send the courtesy email to gerry.carter(at)gliderscore.com
   per `tests/GliderscoreFixtures/webmine/README.md`, then `mine_catalogue.py
   --range all` filtered for FAI-style international/team events (F3J/F5J,
   "International"/"Team" naming), 2–4 `fetch_comp.py` runs with the zip-entry
   guard testing whether zips carry team columns. gliderscore.com must not be
   touched before the gate is ticked. Note the standing constraint:
   `NbrForTeamScore` is visible only at export/triage, never in the catalogue
   or the 22-column download CSV (`webmine/csvparse.py` `COLUMNS` re-verified
   2026-10-04) — the shortlist is by class/name; Nbr=3 confirms at triage.
2. **Organiser `.mdb` export requests** for shortlisted CompID+name pairs (the
   true prize — team columns travel only in exports), plus organiser-direct
   asks (own events, club, international contacts) as with the WI-2D pattern.
3. On arrival: parent WI-2B triage (PII sweep → `extract.py` → profile
   `UseTeams`/`NbrForTeamScore`/`Team` distribution/`OmitFromTeamScore` counts →
   classify), then WI-2C curation exactly (split at curation, PII note,
   `class-definition.json` re-derived from this comp's `competition.json`, GS
   Team Results transcript ask, `validate.py` PASS, both-store replay, triage
   every difference; T1 is Nbr≠3 only — a tie-order divergence escalates, never
   stretches T1). GS 10 required only if adding seed team grain.

## Acceptance

Same as parent boxes 1–4: actual export + independent report acquired; ladder
transcribed with identity/total/place/counted contributors; replay asserts full
team population and all available fields with provenance/coverage recorded;
totals/places-ties/contributor sets exact or triaged under GS 02/03 strict
contracts. Remaining gaps stay explicit so no tranche implies a witness landed.
