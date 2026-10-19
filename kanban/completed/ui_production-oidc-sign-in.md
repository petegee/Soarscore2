# Story — UI prerequisite: production OIDC sign-in that works with a real Auth0 tenant

**Status:** Complete — code shipped 2026-10-02 (`be4899e0`); acceptance record
and owner decision added 2026-10-19 (see §Completion) · **Raised:** 2026-10-02 · **Source:** `SoarscoreUI/kanban/blocked/ss_engine-prerequisites.md` item 2 + `SoarscoreUI/SOARSCORE2-HANDOVER.md` §2

## What

Deployed engine enforces auth (`Soarscore:Auth:Mode=oidc`), and a real Auth0 user's first sign-in succeeds — including the bootstrap organiser's.

Verified facts (re-verify before acting):

- **Superseded at completion (2026-10-19):** the two Production guards in `src/Soarscore.Api/Auth/AuthSettings.cs` are now **active** (they were commented out when this story was raised — `ca59f84`), and `fly.toml [env]` sets `Soarscore__Auth__Mode = 'oidc'`; see §Completion.
- Engine reads `email`/`email_verified`/`name` from the access token wire names (`src/Soarscore.Api/Auth/HttpCurrentUser.cs:100-109`, `MapInboundClaims=false` set at `Composition.cs:379,385,397,407`); first sign-in fails `auth.signIn.emailRequired` / `emailNotVerified` without them (`src/Soarscore.Application/Commands/People/LinkSignIn.cs:105-123`).
- Auth0 custom-API access tokens do not carry those claims by default; documented route is a post-login Action — but LADR-0004 D2 says "no Auth0 Actions, rules or roles" (`docs/ladr/ladr-0004-authentication.md:36`; identity resolution per-request at `:133-139`). Mock tokens carry all three claims, so the suite (`tests/Soarscore.Acceptance.Tests/Features/SigningIn.feature:1-51`, minter `Support/TestJwt.cs:39-106`) never hits this.
- Tenant still needs an SPA client (Auth Code + PKCE, refresh rotation; callbacks/logout/origins `https://soarscore-ui.fly.dev` + `http://localhost:5174`; scopes `openid profile email offline_access`) with the API audience accepting its tokens.

## Why it matters

Go-live blocker: v1 users sign in on their own devices against the deployed engine. Local dev in `mock` mode is not blocked. Do after the config/code items above — this one needs tenant ops plus a recorded decision.

## Before starting

- Owner decision: (i) post-login Action copying claims onto the access token (amends LADR-0004 D2 — needs LADR amendment + owner approval for `docs/`), or (ii) fetch `/userinfo` at `/link-sign-in` with the caller token (no Action, one outbound call per sign-in; verify tenant allows it), or (iii) anything meeting acceptance. Recommended: (ii) to preserve D2 — likely a new `IUserInfoProvider` port in Application + HttpClient impl in Api/Infrastructure (Application must not do HTTP directly).
- Read `kanban/completed/authentication-and-authorisation.md` (D2, D4, WI-10 totality), `kanban/completed/secure-automatic-identity-linking.md` (no longer in flight — completed 2026-10-19; the LinkSignIn guard changes this item coordinated with have landed), `docs/ladr/ladr-0004-authentication.md`, and `CompositionGuardTests` (Production guard expectations).
- Configure production `Soarscore:Auth:Domain`, `Audience`, `BootstrapOrganisers` as Fly secrets/env; plan short access-token lifetime (SPA refresh rotation covers 1–2 day events).
- House rule 2 cross-check: trust model (CLAUDE.md), `docs/users.md`; surface any new identity concept before it reaches the glossary.

## Acceptance

These criteria describe the **live deployment** (a real Auth0 tenant and the
deployed engine). No repository artifact can evidence those directly, so they
are recorded with the code-level evidence that does exist and the operational
remainder stated honestly:

| Criterion | Code-level evidence | Live-tenant status |
|---|---|---|
| Anonymous calls get `401` | Production guard (`src/Soarscore.Api/Auth/AuthSettings.cs`) + pipeline `auth.notAuthenticated`; `SigningIn.feature:9-11` | not evidenced in-repo (operational) |
| A brand-new Auth0 user's first `POST /link-sign-in` returns a `PersonId` | `/userinfo` fallback: `OidcPinnedUserInfoTests.A_brand_new_user_without_a_token_email_signs_in_via_userinfo` (`tests/Soarscore.Acceptance.Tests/OidcPinnedUserInfoTests.cs:158`) | not evidenced in-repo (operational) |
| The bootstrap organiser lands as `Organiser` (`GET /who-am-i`) | `SigningIn.feature:44-47` | not evidenced in-repo (operational) |

## Completion

Closing record added 2026-10-19; the work shipped earlier in `be4899e0`
(2026-10-02).

**Owner decision — route (ii), the `/userinfo` fallback.** The story's gate
("needs owner decision before implementation") resolved to option (ii): fetch
the tenant's OIDC `/userinfo` endpoint at `/link-sign-in` with the caller's
own token. The post-login Auth0 Action (option (i)) is rejected — it would
amend LADR-0004 D2 ("no Auth0 Actions, rules or roles"), and D2's purity is
why there is nothing tenant-side to drift. Recorded in
`docs/ladr/ladr-0004-authentication.md` (amended 2026-10-19).

**What shipped:**

- `IUserInfoProvider` port in Application
  (`src/Soarscore.Application/Auth/UserInfo.cs`), implemented by
  `OidcUserInfoProvider` in Infrastructure
  (`src/Soarscore.Infrastructure/Auth/OidcUserInfoProvider.cs`), registered at
  `src/Soarscore.Api/Composition.cs:262`.
- `LinkSignIn` fetches `/userinfo` only when the access token carries no email
  (`src/Soarscore.Application/Commands/People/LinkSignIn.cs:119-133`); a
  userinfo email counts verified only when the IdP vouches for it there.
- Production guards active (`AuthSettings.cs`: Production refuses `none`/`mock`
  and `oidc` + static key); `fly.toml` sets `Soarscore__Auth__Mode = 'oidc'`.
- Tests: `LinkSignInUserInfoFallbackTests.cs` and `OidcPinnedUserInfoTests.cs`.

**Remainder (operational, outside this repo):** the three live-tenant checks
above — Fly secrets (`Domain`, `Audience`, `BootstrapOrganisers`), the Auth0
SPA client (Auth Code + PKCE; scopes `openid profile email offline_access`;
callbacks `https://soarscore-ui.fly.dev` + `http://localhost:5174`), and the
deployed smoke test.
