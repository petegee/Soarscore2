# Soarscore

A scoring and running system for radio-control glider competitions — FAI classes
F3B, F3J, F3K, F5J, F5K, F5L, F3F and the NZMAA national classes (ALES 200,
ALES 123, Radian and others).

Soarscore manages master data, competition setup, fair round-by-round draws,
raw score capture, score calculation, and results reporting. It is the headless
core kernel of a wider competition system: it offers no UI of its own and is
consumed strictly through an intent-based REST API, leaving displays, score
entry devices and integrations to whoever builds on it.

> **Status:** under active green-field development. There are no current users
> and no existing data to preserve or migrate.

**[GliderScore parallel-run report](https://petegee.github.io/Soarscore2/)** —
Soarscore's results replayed against real GliderScore competitions, side by
side, with every divergence. Rebuilt on each push to `master`.

## Why

Several times a year, national RC soaring competitions are run under rulebooks
published by the FAI and national bodies. Every class scores differently —
tasks, metrics, precision, penalties, landing tables, launch heights, drop
rules, normalisation — yet the machinery of running a contest (people,
entries, draws, groups, rounds, results) is the same. Soarscore separates the
two: the machinery is generic code; every class's variation lives in a
data-driven **Competition Class** definition the system reads and interprets.

## Design in brief

- **Headless core** — HTTP/REST is the only adapter; POST commands and GET
  queries, verbs not nouns, no PUT/PATCH/DELETE.
- **Hexagonal architecture** — `Domain` → `Application` → `Infrastructure` /
  `Api`, dependencies pointing inward; the Domain depends on nothing outside
  the BCL (enforced by architecture tests).
- **Event-sourced, CQRS** — an append-only immutable event log is the state of
  record; read models are projections. The event store is pluggable:
  Marten/PostgreSQL or Fisher/SQLite, chosen at composition time.
- **One class model** — all variance between competition classes (tasks,
  metrics, scoring terms, penalties, landing tables, drop rules, normalisation,
  fly-off phases) is encapsulated in a class definition. The core never
  branches on a specific class; adding a class is adding data, not code.
- **Validated at adoption** — a class definition is statically checked once,
  on adoption; a Competition cannot exist holding an invalid one.
- **No imposed ordering on score capture** — the contest is never gated on
  scores being up to date; results derive from what is present.
- **Immutable event log as audit** — no score sign-off; every mutation is
  recorded. Auth is required (social login via an external OIDC provider);
  Organisers can do everything, and a competitor's powers come from the
  competition's capture policy, not a role hierarchy. Club-scale trust model
  (≤ ~65 pilots, ≤ ~16 rounds, 1–2 day events).

## Repository layout

| Path | What it is |
|---|---|
| `src/Soarscore.Domain` | Aggregates as immutable state + `Apply` folds, `Result`-returning decide functions, the scoring engine. BCL-only. |
| `src/Soarscore.Application` | Hexagonal core: `IDispatcher`, command/query handlers, ports (`IEventStore`, `IPeopleQuery`, `TimeProvider`), read-model projections. Domain-only. |
| `src/Soarscore.Infrastructure` | Event-store adapters (Marten/PostgreSQL, Fisher/SQLite), selected at composition time by `Soarscore:Store`. |
| `src/Soarscore.Api` | ASP.NET Core Minimal API front door. `MapCommand`/`MapQuery` is the only routing surface. |
| `tests/` | Unit/property tests (`Domain`, `Application`), architecture rules (`Architecture`), store-backed tests run against every backend (`Infrastructure`), and end-to-end Gherkin-style acceptance tests (`Acceptance`). |
| `tools/Soarscore.SeedData` | Seven FAI classes and the NZ national classes authored in C#, with canonical JSON emitted to `tools/Soarscore.SeedData/json/`. The seed corpus is the model's test: anything it cannot express is a gap. |
| `docs/` | Domain glossary, class diagram, architecture, NFRs, LADRs, and the rule knowledge base (`docs/rules/`, read-only). |
| `kanban/` | The work board — `backlog/`, `in-progress/`, `completed/`, `blocked/`, plus `tech-debt.md` and `deferred-decisions.md`. |

## Building and testing

Requires a .NET 10 SDK, 10.0.300 or later (`global.json` enforces it). Ubuntu's
`dotnet-sdk-10.0` package is the older 10.0.1xx band and hangs the inspection gate:
install the SDK with Microsoft's `dotnet-install.sh` into `~/.dotnet` instead, put
`~/.dotnet` first on `PATH` and set `DOTNET_ROOT=$HOME/.dotnet`.

```sh
dotnet build Soarscore.sln
dotnet test --solution Soarscore.sln --filter "Category!=Storage&Category!=Timing&(Category!=gliderscore|Tier=smoke)"   # fast loop, no Docker, corpus smoke tier
dotnet test --solution Soarscore.sln                                # full suite incl. PostgreSQL and the whole GliderScore corpus
```

Store-backed tests are written once against `IStoreFixture` and run against
every supported backend: a real PostgreSQL via Testcontainers (tagged
`Category=Storage`) and a Fisher/SQLite temp file (untagged, in the fast loop).
Acceptance tests run against one store per run, selected by
`SOARSCORE_TEST_STORE` (`postgres`, the default, or `sqlite`) — proving a
backend means running the suite once per store. CI enforces this for the
GliderScore corpus: `gs-sqlite` and `gs-postgres` replay every fixture in
strict mode (`SOARSCORE_GS_LEDGER_MODE=strict`) and upload each backend's
results plus its divergence report (the sqlite run's report is published to
[GitHub Pages](https://petegee.github.io/Soarscore2/) on each push to `master`), gated behind the offline corpus-contract
checks (`validate.py --registry`, `corpus.py regen --check`, harness and
comparator contract tests) — see `.github/workflows/build-and-test.yml`.

## Running

```sh
dotnet run --project src/Soarscore.Api
```

The store is selected at runtime by `Soarscore:Store` (`postgres` | `sqlite`).
Defaults to SQLite (`soarscore.db`); for PostgreSQL set the connection string,
e.g.:

```sh
SOARSCORE_STORE=postgres \
ConnectionStrings__Soarscore="Host=...;Database=...;Username=...;Password=..." \
dotnet run --project src/Soarscore.Api
```

At startup the API seeds the frozen class corpus (the FAI and NZ class
definitions emitted by `tools/Soarscore.SeedData`) through the ordinary
publish command — idempotent by content hash, safe on every boot; disable with
`Soarscore:SeedCorpus=false`.

### Docker

The image defaults to SQLite and persists its database in the `/data` volume:

```sh
docker build -t soarscore .
docker run -p 8080:8080 -v soarscore-data:/data soarscore

# PostgreSQL instead:
docker run -e SOARSCORE_STORE=postgres \
  -e SOARSCORE_CONNECTION_STRING="Host=...;Database=...;Username=...;Password=..." \
  ...
```

A maintained instance is deployed to Fly.io (see `fly.toml`).

## Working on a story

Development is agent-assisted, in Claude Code or opencode. Both read
[`AGENTS.md`](AGENTS.md) (the binding rules) and the skills in `.claude/skills/`,
and offer the same commands. Work is tracked as stories on the `kanban/` board.

One-time setup per clone, to install the pre-commit hook (it checks board
citations):

```sh
git config core.hooksPath build/git-hooks
```

### 1. Create — `/product-owner new <title>`

Writes a stub in `kanban/backlog/` — What, Why it matters (naming the user from
`docs/users.md` it serves), Before starting — after cross-checking the idea
against the users, NFRs, rules and `kanban/deferred-decisions.md`. It stops and
asks if it finds a conflict or a concept the glossary does not have.

### 2. Flesh out — `/product-owner refine <story>`

Adds **Decisions**, a **Test plan** (named invariants, Gherkin scenario titles),
**Work items**, observable **Acceptance criteria**, and a **track** that sets
how much process the story gets:

| Track | For | Start | Finish |
|---|---|---|---|
| **full** | new domain behaviour — scoring, draws, penalties, capture | plan audit, contract → red → green | code reviewer + QA |
| **standard** | API, read models, wiring, refactors | plan audit, tests alongside the code | code reviewer |
| **tests-only** | coverage gaps, test hardening | QA writes the tests | QA |

Optionally `/end-user <story>` walks it through a contest day as the Organiser,
Contest Director, Scorer and Pilot. Open questions come to you; the named
invariants become the property tests, so review them carefully.

### 3. Implement — `/start-story <story>`

1. Moves the story to `in-progress/` and commits.
2. Full and standard: one **plan auditor** subagent checks it with both the
   Architect and Product Owner checklists; work continues only if it is clean,
   otherwise it stops for you.
3. Full track:
   - **Contract** — the public signatures, bodies throwing
     `NotImplementedException`; committed.
   - **Red** — the **QA** subagent writes the property and BDD tests; they are
     checked to fail for the right reason, committed and locked
     (`build/test-lock.sh`). Hooks refuse edits to locked tests.
   - **Green** — the **developer** subagent implements until they pass. A locked
     test that looks wrong comes back to you; only you approve
     `build/test-lock.sh unlock`.
4. Standard track: the developer writes tests alongside the code.
   Tests-only track: QA writes the tests against the existing code; one that
   exposes a real bug comes back to you and becomes a new full-track story.
5. Developers run a **fast loop** (build, tests without PostgreSQL, BDD on
   SQLite, format); the green work is left uncommitted for you.

### 4. Sign off — `/finish-story <story>`

Runs the **full gate once** — every test including PostgreSQL, BDD on both
stores, format, `build/check-inspections.sh` and the complexity and duplication
ratchets (`build/check-complexity.sh`, `build/check-duplication.sh`) — then the
track's gates in
parallel: the **code reviewer** (which also checks acceptance) and/or **QA**
verify, plus the **Architect** if the story added an aggregate, event, port or
project reference. You decide each finding: fix now, or record it as a backlog
stub or `tech-debt.md` item. It then reconciles `tech-debt.md` and
`deferred-decisions.md`, unlocks the tests, moves the story to `completed/` and
makes one `Complete <story>` commit with each gate's verdict. Pushing is yours.

### Also

- Small changes — a typo, a one-line fix, a lint cleanup — need no story.
- A story stuck on something outside it is parked to `blocked/` with what would
  unblock it; the lane folder is the story's status.

## Documentation

- [`docs/soaring-domain-glossary.md`](docs/soaring-domain-glossary.md) — start
  here for domain concepts
- [`docs/soaring-domain-class-diagram.md`](docs/soaring-domain-class-diagram.md)
  — the Competition Class model
- [`docs/high-level-architecture.md`](docs/high-level-architecture.md) —
  architecture principles
- [`docs/aggregate-roots.md`](docs/aggregate-roots.md) — the aggregates
- [`docs/non-functional-requirements.md`](docs/non-functional-requirements.md)
  — NFR-1 … NFR-4
- [`docs/ladr/`](docs/ladr/) — architecture decision records
- [`docs/rules/`](docs/rules/) — the rule knowledge base (FAI and NZMAA), with
  verbatim official text in `docs/rules/source-docs/`
- [`docs/users.md`](docs/users.md) — who uses the system and why

## Licence

Proprietary — all rights reserved. Not open source; no licence is granted to
use, copy, modify, merge, publish, distribute, sublicense, and/or sell this
software.
