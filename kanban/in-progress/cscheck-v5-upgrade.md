# Story — Upgrade CsCheck to v5

**Started:** 2026-12-08

**Raised:** 2026-12-08 (dependabot PR petegee/Soarscore2#10 fails CI)

## What
Move CsCheck from 4.9.1 to 5.0.2 and migrate the property tests to its changed
API, with every test still asserting what it asserts today.

## Why it matters
Property tests are the main test style on the full track, so every user of the
board (Developer, QA) depends on them building. v5 removes `Gen.OneOfConst`, so
the test projects do not compile and the dependabot PR cannot merge. Staying on
v4 means dropping fixes and future support.

## Before starting
Premises checked 2026-12-08 against the tree and the 5.0.2 package:

- `Gen.OneOfConst` is gone in 5.0.2; its replacement is `Gen.OneOf<T>(params T[])`
  (same constants, same call shape). Verified from the package's XML docs, not
  assumed.
- `Gen.OneOfConst` appears **167 times in 41 files**: `tests/Soarscore.Domain.Tests`
  (33 files) and `tests/Soarscore.Application.Tests` (8 files). None in
  `Infrastructure.Tests`, `Acceptance.Tests`, `src/` or `tools/`. (The earlier
  "about 170" figure was inflated by `.claude/worktrees/` copies.)
- The existing 49 generator-form `Gen.OneOf(gen, gen, …)` calls still bind to the
  generator overload under v5 (a scratch build gave `Gen<int>`, not
  `Gen<Gen<int>>`), so they need no change. Re-check this on the real build.
- v5 also changes signatures of `Check.Faster*` and `Check.Exhaustive`; the tree
  uses none of them (only `.Sample`), so no change is expected there.
- v5 may draw different values for the same seed. The tech-debt item "Ranking
  property test is flaky" quotes seed `bN0bOg1V2Vc5`; that seed will no longer
  reproduce the same input after the upgrade.

## Decisions (owner, 2026-12-08)
**Track:** tests-only (approved) — touches only `Directory.Packages.props` and `tests/`; no
`src/` behaviour changes and no property is added or changed. QA writes it
directly, no audit. Not corpus-affecting (no scoring, class definition, seed data
or fixture change).

## Test plan
- **Invariants:** the migration must not weaken any test:
  - Every call replaced is a like-for-like rename: same constants, same order,
    same type argument (a diff of removed vs added lines shows only
    `OneOfConst` → `OneOf`).
  - No test is deleted, skipped, or has its iteration count, size bound or
    assertion changed.
  - Every generator that picked among constants still picks among exactly the
    same constants (including `null` entries such as the `("s", "s", "m", null)`
    unit generator, and spread forms like `OneOf([.. Corpus.All.Select(…)])`).
- **Scenarios:** none new. The existing BDD suite is untouched.

## Work items
- **WI-1** Set CsCheck to 5.0.2 in `Directory.Packages.props`.
- **WI-2** Replace every `Gen.OneOfConst(` with `Gen.OneOf(` in the 41 files.
  Where a call passes a collection-expression or a `null`, confirm it still
  compiles to the constants overload and not the generator overload; add an
  explicit type argument if it does not.
- **WI-3** Build and run the full test suite on both stores; fix any other
  compile error v5 raises (none expected) with the smallest like-for-like change.
- **WI-4** If a property now fails on a newly drawn input, do not edit the
  property: stop and raise it as a finding (it is either a real bug — a new
  **full** story — or the known flaky ranking test, which stays in
  `kanban/tech-debt.md`). Update that tech-debt item's reproduction note to say
  the old seed no longer reproduces under v5.

## Acceptance criteria
- `grep -r OneOfConst src tests tools` finds nothing.
- `Directory.Packages.props` pins CsCheck 5.0.2, and the dependabot PR's CI jobs
  (format, inspection gate, unit tests, integration and acceptance tests) pass.
- The count of property tests run is the same before and after (no test lost).
- `dotnet format --verify-no-changes`, inspections, complexity and duplication
  gates pass.
