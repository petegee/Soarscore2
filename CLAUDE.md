# CLAUDE.md — Soarscore

Master context for all Claude sessions/agents on this repo. Keep it succinct;
only add fundamentals here; grow it as the project matures but be mindful of 
size and each addition should be justifiable. If something here goes stale, fix it. 

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

When the user types `/graphify`, use the installed graphify skill or instructions before doing anything else.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- Dirty graphify-out/ files are expected after hooks or incremental updates; dirty graph files are not a reason to skip graphify. Only skip graphify if the task is about stale or incorrect graph output, or the user explicitly says not to use it.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).


## What this is

Soarscore is a **scoring and running system for radio-control glider
competitions** (FAI classes F3B, F3J, F3K, F5J, F5K, F5L). It manages master
data, competition setup, fair round-by-round draws, raw score capture, score calculation, 
and results reporting.

The fundamental domain concept glossary is here: docs/soaring-domain-glossary.md 
No new concepts should be added; always stop and surface to the user any new
concepts and justification for adding them. Do not add to the glossary without
explicit approval.

## Project status
Currently under active green-field development. There are no current users, 
and no existing real data that needs to be preserved, or migrated.

## Repository map

- `src/Soarscore.Domain` — the aggregates as immutable state + `Apply` folds
  (`Person`, `Competition`, `Entry`, `PublishedClassDefinition`, `PilotGroup`), decide
  functions returning `Result<T>`, and the scoring engine. No dependency
  outside the BCL — enforced at build by `Soarscore.Architecture.Tests`.
- `src/Soarscore.Application` — the hexagonal core: `IDispatcher`,
  `ICommand`/`IQuery` handlers, the `IEventStore` / `IPeopleQuery` / `IClock`
  ports, and read-model projection functions (e.g. `PeopleProjection`).
  Depends on Domain only — never Marten.
- `src/Soarscore.Infrastructure` — the only project allowed to reference **an
  event store**, and it references two: Marten/PostgreSQL and Fisher/SQLite,
  chosen at composition time by `Soarscore:Store` (`postgres` | `sqlite`). The
  adapter bodies (`JasperFxEventStore`, the `Document*Query` adapters, the four
  projection folds) are written against the store-agnostic `JasperFx.Events`
  contracts and name neither store; what is per-backend is a composition root
  (`MartenConfig` / `FisherConfig`) plus a handful of small subclasses. Inline
  projections only, never the async daemon — see `docs/ladr/ladr-0001-event-store.md`.
- `src/Soarscore.Api` — ASP.NET Core Minimal API front door.
  `MapCommand`/`MapQuery` are the only routing surface — verbs, never nouns.
- `tests/Soarscore.Domain.Tests`, `tests/Soarscore.Application.Tests` — unit
  and property-based (CsCheck) tests driven through fakes; no store, no HTTP.
- `tests/Soarscore.Architecture.Tests` — ArchUnitNET layer rules plus the
  route-shape reflection test (endpoints must be GET/POST only).
- `tests/Soarscore.Infrastructure.Tests` — store-backed tests, each written once
  against `IStoreFixture` and run against **every** supported backend: a real
  PostgreSQL via Testcontainers (tagged `Trait("Category", "Storage")` so a fast
  local loop can filter them out) and a Fisher/SQLite temp file (untagged — it
  needs no Docker and belongs in the fast loop). A backend Soarscore claims to
  support is one that passes this whole suite, and the BDD suite, unchanged.
- `kanban/` — the work board. Stories live in one of four lane folders and their
  plans are cited from code as `WI-n`. See "Working the board" below.
- `build/AssemblyAttributes.cs` — the one assembly-level decision every project
  shares (CA1014: the assemblies are explicitly not CLS-compliant). Compiled
  into every project by `Directory.Build.props`.
- `docs/ladr/` — architecture decision records binding the choices above
  (`ladr-0001-event-store.md`, `ladr-0003-library-choices.md`,
  `ladr-0004-authentication.md`).
- `docs/rules/` — the rule knowledge base. `source-docs/` is the verbatim
  official text; the files above it are condensed, software-relevant summaries.
  See House-keeping rule 1.
