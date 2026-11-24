# Story — Report every validation failure at once, not just the first

**Raised:** 2026-11-25 (owner request)

## What

Make the aggregate decide functions collect and return **all** the validation
failures they find in one call, rather than returning on the first. Today a
command that breaks two rules reports only the first; the caller fixes it,
re-submits, and meets the second. The `Result<T>` type already carries a list of
`Defect`s for exactly this (`src/Soarscore.Domain/Result.cs:28-66`), and the
class-definition adoption checks already return every failure they find
(`Validate() → IReadOnlyList<Defect>`, LADR-0003). The gap is the per-command
decide functions (`Entry.OpenFlight`, `Entry.CaptureMeasurement`,
`Competition.RegisterCompetitor`, `Person.Register`, and the rest), which
short-circuit.

## Why it matters

The Organiser setting up a competition and the Scorer capturing a score
(`docs/users.md`) both correct bad input by trial and error today. A definition
or a capture that is wrong in two ways takes two round trips to surface, and a
field Scorer entering a card in one sitting meets the failures one at a time.
Reporting them together is faster for the user and is the behaviour the result
type was built to carry.

## Before starting

- **Correction to the LADR-0003 premise (owner) — the licence reason is wrong.**
  LADR-0003 (`docs/ladr/ladr-0003-library-choices.md:21`) rejects FluentValidation
  on a "licence shift v12". **That premise is false:** FluentValidation 12.2.0
  (10 Oct 2026) is still Apache-2.0, actively maintained, 380 M+ NuGet downloads.
  The licence-shift story belongs to *FluentAssertions* v8 (paid), a different
  project the LADR also cites. *Recommended: correct LADR-0003's stated reason to
  the two that actually hold (below); the decision itself stands.*
- **The reason that actually decides it: Domain has ZERO PackageReference.**
  `src/Soarscore.Domain/Soarscore.Domain.csproj` carries no package references by
  design, and `LayerRuleTests` (`tests/Soarscore.Architecture.Tests/LayerRuleTests.cs:35`)
  fails the build on any dependency outside the BCL. **Every third-party
  validation library — FluentValidation, Valit, Validot, Dryv, Swallow, MADE, zeta,
  Jeninnet — adds a PackageReference to Domain and breaks that test.** This rules
  them all out regardless of licence, stars or maintenance.
- **Second reason: shape.** LADR-0003's "wrong shape" holds. The checks are
  graph-wide and cross-referential (adoption checks, draw feasibility), not
  per-property; a fluent per-property validator is the wrong model and invites
  class-specific rules into a validator (NFR-1).
- **`IValidatableObject` is BCL, so it is *not* ruled out by the package rule — but
  it is a poor fit.** `System.ComponentModel.DataAnnotations` is in the shared
  framework (no PackageReference), and `Validate` returns
  `IEnumerable<ValidationResult>` — so it *can* collect all failures. But it is a
  mutable-instance method built for DataAnnotations; the aggregates are immutable
  state + `Apply` folds + decide functions returning `Result<T>`. Adopting it would
  introduce a **second, parallel error vocabulary** (`ValidationResult` beside
  `Defect`) and a second calling convention, for no gain over what exists.
- **The goal needs no new machinery at all.** `Result<T>` already carries
  `IReadOnlyList<Defect> Defects` and a `Failure(code, message, defects)` overload
  (`src/Soarscore.Domain/Result.cs:66,83`); the adoption checks already return
  every failure and `PublishClassDefinition` propagates them
  (`src/Soarscore.Application/Commands/CompetitionClasses/PublishClassDefinition.cs:39-58`).
  The only gap is that the per-command decide functions (`Entry.OpenFlight`,
  `Entry.CaptureMeasurement`, `Competition.RegisterCompetitor`, `Person.Register`, …)
  `return` on the first failed check instead of accumulating. The pattern is
  pervasive across `Entry`, `Competition`, `Person`, `PilotGroup`, `ReadingScale`
  and the scoring services.
- **Third-party options surveyed (for the record, 2026-11-25):** FluentValidation
  (Apache-2.0, 380 M+ downloads, maintained) is the only mature, well-starred,
  permissive option — and is excluded by the package rule. The rest are either
  archived (Validot, MIT, 336★), low-activity (Valit, MIT, 321★, last 2017-era;
  Swallow, no-deps, 2024), tiny/new (Vali, zeta 24★, Jeninnet preview net11-only),
  or niche (Dryv, MADE). None changes the outcome.
- **Open questions for the owner:**
  1. **Scope** — every decide function, or a first tranche (the highest-traffic
     capture/setup commands) with the rest following? *Recommended: a first
     tranche, because the change touches many files and each needs its tests
     reworked to assert the full defect set.*
  2. **Ordering and identity** — when several defects are returned, does the
     existing single `Code`/`Message` stay as the "primary" (first) failure, with
     `Defects` carrying the full set? *Recommended: yes, so existing callers and
     tests that read `Code` keep working unchanged.*
  3. **Short-circuit cases that must stay short** — some checks are guards whose
     later checks are meaningless once they fail (e.g. "entry annulled" makes
     every subsequent capture check moot). Confirm the rule: collect independent
     failures, but a guard that invalidates the rest still stops the sequence.
     *Recommended: yes.*

## Decisions (owner, pending)

**Track:** standard — this changes no scoring, draw or capture *outcome*; it
changes how a refusal is reported. Tests sit alongside the code, and the existing
per-command tests are reworked to assert the full defect set.

No conflict with users, NFRs or rules. NFR-1 is respected: the checks stay in
the class-agnostic decide functions and the class model, never in a per-class
validator. The library question is settled by the Domain zero-PackageReference
rule (LADR-0003, `LayerRuleTests`), not reopened; LADR-0003's stated *reason*
needs a correction (see Before starting), which is a docs fix for the owner to
approve, not a silent edit.