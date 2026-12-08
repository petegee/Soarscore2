# Story — Upgrade Meziantou.Analyzer to v3

**Raised:** 2026-12-08 (dependabot PR petegee/Soarscore2#13 fails CI)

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
