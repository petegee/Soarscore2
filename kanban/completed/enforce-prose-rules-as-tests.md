# Story — Enforce written code rules as architecture tests

**Raised:** 2026-12-11 (a `prose-to-test` sweep of the prose agents are fed)
**Started:** 2026-12-11

## What
Turn rules that agents are asked to remember into unit tests in
`tests/Soarscore.Architecture.Tests` that fail the build when a rule is broken.

## Why it matters
Whoever relies on the results (`docs/users.md`: Organiser, Contest Director,
Scorer, Pilot) is protected only by rules that are actually held. A rule that
depends on a reviewer noticing it is eventually missed: the architecture
document's list of adoption checks says it is complete and lacks six.

## Before starting
- Re-count every figure below; they were measured on `origin/master` at
  `b3291070` or on a working tree of the same day (kanban rule 8).
- The comment rewrite (WI-2) touches about 600 files. Owner, 2026-12-11: start
  the story now and **do WI-2 and WI-3 last**, after the other open story
  branches have merged into `master` and this branch has taken them in.
- The sweep's prototypes were not committed. The invariants below are the
  specification; rebuild from them.

## Decisions (owner, 2026-12-11)
**Track:** standard — tests, plus one behaviour-preserving type change in a query
result. No domain behaviour changes. Not corpus-affecting.

- **Comments are two lines at most, and every long comment is rewritten.** No
  baseline: 2999 blocks in 604 files, 974 of them in `src/`. Lines with no words
  (a bare `//`, a lone XML tag) don't count.
- **No comment points elsewhere, and every offending line is cleared.** No
  baseline: 1866 lines in 501 files, many of them inside the long blocks above.
- **No `double` or `float`, anywhere.** The draw matrix statistics become
  `decimal`.
  - One named exception,
    `tests/Soarscore.Acceptance.Tests/GliderscoreReplayTests.cs`, which rounds
    through `float` on purpose to reproduce GliderScore's 32-bit values.
- **Swagger UI is not a UI of the application** (NFR-3 is not breached by it),
  and LADR-0003's "API documentation" row is amended to say so (approved).
- **Claude and opencode agent files share one body.**
- **The `docs/high-level-architecture.md` edit in WI-1 is approved**: one line
  each for checks 23, 24, 26, 28, 29 and 30.

## Test plan
*Amended 2026-12-11 after the plan audit (owner approved all seven fixes).*

Not corpus-affecting. Every test also: has self-tests that plant violations and
look-alikes; asserts it saw files, types or routes; reports sorted output.
Every scan of C# source reads `*.cs` under `src/`, `tools/` and `tests/`
(narrower where an invariant says so), skipping `bin/`, `obj/` and the generated
`*.feature.cs`.

- **Invariants:**
  1. **Adoption inventory** — every `class-definition.check-N` string literal in
     `src/` has an item `N.` in the "Validated at adoption" section of
     `high-level-architecture.md`.
  2. **Comment length** — no comment block has more than two worded lines. A
     block is comments separated by nothing or only blank lines, so a blank line
     does not split one; a trailing comment starts a new block. A line that is
     only a `ReSharper disable` or `restore` directive is not worded. No
     baseline.
  3. **Comment pointers** — no comment line names `WI-n`, `TODO`, `docs/`,
     `kanban/`, `AGENTS.md`, `File.cs:12` or a hyphenated or underscored `.md`
     name (so the generated `index.md` is not flagged). No baseline.
  4. **Layer placement** (what each project file itself declares, not what
     `Directory.Build.props` adds to all) — Domain declares no reference;
     Application only Domain; Marten, Fisher, Npgsql and Sqlite only in
     Infrastructure and its tests and the acceptance tests; Domain and
     Application tests reference no store, Testcontainers, `Mvc.Testing`,
     Infrastructure or Api.
  5. **Rejected libraries** — no csproj or `Directory.*.props` names one of these
     packages or its `Name.*` family: MediatR, WolverineFx, Wolverine, AutoMapper,
     FluentValidation, FluentAssertions, Shouldly, Moq, Alba, NetArchTest.Rules,
     Newtonsoft.Json, Swashbuckle (all but `Swashbuckle.AspNetCore.SwaggerUI`),
     NSwag, Scalar, Microsoft.EntityFrameworkCore, Serilog, Autofac, Lamar,
     FsCheck, SpecFlow, coverlet, ReportGenerator, EventStore.Client,
     KurrentDB.Client, NRules, RulesEngine, FastEndpoints, Aspire, LanguageExt,
     CSharpFunctionalExtensions.
  6. **Inline projections** — no `ProjectionLifecycle.Async`, snapshot lifecycle,
     `Snapshot<T>()` or `AddAsyncDaemon`.
  7. **Clock and ids** — no `DateTime`/`DateTimeOffset` `Now`, `UtcNow`, `Today`
     or `Guid.NewGuid` in `src/`.
  8. **Immutable domain** — no Domain type visible outside its assembly has a
     public setter or a writable public field; `init` is allowed.
  9. **Both stores** — every abstract `IStoreFixture` suite has a PostgreSQL and
     a SQLite subclass; every class on `PostgresFixture` is tagged
     `Category=Storage`.
  10. **Suppressions** — every `SuppressMessage` has a `Justification`; every
      `#pragma warning disable` and `ReSharper disable` has a comment on the
      same line or directly above.
  11. **No binary floating point** — in code, not words: no `double` or `float`
      keyword, `System.Double` or `System.Single`, or real-number literal without
      an `m` suffix, bar the named exception.
  12. **No skipped tests** — no `Skip =`, `SkipWhen =` or `SkipUnless =` argument
      on a test attribute; no call to `Assert.Skip`, `Assert.SkipWhen` or
      `Assert.SkipUnless`; no `@ignore` tag in a `.feature` file. LINQ `.Skip(n)`
      is not a skip.
  13. **Board format** — no story in `backlog/`, `blocked/` or `in-progress/` has
      a line starting `**Status:**`; every top-level bullet in `tech-debt.md`
      starts `- [ ] `.
  14. **Agent copies** — each `.claude/agents/*.md` has an `.opencode/agents/`
      file of the same name with the same text after the front matter.
