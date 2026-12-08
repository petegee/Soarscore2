# Story — Add light security checks to CI and the review process (OWASP Top 10 lens)

**Started:** 2026-12-07

**Raised:** 2026-12-07 (owner: "add security review and testing to our process, with an eye on OWASP Top 10; light and focused, anything is better than nothing; not live yet")

## What
Three cheap layers, none of which changes product behaviour:
1. **CI checks** in `.github/workflows/build-and-test.yml`: fail on known-vulnerable NuGet packages (including transitive), scan the repo history for committed secrets, and run CodeQL for C# (`security-extended` queries). Dependabot keeps NuGet packages and GitHub Actions current.
2. **A security checklist in the Code Reviewer**, one line per OWASP Top 10 category, phrased for this codebase, applied to any story that touches the API, auth, an endpoint, a store adapter or configuration. `/finish-story` records "security checklist applied" for those stories.
3. **Two access-control tests** that the existing suites do not give us: every mapped route is on a named anonymous allowlist or has a policy that denies an anonymous caller, and a person's capture rights in one competition do not reach another.

Also one baseline pass: run `/security-review` once over the whole tree, and turn each real finding into a `backlog/` stub or a `tech-debt.md` item (house rules 5, 6). The pass finds; this story does not fix.

## Why it matters
- Organiser: the system is about to be hosted in the cloud and open to sign-ups (D4 amendment in `deferred-decisions.md`); a leaked key, a vulnerable package or one unguarded route exposes every competition's roster and results.
- Pilot and Scorer: capture rights are the only thing stopping one person scoring someone else's flight; that boundary needs a test that fails if it moves.
- Without it, security review happens only when someone remembers (the one security review so far, of PR #1 in September, was a one-off).

## Before starting
- **Plan audit 2026-12-07 corrections applied** (premises re-verified against the tree, kanban rule 8).
- **Already covered, so not re-done here:** `PolicyTableTotalityTests` (every mapped command/query has a policy row, fail-closed); `CompositionGuardTests` (Production refuses an unset mode, `none`, `mock`, and `oidc` on the dev signing key); `Roles.feature` (a competitor cannot grant, revoke, read the roster, configure capture policy, bind an identity or create a competition); `SigningIn.feature` (one anonymous refusal at the top, unverified email refused); `CapturePolicy.feature` (allow-listed, competitors-only, own-entry-only).
- **Not covered, so they are the tests here:** nothing proves every route's policy denies an anonymous caller, and `CapturePolicy.feature` has no cross-competition scenario (confirmed).
- **Anonymous surface today** (78 command and query routes, 50 POST and 28 GET, plus `GET /openapi/{documentName}.json`). Every command and query policy checks sign-in first and returns `auth.notAuthenticated` (401), `/link-sign-in` included. Open without a token: `GET /openapi/{documentName}.json` (the only real route), `/swagger` (middleware) and `wwwroot` static files such as `/integrators-guide.html` (middleware). No health route exists. Swagger and the OpenAPI document stay on in every environment (owner decision 2026-12-07).
- **How the anonymous test can be built:** the Architecture tests build the app in Development with auth mode `none`, which registers no auth pipeline, and a real request would start store-backed hosted services. So the test is in-process with no store, in two parts: (a) enumerate every mapped route, not only command and query routes (the `PolicyTableTotalityTests` filter drops `/openapi/{documentName}.json`); each is a command or query, or on the allowlist; (b) for every mapped command and query, call its `CommandPolicyTable` policy with `AnonymousCurrentUser` and an empty service provider, and expect a denial coded `auth.notAuthenticated`. Swagger UI and `wwwroot` are named middleware exceptions. The end-to-end anonymous 401 is shown once by `SigningIn.feature`.
- **Analyzers already gate the build:** `Directory.Build.props` sets `AnalysisMode=All`, `AnalysisLevel=latest` and `CodeAnalysisTreatWarningsAsErrors=true`, and SonarAnalyzer runs too, so the CA2xxx/CA3xxx/CA5xxx rules already fail compilation. CodeQL adds the data-flow queries they do not run.
- **Code-reviewer files:** `.claude/agents/code-reviewer.md` and `.opencode/agents/code-reviewer.md` are thin wrappers that say "follow the code-reviewer skill", so the checklist lives in `.claude/skills/code-reviewer/SKILL.md` only.
- **WI-1 traps found in the audit:**
  - `dotnet list package --vulnerable --include-transitive` exits 0 even when it finds something; the step must read its output for "has the following vulnerable packages". First check whether the .NET 10 NuGet audit with warnings as errors already fails `dotnet restore` on a vulnerable package; if it does, the extra step is a readable report, not a second gate.
  - gitleaks over history will flag the dev signing key committed on purpose in `src/Soarscore.Api/appsettings.Development.json.example` and `tests/Soarscore.Architecture.Tests/CompositionGuardTests.cs` (Production refuses it), and earlier commits that tracked `appsettings.Development.json`. A `.gitleaks.toml` allowlists the known dev and test material, with the reason stated; the baseline pass triages anything else. Run gitleaks through the CLI or container, not the action, which can need a licence key on organisation-owned repos.
  - The new jobs must be in the deploy job's `needs`, or a failure would not block deploy.
  - CodeQL needs `permissions: security-events: write`, and does not fail a job on an alert by default; blocking merges on high-severity alerts is a repo-settings step for the owner.
  - Dependabot runs only on the default branch, so its first PRs can only be checked after merge.
- **Not in scope, possible stubs:** rate limiting on write endpoints, security response headers (HSTS, CSP), OWASP ZAP baseline scan against a staging deploy, a pen test. Raise as stubs only if the baseline pass says they matter.
- **Not corpus-affecting.**

## Decisions (owner, 2026-12-07)
**Track:** standard — tooling, process text and two tests; no scoring or domain change.
- Swagger UI and the OpenAPI document stay served in every environment.
- The repo is public, so CodeQL is in.
- **Anonymous allowlist (approved):** `GET /openapi/{documentName}.json` is the only allowlisted route. Swagger UI and `wwwroot` static files (the integrators guide) are recorded in the test as intentional open middleware. A route added later, such as a public leaderboard, must be added to the list on purpose.
- Plan audit corrections 1-7 approved and applied.

## Test plan
- **Invariants:**
  - Every route the app maps is a command, a query, or on the anonymous allowlist.
  - Every mapped command and query's policy denies an anonymous caller with `auth.notAuthenticated` (401).
  - Every allowlisted route is a GET.
  - Tama, allow-listed for capture in competition A, is refused with 403 `auth.capturePolicy.denied` when capturing in competition B, whose capture policy is the default.
- **Scenarios** (`CapturePolicy.feature`):
  - "A competitor allow-listed in one competition cannot capture in another".
- **Architecture test** (`Soarscore.Architecture.Tests`, beside `PolicyTableTotalityTests`):
  - "Every mapped route is a command, a query or allowlisted, and every command and query policy denies an anonymous caller".
- **CI verification:** a throwaway branch with a deliberately vulnerable package reference and a dummy secret shows each check failing; the throwaway is not merged.

## Work items
- **WI-1** CI: add the vulnerable-package check (reading the command's output, after checking whether NuGet audit already fails restore), gitleaks via CLI with `.gitleaks.toml`, CodeQL for C# with `security-extended` and the `security-events: write` permission, the new jobs in the deploy job's `needs`, and `.github/dependabot.yml` for `nuget` (`Directory.Packages.props`) and `github-actions`.
- **WI-2** Security checklist: add a "Security (OWASP Top 10)" section to `.claude/skills/code-reviewer/SKILL.md`, one line per category, each phrased as a question about this codebase (A01 every route behind auth and capture policy enforced server-side, no cross-competition id reach; A02/A07 token validation and no secrets in config; A03 no string-built queries or paths from user input; A04 event log records who did what, request size limits; A05 mock auth, Swagger and CORS only as intended; A06 dependencies; A08/A09 append-only events, failed auth logged; A10 no outbound fetch of user-supplied URLs). Add the one line to `/finish-story`.
- **WI-3** Tests: the anonymous-route architecture test (both parts) and the cross-competition capture scenario.
- **WI-4** Baseline: run `/security-review` over the whole tree; record each real finding as a `backlog/` stub or `tech-debt.md` item; list the dismissed ones with a reason in the story.

## Acceptance criteria
- On the throwaway branch, CI fails on a vulnerable package and on a committed secret.
- CodeQL runs on every PR and its results appear under Security > Code scanning. Blocking merges on high-severity alerts is raised with the owner as a repo-settings step.
- `.github/dependabot.yml` covers `nuget` and `github-actions`; its first PRs are checked after merge and noted in the story.
- `.claude/skills/code-reviewer/SKILL.md` carries the checklist and `/finish-story` names it.
- The anonymous-route test fails when a new route is mapped that is neither a command, a query nor allowlisted, and when a command or query policy would admit an anonymous caller.
- The cross-competition scenario passes.
- Every finding from the baseline pass is a stub, a debt item or a recorded dismissal.

## Baseline security review (WI-4, 2026-12-07)
Whole-tree read-only review of auth, JWT validation, the policy table, capture policy, class-definition ingestion, reads, `wwwroot`, CORS, Dockerfile, `fly.toml` and the workflows.
- **Finding (Medium):** `GET /competition-event-log` is open to any signed-in user and exposes every actor's provider and subject. Recorded as `kanban/backlog/competition-event-log-organiser-only.md`.
- **For the owner, no code defect:** `AnyRegisteredPerson` capture mode plus open sign-up lets any Google account holder capture scores; owner chose to remove the mode: `kanban/backlog/remove-any-registered-person-capture-mode.md`.
- **Dismissed:** none.
- **Checked and sound:** JwtBearer issuer/audience/lifetime and no algorithm confusion; Production refuses `none`, `mock` and the mock key; `sub` parsing and the machine-actor path; `LinkSignIn` (verified email, no linking to a person who already has a sign-in); policy pipeline fails closed; `SelfOrOrganiser` and capture-policy scoping; closed polymorphic JSON and Organiser-only class publishing; CORS exact origins; static page has no script; Dockerfile non-root with no baked secrets; workflows use `pull_request`, no secrets, no PR text interpolated.

## CI verification (2026-12-07)
A throwaway draft PR (closed, branch deleted) added Newtonsoft.Json 9.0.1 and a random `ghp_` dummy token.
- **Secret scan failed with exactly one finding**, rule `github-pat` in the throwaway file, across 902 commits. The allowlists therefore clear the 1,640 earlier false positives and still catch a new secret.
- **Vulnerable packages failed** on `NU1903` (known high-severity vulnerability, warnings as errors) at restore, so NuGet audit is the gate; the job's own report step was not reached.
- The bad package also failed restore in every other job, so CodeQL's build failed too. CodeQL's alert path was not exercised.

## Code review (2026-12-07)
Full gate passed on `3382f92a`: build, PostgreSQL run 2,801 passed, SQLite BDD 411 passed, format, inspection gate (2 findings, baselined), complexity and duplication ratchets. Code reviewer: REVIEW: FINDINGS (6), all fixed or recorded; acceptance gaps closed below.
- **Fixed:** the dev-key allowlist matches the key value instead of three whole files (and replaces the commit-scoped entries); the graphify allowlist is `graphify-out/cache/` only; the gitleaks download is checksum-verified; `dependency-audit` restores with warnings as warnings so its list step is the readable gate; comments in the workflow, `.gitleaks.toml` and `AnonymousRouteTests.cs` shortened and made self-contained.
- **Recorded in `kanban/tech-debt.md`:** the workflow's missing top-level `permissions:` block (older than this story), and checking Dependabot's first PRs after merge.
- **CodeQL results:** appear under Security > Code scanning on pull requests. Blocking merges on high-severity alerts is a repository setting (a branch ruleset requiring code scanning results at High or higher); it is the owner's step, raised with the owner on 2026-12-07.
- **Verified by CI after the review fixes:** the narrowed gitleaks allowlists and the new `dependency-audit` restore run on the pull request; if either fails, that is a follow-up fix on this branch before merge.
