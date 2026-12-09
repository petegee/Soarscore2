# Story — Upgrade Meziantou.Analyzer to v3

**Raised:** 2026-12-08 (dependabot PR petegee/Soarscore2#13 fails CI)
**Started:** 2026-12-08

## What
Move Meziantou.Analyzer from 2.0.257 to 3.0.344 and get the build clean again,
either by fixing the code the new rules flag or by settling a justified
`.editorconfig` severity for them.

## Why it matters
Static analysis is a gate, so the build is red until the new rules are dealt
with, and the dependabot PR cannot merge. Pinned at v2 the analyzer ages
without anyone noticing.

## Before starting
Re-verify (rule 8) against the PR build before acting on these:
- MA0051 (method over 100 lines) flags the seed-class methods in
  `tools/Soarscore.SeedData` — `SeedF3B.cs` (131 lines), `SeedF3F.cs` (112),
  `SeedF3K.cs` (170), `SeedF5J.cs` (124), `SeedF5K.cs` (132). Splitting
  declarative class definitions may add noise; the owner should decide between
  splitting and a justified severity setting.
- MA0054 (embed the caught exception as `innerException`) flags the
  `FormatException` catch in `src/Soarscore.Api/Auth/AuthSettings.cs`. Passing
  the exception on is a small, safe fix.
- Other rules may appear once these are cleared.

## Verified 2026-12-08
Checked against the failing PR build (run 47955301537). Premises hold, with one
correction: v2 did not measure expression-bodied properties, v3 does. The five
seed `Definition => new() { … }` properties are therefore newly counted by
MA0051, though the 100-line limit itself is unchanged (`.editorconfig`, decided
2026-10-21, exempt in `tests/**` only). `SeedF3B.cs:162` (131), `SeedF3F.cs:72`
(112), `SeedF3K.cs:228` (170), `SeedF5J.cs:167` (124), `SeedF5K.cs:309` (132) and
`AuthSettings.cs:168` (MA0054) are the only errors. Other seed files stay under
the limit. Further rules may surface once these clear.

## Decisions (owner, 2026-12-08)
**Track:** standard — analyzer bump, `.editorconfig` and a behaviour-preserving
fix; no domain behaviour or corpus change.

**New v3 inspection rules (owner, 2026-12-08):** fix all six rather than
decline them, including MA0188: the `IClock` port is replaced by
`System.TimeProvider` (`IClock` and `SystemClock` deleted; handlers take
`TimeProvider`; the test fakes keep the name `FakeClock` and derive from
`TimeProvider`; registered as `TimeProvider.System`).

**MA0051 on the seed classes:** exempt `tools/Soarscore.SeedData/**.cs` with a
one-line justification (declarative class data that reads best top to bottom,
like the tests exemption). The 100-line limit stays enforced everywhere else.

## Test plan
- **Invariants:** the seed JSON emitted into `tools/Soarscore.SeedData/json/` is byte-identical before
  and after (the split or exemption changes no class data); the invalid-base64
  failure still throws `InvalidOperationException` with the same message and now
  carries the `FormatException` as `InnerException`.
- **Scenarios:** none new; existing acceptance and `CompositionGuardTests` stay
  green. Not corpus-affecting.

## Work items
- **WI-1** Bump Meziantou.Analyzer to 3.0.344 in `Directory.Packages.props`.
- **WI-2** Pass the caught `FormatException` as `innerException` in
  `AuthSettings.cs:168`; add `Mock_refuses_a_non_base64_signing_key` to
  `tests/Soarscore.Architecture.Tests/CompositionGuardTests.cs` (boot with
  `--Soarscore:Auth:Mode=mock --Soarscore:Auth:Mock:SigningKey=not!base64`;
  expect `InvalidOperationException` matching `*not valid base64*` with a
  `FormatException` as `InnerException`).
- **WI-3** Add a `[tools/Soarscore.SeedData/**.cs]` section to `.editorconfig`
  setting `dotnet_diagnostic.MA0051.severity = none`, with the justification
  and `(Decided 2026-12-08.)`; update the MA0051 limit comment to say the rule
  is exempt in tests and the seed classes.
- **WI-4** (delivered: MA0244 double parameter plus cast in three theories;
  MA0054 inner exception in `AuthorizationPipelinePropertyTests`; MA0154 langword;
  MA0185 plain interpolation; MA0188 `TimeProvider`; MA0190 partial regex
  properties; MA0193 explicit `MidpointRounding.ToEven`; MA0194 merged `is`
  patterns.) Clear any further v3 rules that appear; each is fixed or given a
  justified `.editorconfig` entry. Gate: build, tests, format, inspections,
  complexity, duplication all pass.

## Acceptance criteria
- Build and all gates pass with 3.0.344; dependabot PR petegee/Soarscore2#13 goes green.
- Seed corpus check shows no diff in `json/`.
- The new non-base64 signing-key test asserts the inner `FormatException`.

## Plan audit 2026-12-08
Corrected after audit (owner approved): no invalid-base64 test existed, so WI-2
adds one; WI-3 also refreshes the MA0051 comment. Everything else verified clean.
