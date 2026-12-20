# AGENTS.md — Soarscore

Binding context for every agent on this repo, in any tool (Claude Code reads it
through `CLAUDE.md`; opencode reads it directly). It holds only what is true in
every session. Procedures that matter at one moment live in skills under
`.claude/skills/` (both tools load them from there). Keep this file short; each
addition must earn its place. If something here goes stale, fix it.

## What this is

Soarscore is a **scoring and running system for radio-control glider
competitions** (FAI classes F3B, F3J, F3K, F5J, F5K, F5L, and NZMAA national
classes). It manages master data, competition setup, fair round-by-round draws,
raw score capture, score calculation and results reporting.

Green-field, under active development: no users yet, no real data to preserve
or migrate.

**Domain vocabulary is fixed.** `docs/soaring-domain-glossary.md` and
`docs/soaring-domain-class-diagram.md` define the concepts. Never add a concept:
stop and put any new concept, with its justification, to the owner. Neither file
changes without explicit approval.

## Core architectural law: Competition Class model vs. core system

**The core system must not know about any specific competition class.** All
variance between classes (F3B, F3J, F3K, F5J, F5K, F5L, the NZ classes, and any
future class) is encapsulated in a **Competition Class** — a data-driven
definition (group-score basis, drop-worst rule, tasks, metrics, penalties,
landing table). The core system reads and interprets class models generically;
it never branches on discipline.

**The test:** if adding or changing a competition class requires editing code
outside that class's own model/definition, the core system has leaked a
class-specific assumption and the design is wrong — not the class.

