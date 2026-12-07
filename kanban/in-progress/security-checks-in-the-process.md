# Story — Add light security checks to CI and the review process (OWASP Top 10 lens)

**Started:** 2026-12-07

**Raised:** 2026-12-07 (owner: "add security review and testing to our process, with an eye on OWASP Top 10; light and focused, anything is better than nothing; not live yet")

## What
Three cheap layers, none of which changes product behaviour:
1. **CI checks** in `.github/workflows/build-and-test.yml`: fail on known-vulnerable NuGet packages (including transitive), scan the repo history for committed secrets, and run CodeQL for C# (`security-extended` queries). Dependabot keeps NuGet packages and GitHub Actions current.
2. **A security checklist in the Code Reviewer**, one line per OWASP Top 10 category, phrased for this codebase, applied to any story that touches the API, auth, an endpoint, a store adapter or configuration. `/finish-story` records "security checklist applied" for those stories.
3. **Two access-control tests** that the existing suites do not give us: every mapped route refuses an anonymous caller unless it is on a named allowlist, and a person's capture rights in one competition do not reach another.

Also one baseline pass: run `/security-review` once over the whole tree, and turn each real finding into a `backlog/` stub or a `tech-debt.md` item (house rules 5, 6). The pass finds; this story does not fix.

## Why it matters
- Organiser: the system is about to be hosted in the cloud and open to sign-ups (D4 amendment in `deferred-decisions.md`); a leaked key, a vulnerable package or one unguarded route exposes every competition's roster and results.
- Pilot and Scorer: capture rights are the only thing stopping one person scoring someone else's flight; that boundary needs a test that fails if it moves.
- Without it, security review happens only when someone remembers (the one security review so far, of PR #1 in September, was a one-off).

## Before starting
- **Already covered, so not re-done here** (re-verify, kanban rule 8): `PolicyTableTotalityTests` (every mapped command/query has a policy row, fail-closed); `CompositionGuardTests` (Production refuses `none` and `mock` auth modes and the dev signing key); `Roles.feature` (a competitor cannot grant, revoke, read the roster, configure capture policy or create a competition); `SigningIn.feature` (anonymous refused, unverified email refused); `CapturePolicy.feature` (allow-listed, competitors-only, own-entry-only).
- **Not covered, so they are the tests here:** `SigningIn.feature` proves one anonymous refusal, not every route. No scenario shows an allow-listed capturer in competition A refused in competition B. Check `CapturePolicy.feature` first; drop the second scenario if it turns out to exist.
- **Anonymous allowlist is a product question.** Which routes are meant to be anonymous today (sign-in, health, Swagger, static pages, the OpenAPI document)? `kanban/backlog/public-read-surface.md` will add more later. Put the proposed list to the owner before writing the test; the test pins whatever is agreed, and a new anonymous route then has to be added to it on purpose.
- **Swagger UI and the OpenAPI document stay on in every environment** (owner decision 2026-12-07, Option A): the API is documented for integrators and sign-in is still required to call anything. The anonymous allowlist records `/swagger` and `/openapi/v1.json` as intentional.
- **CodeQL and cost:** free on public repos; on a private repo it needs GitHub Advanced Security. If private, drop CodeQL and rely on the .NET analyzers already in the inspection gate; say so in the story.
- **Existing inspection gate:** the security analyzers (CA2xxx/CA3xxx) may already run at `build/check-inspections.sh`'s HINT level; confirm before adding anything, so the same rule is not enforced twice.
- **The `.opencode/agents/code-reviewer.md` copy must change with `.claude/agents/code-reviewer.md`** (CLAUDE.md: same body, change both together).
- **Not in scope, possible stubs:** rate limiting on write endpoints, security response headers (HSTS, CSP), OWASP ZAP baseline scan against a staging deploy, a pen test. Raise as stubs only if the baseline pass says they matter.
- **Track (proposed):** standard. CI workflow, review checklist and tests; no domain behaviour. Not corpus-affecting.

## Decisions (owner, 2026-12-07)
**Track:** standard — tooling, process text and two tests; no scoring or domain change.
- Swagger UI and the OpenAPI document stay served in every environment.
- Still open: the full anonymous-route allowlist (proposed before WI-3), and whether the repo is public (CodeQL).

## Test plan
- **Invariants:**
  - Every route mapped by the Api either appears on the named anonymous allowlist or returns 401 to a request with no token.
  - No route on the allowlist can change state (GET only, plus the sign-in POST).
  - A person allowed to capture in competition A is refused (403) when capturing in competition B in which they have no allowance.
- **Scenarios** (`CapturePolicy.feature`, only if not already there):
  - "A competitor allow-listed in one competition cannot capture in another".
- **Architecture test** (`Soarscore.Architecture.Tests`, beside `PolicyTableTotalityTests`, reusing its route enumeration):
  - "Every mapped route is anonymous-allowlisted or refuses an unauthenticated request".
- **CI verification:** a throwaway branch with a deliberately vulnerable package reference, and a dummy secret, shows each CI step failing; the throwaway is not merged.

## Work items
- **WI-1** CI: add the vulnerable-package check (`dotnet list package --vulnerable --include-transitive`, failing on any hit), gitleaks, CodeQL (if the repo allows it), and `.github/dependabot.yml` for NuGet and GitHub Actions.
- **WI-2** Security checklist: add a "Security (OWASP Top 10)" section to `.claude/skills/code-reviewer/SKILL.md` and both agent copies, one line per category, each phrased as a question about this codebase (A01 every route behind auth and capture policy enforced server-side, no cross-competition id reach; A02/A07 token validation and no secrets in config; A03 no string-built queries or paths from user input; A04 event log records who did what, request size limits; A05 mock auth, Swagger and CORS only as intended; A06 dependencies; A08/A09 append-only events, failed auth logged; A10 no outbound fetch of user-supplied URLs). Add the one line to `/finish-story`.
- **WI-3** Tests: the anonymous-route architecture test and, if missing, the cross-competition capture scenario.
- **WI-4** Baseline: run `/security-review` over the whole tree; record each real finding as a `backlog/` stub or `tech-debt.md` item; list the dismissed ones with a reason in the story.

## Acceptance criteria
- CI fails on a vulnerable package, a committed secret and (if enabled) a CodeQL error-level alert, shown by the throwaway branch.
- Dependabot opens its first update PRs for NuGet and Actions.
- `code-reviewer` (skill and both agent copies) carries the checklist, and `/finish-story` names it.
- The anonymous-route test fails when a new route is mapped without an allowlist entry or an auth policy.
- Every finding from the baseline pass is a stub, a debt item or a recorded dismissal.
