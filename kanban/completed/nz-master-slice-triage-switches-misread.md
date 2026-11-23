# Story — Re-read the team switches of the NZ master fixtures

**Raised:** 2026-11-20 (found while correcting the GliderScore oracles in
`kanban/completed/gliderscore-oracle-ignores-gs-drop.md`; not fixed there, per house rule 6)

**Started:** 2026-11-23

## What

The eight fixtures sliced from the NZ master database (`f3b-nz-ni-series-3`,
`f3b-nz-series-2`, `f3k-june-2020`, `f3k-ni-series-1-2019`, `f3k-southern-fling`,
`f5j-christchurch-2019`, `f5j-hawkes-bay-trials`, `f5j-nz-south-island`) were extracted with
a reader that took the wrong bit for every null and every Boolean in the `Comps` row. The
story above corrects the scoring settings and the report columns. The `triage` block of each
`competition.json` (`UseTeams`, `UseTeamProtection`, `NbrForTeamScore`) still carries the old
read: it says `UseTeams` is true where the master says false. Re-read the block from the
corrected `extract/Comps.json`, and re-run the team-grain parts of the replay to see what
moves.

## Why it matters

The **Organiser** and **Pilot** (`docs/users.md`) expect the parallel run to show team
standings only for comps that used teams. The replay reads these switches to decide whether
to compare teams.

Worked example: June 2020 is stored with `UseTeams` true, but GliderScore's own report for it
has no Team column and every pilot has team 0. The corrected `Comps` row says `UseTeams` is
false.

## Before starting

- `tests/GliderscoreFixtures/<slug>/extract/Comps.json` already holds the corrected row;
  only `competition.json` `triage` needs to follow it.
- Check `teams-mvp` decision 8 (the replay's team mapping) for each fixture before changing a
  switch, since a flipped `UseTeams` changes which comparisons run.

## Premises re-checked (2026-11-20)

- All eight `extract/Comps.json` rows now read `UseTeams` **false** and `UseTeamProtection`
  **false**; `NbrForTeamScore` is unchanged (3 for the two F3B comps, June 2020, Hawkes Bay and
  South Island; 2 for NI Series 1, Southern Fling and Christchurch). The first paragraph above
  names only `UseTeams`; `UseTeamProtection` carries the same misread and is in scope.
- All eight `competition.json` `triage` blocks still say `UseTeams` true and `UseTeamProtection`
  true. Each block's `triageJustification.teams.evidence` (and, for June 2020,
  `provenance.json`) repeats the old read in words ("UseTeams=true ... app-level default").
- Every CompPilot in all eight has `Team` 0, so `Comparator.TeamGrainOverlap` is already
  closed for them and `validate.py` `check_team_expectations` already passes. Flipping the
  switches should therefore move **no** comparison. The story's "see what moves" is a
  check, not an expected change; a surprise is a finding.
- `kanban/backlog/christchurch-teams-method-split.md` says Christchurch "declares
  `UseTeams=true`" and that the gate is shut on two arms; after the fix the Christchurch
  `NbrForTeamScore=2` is an inert knob under `UseTeams=false` (not a T1 divergence).

## Decisions (owner, 2026-11-20)

**Track:** tests-only — corrects fixture data and its prose under `tests/GliderscoreFixtures/`
and the board; no `src/` or harness behaviour changes. If the replay moves anything, stop: that
is a new full story (house rule 6).

## Test plan

- **Invariants:**
  - For each of the eight fixtures, `competition.json` `triage` `UseTeams`,
    `UseTeamProtection` and `NbrForTeamScore` equal the same fields of its `extract/Comps.json`
    row (a check in `validate.py` so they cannot drift again).
  - A fixture whose triage declares `UseTeams` false never opens the team grain
    (`TeamGrainOverlap` false) and gets neither team nor protection memberships from the
    replay.
  - Individual, round and overall results of every fixture are unchanged by the fix.
- **Scenarios:** none new. The existing replay and parallel-run scenarios under
  `tests/Soarscore.Acceptance.Tests/Features/` (and `ExactDivergenceContractTests`) must pass
  unchanged on both stores.

## Work items

- **WI-1** Set `UseTeams` and `UseTeamProtection` to false in the `triage` block of the eight
  `competition.json` files; leave `NbrForTeamScore` as the master has it.
- **WI-2** Rewrite each `triageJustification.teams.evidence` (and the June 2020
  `provenance.json` triage note) so it states the corrected switches and still records that all
  pilots have `Team` 0 and `Scores` has no team columns. Tell the story forward: no "was".
- **WI-3** Add the `validate.py` check from the first invariant, sourcing the master row from
  `extract/Comps.json`.
- **WI-4** Correct the Christchurch premise in `christchurch-teams-method-split.md` (one
  sentence); no other change to that stub.
- **WI-5** Run the replay and parallel-run suites on SQLite and PostgreSQL and confirm nothing
  moved; record the result in the story.

## Acceptance criteria

- `python3 -I tests/GliderscoreFixtures/extract/validate.py` passes, and fails if a triage
  switch is set differently from its `Comps.json` row.
- The eight triage blocks show `UseTeams` false, `UseTeamProtection` false and the master's
  `NbrForTeamScore`.
- Build, tests, `dotnet format --verify-no-changes`, `build/check-inspections.sh` and
  `build/check-citations.sh` are clean; acceptance passes on both stores with no result or
  ledger change.

## Result (2026-11-23)

WI-1 to WI-5 delivered. The eight `triage` blocks carry the master's switches (`UseTeams` and
`UseTeamProtection` false; `NbrForTeamScore` 3 or 2 as stored). `validate.py` has
`check_triage_matches_comps_row`; flipping Christchurch's `UseTeams` makes it fail. All 15
fixtures validate and the registry check passes. The acceptance project passes on PostgreSQL
(413/413) and on SQLite apart from one CORS preflight smoke test that also flakes on a clean
tree; no replay result or ledger moved.
