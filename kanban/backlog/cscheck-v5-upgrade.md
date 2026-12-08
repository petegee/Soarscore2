# Story — Upgrade CsCheck to v5

**Raised:** 2026-12-08 (dependabot PR petegee/Soarscore2#10 fails CI)

## What
Move CsCheck from 4.9.1 to 5.0.2 and migrate the property tests to its changed
API, with every test still asserting what it asserts today.

## Why it matters
v5 removes `Gen.OneOfConst`, so the test projects do not compile and the
dependabot PR cannot merge. Property tests are the main test style on the
full track, so staying on v4 means dropping fixes and future support.

## Before starting
- Look up the v5 replacement for `Gen.OneOfConst` and any other removed or
  renamed members (context7), rather than assuming one.
- Re-verify the scope: `Gen.OneOfConst` is used in about 170 places across
  `tests/Soarscore.Application.Tests` and probably other test projects.
- Tests only change mechanically here; do not weaken any property.