This is not a style preference. Treat it as a constraint on every design and
code decision. Backing: [NFR-1](docs/non-functional-requirements.md#nfr-1--one-centralised-flexible-competition-class-model)
(one place knows a class's shape), [NFR-2](docs/non-functional-requirements.md#nfr-2--additive-only-extensibility-for-new-competition-types)
(extension is additive-only).

## Repository map

- `src/Soarscore.Domain` — the five aggregates (`Person`, `Competition`,
  `Entry`, `PublishedClassDefinition`, `PilotGroup`) as immutable state + `Apply`
  folds (a Competition `Group` also carries dummy slots, placeholders that complete the short group), decide functions returning `Result<T>`, and the scoring engine. BCL
  only — enforced by `Soarscore.Architecture.Tests`.
- `src/Soarscore.Application` — dispatcher, `ICommand`/`IQuery` handlers, the
  `IEventStore` / `I*Query` ports (and `TimeProvider`), projection functions. Depends on
  Domain only — never an event store.
- `src/Soarscore.Infrastructure` — the only project that references an event
  store: Marten/PostgreSQL and Fisher/SQLite, chosen by `Soarscore:Store`
  (`postgres` | `sqlite`). Adapters are written against store-agnostic
  `JasperFx.Events` contracts; only the composition roots differ. Inline
  projections only, never the async daemon (LADR-0001).
- `src/Soarscore.Api` — Minimal API. `MapCommand`/`MapQuery` are the only
  routing surface — verbs, never nouns; GET/POST only.
- `tests/` — Domain and Application tests (unit + CsCheck property tests,
  through fakes); `Architecture.Tests` (layer and route rules);
  `Infrastructure.Tests` (written once against `IStoreFixture`, run on every
  backend; PostgreSQL ones tagged `Category=Storage`); `Acceptance.Tests` (BDD,
  one store per run via `SOARSCORE_TEST_STORE`); `GliderscoreFixtures/` (the
  GliderScore replay corpus).
- `tools/Soarscore.SeedData/` — the FAI and NZ seed classes in C#, emitted as
  JSON into `json/`. They are the model's test: anything they cannot express is a
  gap in the model. `tools/Soarscore.CodeMetrics/` — syntax-only Roslyn tool that
  measures each non-test file's worst-member cyclomatic complexity and non-blank
  lines for `build/check-complexity.sh`; no product project references it.
- `docs/` — glossary, class diagram, `aggregate-roots.md`,
  `high-level-architecture.md`, `non-functional-requirements.md` (NFR-1 … NFR-4), `users.md`; `docs/ladr/`
  (LADR-0001 event store, -0002 class-definition representation, -0003 library
  choices, -0004 authentication); `docs/rules/` (FAI) and `docs/rules/nz/`
  (NZMAA — a separate rulebook, refs written `NZ.7.4(d)(iii)`; the FAI
  cross-class invariants do not hold for it — `fai-rules` lists how).
- `kanban/` — the work board (see below). `build/` — shared assembly
  attributes, the inspection, complexity, duplication and nightly mutation gates
  (`build/check-mutation.sh`, Mutato pinned in `dotnet-tools.json`), the board and
  test-lock scripts, git hooks.

## Key constraints

- **Static analysis is a gate, not advice.** C# work is not done until build,
  tests, `dotnet format --verify-no-changes`, `build/check-inspections.sh`,
  `build/check-complexity.sh` and `build/check-duplication.sh` pass. `.editorconfig` records every settled rule; never suppress without a
  justification.
- **No `for (var i = …)` loops.** `ForLoopTests` fails the build on any in
  `src/`, `tools/` or `tests/`. Use LINQ first (`Select`, `Where`, `Sum`,
  `Aggregate`, `Zip`, `Chunk`, `.Index()`, `PairsOf()`), then `foreach`. The
  allowlist is for genuinely index-driven code and needs a stated reason.
- **Trust model:** club-level tool for a small, trusted NZ group. Auth is
  required (social login via an external OIDC provider). Organisers can do
  everything; a competitor's powers come from **per-competition capture
  policy**, not a role hierarchy. No score sign-off; the **immutable event log of
  all mutations** is the audit trail.
- **Scale:** ≤ ~65 pilots, ≤ ~16 rounds per competition, ≤ 8 rounds/day, 1–2
  day events (largest corpus fixtures: 63 × 14 and 30 × 16; LADR-0001 §3 sizes
  `entry_index` at ≤ 640 rows).
- **No imposed ordering on score capture:** never gate the contest on scores
  being up to date ([NFR-4](docs/non-functional-requirements.md#nfr-4--no-imposed-ordering-on-score-capture)).
- **Proving a backend** means the store-backed suite and the BDD suite pass on
  it unchanged — so acceptance runs happen on both stores.

## Code comments

Let names and types speak. Comment only where it adds clarity the code cannot —
the *why*, a non-obvious constraint, an invariant. Every comment is:

- **Short** — two lines at most (blank comment lines, lone XML tags and lone
  ReSharper directives don't count). Anything longer belongs in the story or `docs/`.
- **Self-contained** — states its reason itself. No pointers to stories, `WI-n`,
  `docs/` files, `file:line` or counts. One exception: a rule-derived value
  carries its rule ref *and* says the rule in words
  (`// F5J 5.5.11.12 b: flight time is truncated to the whole second.`)
- **Forward-facing** — describes the code as it is. No history ("was", "now",
  "no longer", "after the refactor"), no story names, no TODOs (those go to
  `kanban/tech-debt.md` or a backlog stub).

This overrides "match the neighbours": don't copy an older comment's style, and
fix any comment on a line you change. Don't sweep untouched files.

## House-keeping rules

1. **`docs/rules/` is read-only** — derived from the official rules in
   `docs/rules/source-docs/` (FAI) and `docs/rules/nz/source-docs/` (NZMAA). It
   tracks the sport, not the product; never edit it to fit a software decision.
   Nothing we build may contravene it.
2. **Cross-reference every new requirement** against `docs/users.md`, the NFRs
   and the rule docs. On a contradiction or duplicate: flag it, propose a fix,
   **ask the owner** — never reconcile silently.
3. Never add transient information to `docs/`.
4. Ask the owner before adding anything to `docs/`.
5. Deferred technical debt goes in `kanban/tech-debt.md` as
   `- [ ] Heading. Description`.
6. A newly found feature outside the current story becomes a stub in
   `kanban/backlog/` — never a silent scope increase.
7. **A structural change and its documentation are one change.** A new or
   changed concept, aggregate or term reconciles, in the same story, the
   glossary, `aggregate-roots.md`, the class diagram (and `users.md` / NFRs
   where touched) and this file's repository map — proposed to the owner first.

## Talking to the owner

Every question, report or finding put to the owner — from any persona, skill or
subagent — is:

- **Simple and clear** — plain language, short sentences; jargon only where it
  is the sport's own word (glossary terms).
- **Forward-facing** — lead with the decision or the next step, not the history
  of how you got there. Recommend an option and say why in one line.
- **Self-contained** — cite the ref (`WI-3`, `NFR-4`, `F3K.10.2`,
  `kanban/backlog/<story>.md`, `file:line`) *and* restate in a sentence what it
  says, so the owner can answer without opening anything.
- **Grounded in a worked example** — show what each option means on a real
  contest day, with names and numbers.

For example, not "WI-4 conflicts with NFR-4 — gate or not?" but:

> **Should a missing score hold up the round's results?** WI-4 of the
> round-results story publishes a round's results only once every
> pilot has a score; NFR-4 says the contest must never wait on scores being up
> to date. Say Group B finishes round 3 but Sam's Scorer hasn't entered his
> flight yet. **Option A (recommended):** publish now — Sam shows "awaiting
> score" and everyone else's places update; they shift again when Sam's 9:42
> arrives. **Option B:** hold round 3 until Sam's score lands — nobody sees a
> provisional order, but the whole field waits on one phone. A follows NFR-4; B
> would need NFR-4 changed.

## The board and the story lifecycle

`kanban/` is the single source of truth for planned, in-flight and done work;
the lane folder *is* the status. Load the `kanban` skill before creating,
moving, citing or completing a story. A story is worked through:

- `/product-owner` — write or refine it: Test plan with named invariants, and a
  **track** that sets how much process it gets — **full** (domain behaviour:
  test-first, red tests locked), **standard** (API, reads, wiring: tests
  alongside the code), **tests-only** (coverage gaps: QA writes the tests).
- `/start-story <story>` — move it to in-progress, one plan audit (full and
  standard), then build as the track says; developers run a fast loop only.
- `/finish-story <story>` — the full gate once, then the track's gates (code
  reviewer, QA, or both), every finding fixed or recorded, then `completed/`.
- `/whats-next` — when unsure what to pick up, four ranked candidates from
  `backlog/`, `tech-debt.md` and `deferred-decisions.md`, with what, why and how.

## Skills and subagents

| Persona | Skill | Subagent |
|---|---|---|
| Product Owner | `product-owner` | `product-owner` (refine / audit on request) |
| Architect | `architect` | `architect` (review on request) |
| Architect + PO | both | `plan-auditor` (the /start-story audit) |
| Developer | `developer` (+ `csharp-expert`, `csharp-refactoring`, `msbuild`) | `developer` (contract / green) |
| QA | `qa` | `qa` (author / tests-only / verify) |
| Code Reviewer | `code-reviewer` | `code-reviewer` (review + acceptance) |
| End User | `end-user` | `end-user` |
| Rules official | `fai-rules` | — |

## Pointers

- Domain question → `docs/soaring-domain-glossary.md` first.
- "Who needs this / why" → `docs/users.md`.
- "What's the actual rule / number" → the `fai-rules` skill; never from memory.
- "What's the current API" for Marten, JasperFx, xunit.v3, CsCheck, ArchUnitNET,
  AwesomeAssertions, Reqnroll → the `context7` MCP server, not training memory.
- Codebase structure → grep or Rider search for a named symbol or an exhaustive
  list; `graphify query "<question>"` (also `graphify path "A" "B"`, `graphify
  explain "X"`) only for orientation or to find the model's own vocabulary. Its
  matches are loose and can miss the obvious file, so confirm with grep before
  relying on it. `graphify-out/` is a local, untracked cache; run `graphify
  update .` to refresh it.
- One-time setup per clone: `git config core.hooksPath build/git-hooks`.
- `global.json` pins the .NET SDK to 10.0.3xx or later, as CI uses. Distro packages
  (Ubuntu's 10.0.1xx) make `build/check-inspections.sh` hang. On "SDK not found",
  install a 10.0.3xx SDK into `~/.dotnet`, put it first on `PATH` and set
  `DOTNET_ROOT`. Never loosen the pin.
