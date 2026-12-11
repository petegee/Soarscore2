# Story — Enforce written code rules as architecture tests

**Raised:** 2026-12-11 (a `prose-to-test` sweep of the prose agents are fed)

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
- **Owner:** OK the `docs/high-level-architecture.md` edit in WI-1.
- **Owner:** confirm the two defaults marked *proposed* under Decisions.
- **Owner:** should LADR-0003 say that Swagger UI is not an application UI? It
  currently lists "any hosted UI" as rejected. No `docs/` edit is planned until
  you say so.
- The sweep's prototypes were not committed. The invariants below are the
  specification; rebuild from them.

## Decisions (owner, 2026-12-11)
**Track:** standard — tests, plus one behaviour-preserving type change in a query
result. No domain behaviour changes. Not corpus-affecting.

- **Comments are two lines at most.** Lines with no words (a bare `//`, a lone
  XML tag) don't count.
  - *Proposed:* existing long blocks go in a per-file baseline that may only
    shrink (3003 blocks in 604 files, 974 of them in `src/`). Rewriting them all
    here would break "don't sweep untouched files".
- **No `double` or `float`, anywhere.** The draw matrix statistics become
  `decimal`.
  - *Proposed:* one named exception,
    `tests/Soarscore.Acceptance.Tests/GliderscoreReplayTests.cs`, which rounds
    through `float` on purpose to reproduce GliderScore's 32-bit values.
- **Swagger UI is not a UI of the application** (NFR-3 is not breached by it).
- **Claude and opencode agent files share one body.**

## Test plan
Not corpus-affecting. Every test also: has self-tests that plant violations and
look-alikes; asserts it saw files, types or routes; reports sorted output.

- **Invariants:**
  1. **Adoption inventory** — every `class-definition.check-N` string literal in
     `src/` has an item `N.` in the "Validated at adoption" section of
     `high-level-architecture.md`.
  2. **Comment length** — no file gains a block of more than two worded comment
     lines. A block is comments on adjacent lines; a trailing comment starts a
     new block. Covers `src/`, `tools/`, `tests/`.
  3. **Comment pointers** — no file gains a comment line naming `WI-n`, `TODO`,
     `docs/`, `kanban/`, `AGENTS.md`, `File.cs:12` or a hyphenated or
     underscored `.md` name (so the generated `index.md` is not flagged).
     Per-file baseline, shrink only (1866 lines in 501 files).
  4. **Layer placement** (csproj) — Domain references nothing; Application only
     Domain; Marten, Fisher, Npgsql and Sqlite only in Infrastructure and its
     tests and the acceptance tests; Domain and Application tests reference no
     store, Testcontainers, `Mvc.Testing`, Infrastructure or Api.
  5. **Rejected libraries** — none of those LADR-0003 rejects (Swashbuckle UI
     excepted) appears in any csproj or `Directory.*.props`.
  6. **Inline projections** — no `ProjectionLifecycle.Async`, snapshot lifecycle,
     `Snapshot<T>()` or `AddAsyncDaemon`.
  7. **Clock and ids** — no `DateTime`/`DateTimeOffset` `Now`, `UtcNow`, `Today`
     or `Guid.NewGuid` in `src/`.
  8. **Immutable domain** — no public Domain type has a public setter or a
     writable public field; `init` is allowed.
  9. **Both stores** — every abstract `IStoreFixture` suite has a PostgreSQL and
     a SQLite subclass; every class on `PostgresFixture` is tagged
     `Category=Storage`.
  10. **Suppressions** — every `SuppressMessage` has a `Justification`; every
      `#pragma warning disable` and `ReSharper disable` has a comment on the
      same line or directly above.
  11. **No binary floating point** — no `double` or `float` type or literal in
      `src/`, `tools/` or `tests/`, bar the named exception.
  12. **No skipped tests** — no `Skip`, `SkipWhen`, `SkipUnless`, `Assert.Skip`.
  13. **Board format** — open stories carry no `**Status:**` line; every
      top-level bullet in `tech-debt.md` is `- [ ] `.
  14. **Agent copies** — each `.claude/agents/*.md` has an `.opencode/agents/`
      file of the same name with the same text after the front matter.
- **Scenarios:** none; no user workflow changes. The existing draw-matrix handler
  tests pin the statistics.

## Work items
- **WI-1** Invariant 1, and add checks 23, 24, 26, 28, 29 and 30 to the
  inventory, one line each in the file's form.
- **WI-2** Invariants 2 and 3 with their baselines. A comment's rule citation
  stays (LADR-0002 §6); it has to fit in two lines.
- **WI-3** Invariants 4 and 5.
- **WI-4** Invariants 6, 7, 8 and 12.
- **WI-5** Invariant 11: `GetDrawMatrix` statistics to `decimal`, and the tests
  that use `double` or `float`. Attributes cannot take `decimal`, so theory data
  moves to strings, integers or member data.
- **WI-6** Invariants 9, 10, 13 and 14.

## Acceptance criteria
- Each of the 14 invariants has a test that fails when its violation is planted
  and passes on the finished tree.
- Raising a comment-baseline count fails; so does leaving a count higher than
  the file now has.
- The draw matrix query returns the same mean and mean absolute deviation, to
  within 1e-9, as numbers.
- The full `/finish-story` gate passes.

## Known limits
- Comment pointers: history words, counts and one-word document names pass.
- Suppressions: any comment directly above counts as a reason.
- Layer and library tests read direct references only.
- Immutability does not look at mutable collection types.

## Out of scope
- Dropped as already enforced: routes only through `MapCommand`/`MapQuery`
  (`AnonymousRouteTests`).
- The licence check and `PublicAPI.Shipped.txt` baseline LADR-0003 promises and
  the tree lacks (recorded in `kanban/tech-debt.md`).
