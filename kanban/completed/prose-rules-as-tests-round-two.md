# Story — Enforce the second sweep's written rules as architecture tests

**Raised:** 2026-12-16 (a second `prose-to-test` sweep of the prose agents are fed)
**Started:** 2026-12-18

## What
Add nine architecture tests for rules that agents are currently asked to
remember, switch on one analyser rule, and fix the one real break the sweep
found: parameter literals inside stored events are written as JSON numbers,
where LADR-0001 says every decimal in an event is a JSON string.

## Why it matters
Everyone who relies on the results (`docs/users.md`: Organiser, Contest
Director, Scorer, Pilot) is protected only by rules that are actually held. Today
a competition that adopts F5J stores its working-time and landing-band literals
(`599`, `0.5`) as JSON numbers in the adoption event. A JavaScript integrator, or
SQLite's numeric affinity, may read them back as a `double`. LADR-0001 §4.6
forbids that, and §7 says the rule covers the adopted rulebook too. The other
eight tests are cheap guards on rules that hold today and are kept only by
review.

## Before starting
- Re-check every count and `file:line` below; they were measured on
  `origin/master` at `31cdf9d9` (kanban rule 8).
- The sweep's prototypes were not committed. The invariants below are the
  specification; rebuild from them.
- **The content hash must not move.** `NumberOrParamConverter` is registered in
  four sets of options: the event store (`SoarscoreEventJson`), the content hash
  (`ClassDefinitionHashing`), ingestion and the API (`ClassDefinitionIngestion`,
  copied into the HTTP options in `Composition`), and the seed emitter
  (`tools/Soarscore.SeedData/Json.cs`). Only the event-store options change.
  Changing the hashing options would give every published class definition a new
  identity.
- `GetCompetitionEventLog` serialises events with the event-store options, so the
  event-log response will also show literals as strings. That is intended.

## Decisions (owner, 2026-12-16)
**Track:** standard — tests, one analyser setting, and a change to how the
event store writes one type. No domain behaviour changes.