- `docs/rules/nz/` — the **NZMAA** New Zealand rules, same structure and same
  read-only discipline. A *separate rulebook by a separate body*, not FAI
  variations; refs are written `NZ.7.4(d)(iii)`. The FAI cross-class invariants do
  not hold for these classes — the `fai-rules` skill lists how.
- `docs/soaring-domain-glossary.md`, `docs/soaring-domain-class-diagram.md` —
  the domain concepts and their relationships. Approval required to change.
- `docs/competition-class-notation.md` — the notation for writing a Competition
  Class by hand, isomorphic to the class diagram.
- `tools/Soarscore.SeedData/` — seven FAI classes and the NZ national ALES
  classes, authored in C#. They are the model's test: anything they cannot
  express is a gap in the model. The NZ classes are there because they are a
  *different* rulebook — they found four gaps the FAI corpus could not.
  Canonical JSON is emitted into `tools/Soarscore.SeedData/json/`.
- `docs/high-level-architecture.md`, `docs/aggregate-roots.md` — intended shape
  of the system.
- `docs/non-functional-requirements.md` — NFR-1 … NFR-4.
- `docs/users.md` — who needs this and why.
- `.claude/skills/fai-rules/` — agent skill for looking up, citing and
  compliance-checking the rules — FAI and NZMAA — without loading whole rule
  volumes. (Named for the FAI; the corpus is now broader than the name.)


## Testing approach

- Unit and property-based (CsCheck) tests per layer remain the default —
  see Repository map.
- As features reach true end-to-end, user-centric workflows, cover them with
  **BDD/Gherkin-style acceptance tests** (Given/When/Then) exercising the
  workflow end-to-end. This is a routine part of the testing approach once a
  feature has a real user-facing workflow to cover, not an optional extra.
  `tests/Soarscore.Acceptance.Tests` runs against one store per run, selected by
  `SOARSCORE_TEST_STORE` (`postgres`, the default, or `sqlite`) — so proving a
  backend means running it twice, once per store. CI holds this for the
  GliderScore corpus: strict-mode replay on both stores plus the offline
  corpus-contract gates, every run.
- During planning, identify where **property-based testing** (CsCheck) will
  add value and be appropriate — a genuine invariant, algorithm, or class of
  input where example-based tests would leave gaps (e.g. draw fairness, score
  calculation, drop-worst rules, normalisation) — and **articulate the
  invariant explicitly** as part of the plan. A named invariant is what makes
  the property test meaningful; identifying it during planning, not
  implementation, is what ensures it stays held true rather than getting
  discovered after the fact.

## Domain in one screen
Domain diagram is here: docs/soaring-domain-class-diagram.md - as with the glossary
this cannot be changed without approval.


## Core architectural law: Competition Class model vs. core system

**The core system must not know about any specific competition class.** All
variance between classes (F3B, F3J, F3K, F5J, F5K, F5L, and any future class)
is encapsulated in a **Competition Class** — a data-driven definition
(group-score basis, drop-worst rule, tasks, metrics, penalties, landing
table). The core system reads and interprets class models generically; it
never branches on discipline.

**The test:** if adding or changing a competition class requires editing code
outside that class's own model/definition, the core system has leaked a
class-specific assumption and the design is wrong — not the class.

This is not a style preference! Treat it as a constraint on
every design and code decision.

