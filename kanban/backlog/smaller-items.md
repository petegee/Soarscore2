# Story — Smaller items

**Status:** Backlog — a holding list, not a thread · **Raised:** 2026-08-16

Items too small to be a story of their own. Take one opportunistically when a thread is
already touching that file; none of them justifies a trip on its own. Drained from
`gap.md` §7 (deleted 2026-08-16) and re-verified against the tree on that date — check
before acting, this list is not self-updating. Re-audited against the tree 2026-10-19:
the two `[x]` items below had landed, item 7's fix had since re-staled, and item 4 was
found superseded in part by `GET /competition-roster`.

- [ ] **`RetireClassDefinition` has no command.** The event is mapped in `MartenConfig`,
  the fold exists on `PublishedClassDefinition`, and `ClassDefinitionProjection` handles
  it — but nothing produces it. So `CreateCompetition`'s
  `createCompetition.classDefinitionRetired` branch is reachable only by tests
  hand-appending the event (`CompetitionEventStoreTests.cs`).
- [x] **No `State` column on the `competitions` read model.**
  `create-competition-steel-thread-plan.md` predicted it would arrive with `PhaseDrawn`.
  `PhaseDrawn` landed; the column did not — `CompetitionSummary.cs` still carried the
  "deliberately excludes a State column" note and `CompetitionProjection` still returned
  `_ => current`. Taken opportunistically by `kanban/completed/task-round-lifecycle.md`
  WI-8, once `Finalised` gave the column a third value to hold: `CompetitionCreated` →
  `"created"`, `PhaseDrawn` → `"drawn"`, competition-scope `Finalised` → `"finalised"`.
  Phase-scope `Finalised` deliberately does not move it, and the `_ => current` default
  arm stays for the reason its doc comment gives.
- [ ] **`EvaluatorVersion` is a hard-coded literal** — `"1"` at
  `CreateCompetition.cs:36`, flagged as a deferred decision in that file's own header.
- [ ] **No competitor-count column on `CompetitionSummary`** (still absent; declared out of
  scope by `register-competitor-steel-thread-plan.md`). The *by-name joined view* half was
  satisfied elsewhere, not on `CompetitionSummary`: `GET /competition-roster`
  (`kanban/completed/ui_competition-roster-read.md`) is a standalone roster read, so the
  item's original "on `CompetitionSummary`" framing is superseded for that half.
- [ ] **`command-side-steel-thread-plan.md` WI-11 housekeeping was never done** — no
  `PublicAPI.Shipped.txt` baseline anywhere in the tree, and no `nuget-license` step in
  `.github/workflows/build-and-test.yml`. Re-scope the *nuget-license* half before
  building it: the repo went proprietary on 2026-10-09 (`4b9d50e`, "Remove open-source
  licence; make proprietary"), which changes — and does not obviously remove — the
  third-party-licence-compliance motive. The `PublicAPI.Shipped.txt` half is unaffected.
- [ ] **The `fai-rules` skill cannot check a live definition.**
  `.claude/skills/fai-rules/references/compliance-check.md` never mentions the API; it
  routes only to `docs/rules/`. Compliance is checkable against authored text, never
  against what was actually POSTed.
- [x] **Stale sanity-floor comment** in
  `tests/Soarscore.Architecture.Tests/HandlerRegistrationTests.cs`. First corrected by
  `kanban/completed/task-round-lifecycle.md` WI-6 (then 17 commands / 9 queries, floor
  raised 10 → 17 to keep catching a reflection technique that has silently stopped
  matching). It had re-staled by 2026-10-19 — the comment said "42 commands + 16 queries"
  against 48 commands (47 body + 1 bodiless) / 23 queries in the tree, with a floor of 44.
  Refreshed again to 48 / 23, floor 60. This one drifts every time the routing surface
  grows: re-check the counts whenever `Commands.cs`/`Queries.cs` is touched.

## Unclaimed

`RulesAmended` is mapped, folded and unreachable, and is now the ONLY events-to event
covering anything in the tree — `reflight-groups` took `ReflightGroupAppended`, leaving
`RulesAmended` alone. Amending a rulebook mid-competition is a real CD action with
retroactive scoring consequences (see `kanban/deferred-decisions.md`'s
`Parameter.DefaultValue` note, which turns on exactly that intent), so it needs a
story of its own before it needs code — not an item on this list.