- **Literals in stored events become strings (option A).** The seed files keep
  bare numbers (LADR-0003's reviewable-corpus choice), and so do the content hash
  and the API. Events written before this change still read.
- **Fisher's start-up schema step may block.** `FisherConfig.cs:29` runs
  `ApplyAllConfiguredChangesToDatabaseAsync().GetAwaiter().GetResult()` once,
  while the store is built, before the first request. It becomes the blocking
  test's one named exception, as `GliderscoreReplayTests.cs` is for `float`.
- **MA0032 is on for `src/` only** (use the overload that takes a
  `CancellationToken`). Every hit gets a token or a justified local suppression:
  the Fisher line, and `Api/Program.cs`'s `RunAsync()` if it fires. The one-shot
  seed and metrics tools in `tools/` are left alone.
- **The string form is a separate converter variant.** A variant of
  `NumberOrParamConverter` in Domain, beside the existing one, writes literals
  as strings and reads strings and numbers; only `SoarscoreEventJson` registers
  it. Ingestion and the API options keep the strict original, so a posted
  `"workingTime": "599"` is still rejected as today.
- **The open-story template check is not part of this story.** It needs its own
  ruling first: stubs and blocked items vs. the full template.

*Amended 2026-12-18 after the plan audit (owner approved all three fixes): MA0032
scope, the converter variant, and the store-fixture members in WI-1. The re-audit
added one acceptance criterion that records the approved API behaviour.*

## Test plan
Not corpus-affecting: class definitions, their hashes and the seed JSON are
unchanged. Each new architecture test also has self-tests that plant violations
and look-alikes, asserts it saw files, types or routes, and reports sorted
output. Every scan of C# source skips `bin/`, `obj/` and `*.feature.cs`.

- **Invariants:**
  1. **Event decimals are strings** — starting from every `IDomainEvent` type and
     walking what `SoarscoreEventJson.Options` will write (properties, list and
     dictionary elements, polymorphic subtypes), every `decimal` and `decimal?` is
     written by `DecimalAsStringConverter`. Any converter of our own over a type
     that holds a decimal must write it as a string. The scan asserts it saw more
     than 5 decimals.
  2. **Stored literals round-trip** — on every store backend, an event carrying a
     class definition with literal, fractional and parameter-reference values
     reads back equal. Its stored JSON, as written by that store's own serializer,
     holds each literal as a string. A hand-written payload with the literal as a
     JSON number (the earlier shape) still reads through the same serializer.
  3. **The content hash and the API are unchanged** — every seed class's content
     hash is the same before and after the change. The hashing options still write
     literals as numbers, and the ingestion options still reject a string literal
     (a class definition posted with `"workingTime": "599"` fails as it does
     today).
  4. **No mutable collections** — no exported Domain type has a public property or
     field typed as, or containing, `IList`, `ICollection`, `IDictionary`, `ISet`,
     an array or a concrete mutable collection. `IReadOnly*`, `IEnumerable` and
     `Immutable*` pass.
  5. **No blocking waits** — no `.Wait(…)`, `Task.WaitAll`/`WaitAny` or
     `.GetAwaiter().GetResult()` in `src/`, except `FisherConfig.cs`. `.Result`
     is out of scope, because Domain has its own `Result` properties.
  6. **Declined rules say why** — every `.editorconfig` line that sets a
     `dotnet_diagnostic.*.severity` or a `resharper_*_highlighting` to `none`,
     `silent` or `suggestion` sits in a blank-line-separated paragraph that holds
     a `#` comment. Today the last `[tests/**.cs]` paragraph (8 lines, from line
     448) has none, so it gets one.
     The same test class also asserts that `MA0032` is a warning under
     `[src/**.cs]` with a `#` reason, so the owner's 2026-12-16 scope decision
     cannot be switched off quietly (added at review, owner approved 2026-12-18).
  7. **Product references stay in `src/`** — every `ProjectReference` in a
     `src/**/*.csproj` resolves under `src/`.
  8. **Deferred-decisions contents** — the bullet list after `**Contents**` in
     `kanban/deferred-decisions.md` equals its `## ` headings, in order.
  9. **The repository map is complete** — `AGENTS.md` names every `src/` and
     `tools/` folder that holds a `.csproj` (as `src/Name`), and every
     `.claude/agents/*.md` (as `` `name` ``).
  10. **One discriminator key** — every `[JsonPolymorphic]` type in Domain,
      Application, Infrastructure and Api sets `TypeDiscriminatorPropertyName` to
      `$kind`.
  11. **Id shape** — every exported Domain type whose name ends in `Id` is a
      readonly struct with one `Guid` field, exposed as `Value`.
- **Scenarios:** none. No user workflow changes.

## Work items
- **WI-1** Event store writes `NumberOrParam` literals as JSON strings and reads
  both strings and numbers (invariants 1–3).
  - A converter variant in Domain beside `NumberOrParamConverter` (for example a
    `literalsAsStrings` constructor flag, sharing its param-object helpers so
    nothing is copied); only `SoarscoreEventJson` registers it.
  - `IStoreFixture` gains `WriteStoredEvent` and `ReadStoredEvent`, implemented
    once per backend through that store's own event serializer, modelled on
    `ReadStoredDocument`. The store-backed test goes in
    `tests/Soarscore.Infrastructure.Tests` and uses them.
- **WI-2** Architecture tests for invariants 4–11, one class per rule, in
  `tests/Soarscore.Architecture.Tests`. Self-test sample types get names that
  cannot clash between classes.
- **WI-3** `.editorconfig`: a reason comment on the last `[tests/**.cs]`
  paragraph, and `dotnet_diagnostic.MA0032.severity = warning` for
  `[src/**.cs]`, with a dated reason. Every hit gets a token or a justified
  suppression, starting with `FisherConfig.cs:29`.
- **WI-4** Trim the prose the tests and analysers now hold:
  - In `.claude/skills/developer/SKILL.md` "Things analysers cannot see", drop
    culture-invariant formatting (CA1305, MA0011 and MA0076 already enforce it)
    and the cancellation-token item (CA2016 and MA0032).
  - In `.claude/skills/code-reviewer/SKILL.md` P1, keep only `.Result` from the
    blocking item and drop the culture line.

## Acceptance criteria
- The architecture suite, the store-backed suite on both stores and the full gate
  pass.
- With invariant 1's test, removing the WI-1 change fails the build, naming
  `NumberOrParam`.
- The CI seed corpus drift guard passes, so the seed JSON is unchanged.
- Every seed class's content hash is unchanged.
- A class definition posted with `"workingTime": "599"` is still rejected, shown
  by a test against the ingestion options.