Backing detail: [NFR-1](docs/non-functional-requirements.md#nfr-1--one-centralised-flexible-competition-class-model)
(one place that knows a class's shape), [NFR-2](docs/non-functional-requirements.md#nfr-2--additive-only-extensibility-for-new-competition-types)
(extension is additive-only).

## Key constraints

- **Static analysis is a gate, not advice.** Before declaring C# work done, run
  `build/check-inspections.sh` (after a build). It covers the Rider-only
  inspections the compiler never reports. `.editorconfig` is the record of every
  settled rule: before declining or suppressing a finding, read the matching
  entry, and record any new decline there with a dated reason. Never add
  `SuppressMessage`, `#pragma` or `ReSharper disable` without a justification.
- **Trust model:** club-level tool for a small, trusted NZ group. **Auth is
  required** (owner decision 2026-09-14, replacing the original "no auth"
  stance): people register via social login through an external OIDC provider;
  Organisers can do everything; a competitor's powers — such as entering
  scores — are governed by **per-competition capture policy**, not by a role
  hierarchy. No score sign-off; an **immutable event log of all mutations**
  remains the auditability backbone. See
  `kanban/completed/authentication-and-authorisation.md`.
- **Scale:** ≤ 20 pilots, ≤ 8 rounds/day, 1–2 day events;
- **No imposed ordering on score capture:** never gate the contest on scores
  being up to date — [NFR-4](docs/non-functional-requirements.md#nfr-4--no-imposed-ordering-on-score-capture).

## House-keeping rules

1. **`docs/rules/` is derived from the official FAI rules 
   (`docs/rules/source-docs`) and is read-only to the 
   software process.** Do **not** edit it to fit new software
   requirements or MVP-scoping decisions — it tracks the sport, not the product.
   Any requirement or software we generate **must not contravene** these rules
2. **Every new requirement must be cross-referenced against the existing
   requirements before it lands.** Check `docs/users.md`,
   `docs/non-functional-requirements.md`, and the rule docs for anything the
   addition contradicts or duplicates. If you find an inconsistency, **flag it
   and propose a fix, then ask the user before applying it** — surface the
   conflict with a recommended resolution rather than silently reconciling it
   yourself.
3. Agents must not add transient information to anything /docs
4. Agents must ask the user before adding anything in /docs
5. Any residual technical debt identified or intentionally deferred during
   implementing a feature can go into `kanban/tech-debt.md` as a checklist item
   `[ ] tech debt heading. Description`
6. Any newly identified feature that would be out of scope of the current
   feature becomes a new story stub in `kanban/backlog/` — never a silent scope
   increase on the story in hand.
7. **A structural change and its documentation are one change.** Adding or
   changing a domain concept, aggregate, or glossary term requires the *same*
   story to reconcile the source-of-truth docs — `docs/soaring-domain-glossary.md`,
   `docs/aggregate-roots.md`, `docs/soaring-domain-class-diagram.md`, and, where
   touched, `docs/users.md` / `docs/non-functional-requirements.md` — and
   `CLAUDE.md`'s own Repository map and counts. New aggregate root → a section in
   `aggregate-roots.md` and an `<<aggregate root>>` class in the class diagram;
   new term → a glossary entry. Propose the edits and get approval first (rules
   3–4; glossary changes need explicit concept approval). A change that lands
   without that reconciliation is unfinished — that gap is how `PilotGroup` stayed
   missing from all three docs, and `CLAUDE.md` drifted to "NFR-1 … NFR-3" and a
   four-aggregate list, between 2026-10-17 and 2026-10-19.

## Working the board

`kanban/` is the single source of truth for what is planned, in flight and done.
Four lanes — `backlog/`, `in-progress/`, `completed/`, `blocked/` — plus two
standing inventories at `kanban/` root: `tech-debt.md` (deferred debt, rule 5)
and `deferred-decisions.md` (things decided *not* to do yet, with the reasoning —
read it before "fixing" something that looks missing).

1. **One story = one markdown file**, named for the work (`catalogue-choice-draws-plan.md`).
   It starts as a short stub in `backlog/` — What, Why it matters, Before starting —
   and grows its plan (`WI-n` work items) in place. Code cites work items by path
   and number; keep the filename stable so those citations survive.
2. **Move the file between lane folders as the work progresses** — `git mv`, so
   history follows. That move *is* the status change; the lane, not prose, is the
   truth. Update the `**Status:**` header line in the same commit — and, in that
   same commit, re-point every citation to the old path. Code comments and other
   board files cite a story by full path (`kanban/<lane>/<name>.md`), so a lane
   move silently breaks them: `grep -rn "kanban/<oldlane>/<name>.md"` and fix
   each — `CLAUDE.md`'s own references included. A story whose work is delivered
   *under another story* is still moved here when that work lands — do not leave
   a finished story in `backlog/`. **Run this check before finishing the move**
   (it lists any citation whose target file no longer exists, ignoring the
   `completed/` historical record and generated `graphify-out/`):

   ```sh
   grep -rEoh 'kanban/(backlog|in-progress|completed|blocked)/[A-Za-z0-9._-]+\.md' \
     $(git ls-files '*.md' '*.cs' '*.props' '*.http' | grep -vE '^(kanban/completed/|graphify-out/)') \
     | sort -u | while read -r p; do [ -f "$p" ] || echo "STALE CITATION: $p"; done
   ```
3. **Take a story into `in-progress/` before writing code**, and keep the lane
   thin — finish or park before pulling another.
4. **Park to `blocked/`** when something outside the story stops it, recording the
   blocker and what would unblock it in the file.
5. **On completion**, move to `completed/`, set the status header, and reconcile
   `tech-debt.md` and `deferred-decisions.md` — tick what the story discharged,
   add what it deferred. Completed stories are the historical record: never edit
   them to match later reality, and never delete one.
6. **Plans in `completed/` describe the tree as built.** Read them as history, not
   instructions; where two disagree, the newer one wins and says so. They cite
   `file:line` and test counts that drift — re-verify before acting on one. The
   same holds for *live* code comments that assert a count or a `file:line`: they
   are claims, not facts — re-check any you touch (the `HandlerRegistrationTests`
   sanity floor has re-staled twice).
7. **State lives in the tree, not in a status document.** Do not write a
   point-in-time audit of "what the code does not do" — it is stale on the next
   commit and outlives its accuracy. Open work is a `backlog/` story; a settled
   non-decision is a `deferred-decisions.md` entry.
8. **A story is a point-in-time claim — re-verify its premises before acting, even
   in `backlog/`.** Its `file:line` citations, counts, and "this exercises X"
   rationales can be false by the time it is picked up. Check them against the
   tree first; if a premise is wrong, correct the story (with a dated note) before
   building on it, rather than implementing a story whose reason no longer holds
   (`f3j-international-flyoff`'s central premise was false when it was audited).

### Agent QA gates

Each transition is gated by a sub-agent, not self-review alone:

- **Before writing code** — once the story is in `in-progress/`, fork a sub-agent
  to audit it first: re-verify its premises against the tree (board rule 8), check
  its `file:line` citations and counts still hold, and confirm its work items are
  complete and consistent with the binding constraints, `deferred-decisions.md`,
  and the glossary. **Continue only if the audit is clean.** If it flags a
  problem, stop and ask the user — do not implement a story whose premise or plan
  is faulty.
- **On completion** — before `git mv`-ing to `completed/`, fork a sub-agent to run
  a post-implementation review against the story: does the implementation satisfy
  every work item and acceptance criterion, hold the binding constraints, and meet
  the citation and doc-hygiene rules (board rules 2 and 7)? Is the test coverage
  real rather than nominal? Fix any gap, or record it as a follow-up — a backlog
  stub (board rule 6) or `tech-debt.md` (house rule 5) — before the story
  completes. The review must run the **`code-review`** skill over the story's
  diff and the **`official-dotnet`** skill's guidance as a checklist, and report
  both; each finding is fixed or recorded as above.
  It must also run `build/check-inspections.sh`, list every suppression and every
  new `.editorconfig` `none` entry the diff adds and judge each justification, and
  check what analysers cannot: Domain stays BCL-only, culture-invariant formatting
  in `src`/`tools`, no class-specific branching, cancellation tokens passed
  through, and that the Postgres acceptance run happened.
- **While implementing** — the implementing agent uses the **`official-dotnet`**
  skill for all C# / .NET work in the story, not only at review time.

## Pointers

- Start any domain question at `docs/soaring-domain-glossary.md`.
- "Who needs this / why" → `docs/users.md`.
- "What's the actual rule / number" → the `fai-rules` skill (class doc first,
  then family, then general; verbatim source text on demand).
- "What's the actual API / current syntax" for a chosen library (Marten,
  xunit.v3, CsCheck, ArchUnitNET, AwesomeAssertions) → the `context7` MCP
  server, rather than answering from training memory.
