# Story — Close the authentication and authorisation test coverage gaps

**Raised:** 2026-10-27 (retrospective QA verify of
`kanban/completed/authentication-and-authorisation.md` at 77ef295b, judged by
the post-b81e6d0 QA standard; mutants run for real in a throwaway clone)

## What

Tests only — no `src/` change unless a new test exposes a real defect (two
candidates are listed under Before starting). Verified still true on master
9a50f0c:

1. **Policy-table rows are unpinned.** The enforcement-totality property
   (`AuthorizationPipelinePropertyTests`) asserts only the anonymous arm and
   the Allow/Deny shape; nothing compares the other principal states against
   each row's intended policy. Flipping any of these rows from `OrganiserPolicy`
   to `AuthenticatedPolicy` survived the whole suite: `CreateCompetition`,
   `RevokeRole`, `BindIdentity`, `ConfigureCapturePolicy`, `OpenEntry`. The
   `BindIdentity` flip is a privilege escalation (any signed-in user binds an
   identity to the organiser's person). Only `GrantRole` is pinned, by one BDD
   scenario. → pin every row's policy kind with an expected verdict per
   principal state, and add negative BDD scenarios for `/bind-identity`,
   `/revoke-role` and `/configure-capture-policy`.
2. **Capture-policy temporal blindness is generated only at round 1.** Noise
   rows are fixed at phase 0 / round 1 / task round 1; round state (completed,
   annulled, reopened) is never varied. A mutant that denies a capture when
   another entry sits in a later round survives the property and every BDD
   feature. Master added `CompetitorsOnly` / `OwnEntryOnly` cases but the noise
   is still round 1.
3. **Planned scenarios missing:** "the machine can read results" (D4,
   Authenticated queries) — `Integrations.feature` reads only `/who-am-i`; and
   a late capture for an *earlier round* — `CapturePolicy.feature`'s
   late-capture scenario stays within one entry of round 1.
4. **Identity provider case is not normalised consistently.**
   `HttpCurrentUser` lower-cases the provider, `BindIdentity` /
   `Person.LinkIdentity` keep it as given, so `Google-OAuth2` and
   `google-oauth2` bound to two persons both pass the unique index and the
   bound identity can never sign in. Untested.
5. **Follow-up:** D5's sign-in retry is proven only with fakes; arm 2's exact
   version conflict is not retried, there is no store-backed concurrent
   sign-in test, and `Parallelism.cs` serialises the whole BDD assembly
   because of it.

## Why it matters

The trust model (`AGENTS.md`, `docs/users.md`) rests on organisers alone
configuring competitions, roles, identities and capture policy. Today a
one-line regression in the policy table would hand those powers to any
signed-in competitor with every test green.

## Before starting

- Re-verify each premise against the tree (kanban rule 8); citations are from
  2026-10-27.
- Item 4 is a real defect, not only a missing test: ask the owner whether to
  normalise the provider at bind/link (a `src/` change) in this story or split
  it out.
- Ask the owner whether to delete master's inert top-level `"Auth"` block in
  `src/Soarscore.Api/appsettings.json` (it carries a signing key equal to the
  test `DevSigningKey`, outside `Soarscore:Auth`, so nothing reads it).
- Already fixed on master, not in scope: `email_verified` gating of
  LinkSignIn/bootstrap, and the Production-oidc static-key guard.
