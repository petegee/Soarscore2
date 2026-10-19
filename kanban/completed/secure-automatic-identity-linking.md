# Story — Secure automatic identity linking (email-ownership guard)

**Status:** Completed 2026-10-19 — **found already implemented; closed without
code changes** (see §Completion note) · **Raised:** 2026-09-17 (owner-approved
fix from the security review of PR #1 against
`kanban/completed/authentication-and-authorisation.md`)

## What

Two linked changes to the identity-linking surface, both closing the one
confirmed finding of the review — **a self-editable contact email can capture
another person's sign-in and any bootstrap privilege attached to it**:

1. **LinkSignIn's email-match arm (D5 arm 2) links only a person with no
   identity links yet.** An email match against a person that already holds a
   linked sign-in refuses with `auth.signIn.explicitLinkRequired` (409) — no
   link, no bootstrap grant, no PersonId in the response. Legitimate
   cross-provider linking becomes an organiser act (`/bind-identity`).
2. **Self-service contact-email changes are ownership-bounded.** A new
   `ContactDetailsPolicy` (the S kind plus one guard) allows a non-organiser to
   keep the stored address unchanged or set it to the IdP-verified token email;
   anything else denies with `auth.contact.emailOwnership` (403). Organisers
   keep unrestricted authority.

## Why it matters

`ChangePersonContactDetails` was plain self-or-organiser: any linked person
could set their contact email to any address, and `LinkSignIn`'s email-match
arm trusted that stored address as the identity-match key. On a fresh
deployment an attacker could register, edit their contact email to the
bootstrap-listed organiser's address, and the organiser's first verified
sign-in would link onto the attacker's person — granting the attacker's
original identity Organiser on its next request. The `email_verified` gate
(shipped in the `fixes` commit) vouches for the incoming claim, not the
attacker-editable stored match, so it does not close this.

## Before starting

- Owner approval secured 2026-09-17 (behaviour change narrows D5's
  email-second arm and the S kind's contact-details authority); the amendment
  is recorded in `kanban/deferred-decisions.md` under Authentication and
  authorisation.
- The `IdentityLinked`-only vocabulary stands: no unlink event is added here —
  organiser `/bind-identity` is the explicit path, and
  `unlink-identity-and-account-recovery.md` remains the lifecycle story.
- Tests: the full attack sequence over HTTP on both stores; guard refusals
  append nothing; organiser pre-registration + first sign-in still links;
  contact-edit truth table; concurrent first-link attempts resolved by the
  store's expected-version arbitration.

## Completion note (2026-10-19) — closed stale, no code changes

This story was **closed as already implemented** before any work began. On
picking it up, an audit against the tree found both guards — the whole of this
story's scope — already shipped, tested and wired, and this file still a stub
that had never grown a plan. No code was written under this story; the lane
move to `completed/` is the status change (house-keeping rule 2/7).

**What was found already implemented:**

1. **The email-match guard** — `LinkSignIn.LinkToExistingPersonAsync`
   (`src/Soarscore.Application/Commands/People/LinkSignIn.cs:216-221`) refuses
   `auth.signIn.explicitLinkRequired` (409) when the folded person already
   holds any identity link, appends nothing, grants no bootstrap role, and
   returns no `PersonId`. The handler header cites this story by name
   (`LinkSignIn.cs:4-7`).
2. **The contact-email ownership guard** — `ContactDetailsPolicy`
   (`src/Soarscore.Application/Auth/Policies/ContactDetailsPolicy.cs`), the S
   kind's semantics plus "unchanged stored address **or** the IdP-verified
   token email", denying `auth.contact.emailOwnership` (403); registered for
   `ChangePersonContactDetails` at
   `src/Soarscore.Application/Auth/CommandPolicyTable.cs:41`.
3. **Edge status-code mapping** —
   `src/Soarscore.Api/Routing/EndpointRouteBuilderExtensions.cs:148,153`
   (`emailOwnership` → 403, `explicitLinkRequired` → 409).

**Evidence it is done, not merely present** (the story's own test criteria):

- Guard refusals append nothing / carry no bootstrap grant —
  `tests/Soarscore.Application.Tests/Commands/People/LinkSignInHandlerTests.cs:278,295`.
- Contact-edit truth table — the 13 cases in
  `tests/Soarscore.Application.Tests/Auth/ContactDetailsPolicyTests.cs`.
- Concurrent first-link arbitration — the same-expected-version race in
  `tests/Soarscore.Infrastructure.Tests/AuthenticationEventStoreTests.cs:166`
  (store-backed, runs on every backend) and the handler's retry-once cases
  (`LinkSignInHandlerTests.cs:300-340`).
- Full attack sequence over HTTP — `SigningIn.feature:30` (second provider →
  409) and `:36` (contact-email change → 403, bootstrap organiser still
  granted).
- Local confirmation 2026-10-19: Application auth tests 28/28 and
  Infrastructure sqlite 7/7 green; the `SigningIn` acceptance feature 8/8 green
  on `SOARSCORE_TEST_STORE=sqlite` (acceptance defaults to postgres).

**Why the file read as open work:** the guards landed inside the parent auth
story's commits (`b63e559d fixes`, `8bb05d2a wip`) citing
`authentication-and-authorisation.md`'s WIs, not this story; this file was
never updated to match and so lingered in `in-progress/` as a stub.

**Caveat recorded, not a defect here:** the per-store CI jobs filter
`Category=gliderscore`, so the auth acceptance scenarios are enforced in CI on
the default store (postgres, the main `build-and-test` job); their sqlite run is
manual. The store-backed concurrency/identity tests do run on both backends in
CI (sqlite untagged + postgres `Storage`).