- **Scenarios:** none; no user workflow changes. The existing draw-matrix handler
  tests pin the statistics.

## Work items
- **WI-1** Invariant 1, and add checks 23, 24, 26, 28, 29 and 30 to the
  inventory, one line each in the file's form.
- **WI-2** Rewrite every long comment and every comment with a pointer. Keep the
  *why*, a constraint or an invariant, stated so it stands alone; drop history and
  restatement. What will not fit is left to git history, not moved to `docs/`.
  Every rule citation stays (LADR-0002 §6): where it was written as a path into
  `docs/rules/`, keep the rule ref and say the rule in words. Commit the rewrite
  on its own, apart from any code change.
- **WI-3** Invariants 2 and 3.
- **WI-4** Amend LADR-0003's "API documentation" row: Swashbuckle's SwaggerUI
  package serves the in-box spec for exploring the API and is not an application
  UI (NFR-3); Swashbuckle's generator, NSwag and Scalar stay rejected. Then
  invariants 4 and 5.
- **WI-5** Invariants 6, 7, 8 and 12.
- **WI-6** Invariant 11: `GetDrawMatrix` statistics to `decimal`, and the tests
  that use `double` or `float`. Attributes cannot take `decimal`, so theory data
  moves to strings, integers or member data. The `typeof(double)` and
  `typeof(float)` branches in `AuthorizationPipelinePropertyTests` go.
- **WI-7** Invariants 9, 10, 13 and 14.

## Acceptance criteria
- Each of the 14 invariants has a test that fails when its violation is planted
  and passes on the finished tree.
- No comment block over two lines and no pointer line remains, and neither
  comment rule has a baseline.
- The rewrite commit changes comments only: every `.cs` file has the same token
  sequence before and after (a one-off check, not a committed test).
- Every rule reference (such as `F5J 5.5.11.12 b`) found in a file's comments
  before the rewrite is still in that file after it (same one-off check). A
  rule reference is a match of `F[35][BFJKL](\.\d+)+( [a-z]\b)?`,
  `NZ\.\d+(\.\d+)*(\([a-z]+\))*( [a-z]\b)?`, `\b5\.5(\.\d+)+( [a-z]\b)?` or
  `\b[A-C]\.\d+(\.\d+)+( [a-z]\b)?` (general rules).
- The draw matrix query returns the same mean and mean absolute deviation, to
  within 1e-9, as numbers.
- The full `/finish-story` gate passes.

## Known limits
- Inferred `double`s pass: `ints.Average()`, `TimeSpan.TotalSeconds`, CsCheck's
  `Gen.Double`.
- Comment pointers: history words, counts and one-word document names pass.
- Suppressions: any comment directly above counts as a reason.
- Layer and library tests read direct references only.
- Immutability does not look at mutable collection types.

## Out of scope
- Dropped as already enforced: routes only through `MapCommand`/`MapQuery`
  (`AnonymousRouteTests`).
- The licence check and `PublicAPI.Shipped.txt` baseline LADR-0003 promises and
  the tree lacks (recorded in `kanban/tech-debt.md`).
