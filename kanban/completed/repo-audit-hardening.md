# Story — Match and store person emails case-insensitively

**Started:** 2026-12-07

**Red commit:** 1e5b9b81 (generator fixed and inspection findings cleared 2026-12-08 with owner approval; first red commit ed33fd03)

**Raised:** 2026-11-24 (ponytail audit of the whole repo; the load assumed was ~65 pilots, 16 rounds, a few dozen people watching results on a contest day)

**Split 2026-12-07:** the audit's findings 2 and 3 moved to `kanban/in-progress/repo-audit-read-and-body-cap.md` (standard track). Finding 4 (production-safety guard tests) was dropped: every Production refusal in `AuthSettings.From` is already pinned in `CompositionGuardTests.cs`. This story keeps finding 1 only.

## What
Sign-in finds a pre-registered person with `p.Email == email` (`Infrastructure/People/DocumentPeopleQuery.cs`, `FindByEmailAsync`), and the unique email index is case-sensitive too. An organiser registers `Tama.Smith@Gmail.com`; Google's token says `tama.smith@gmail.com`; step 2 of `LinkSignIn` misses and step 3 creates a second person. The bootstrap-organiser check (`LinkSignIn.cs`, `OrdinalIgnoreCase`) and `ContactDetailsPolicy` already ignore case, so the rules disagree. Emails are stored and matched in one case-insensitive form: lowercase (`ToLowerInvariant`).

## Why it matters
- Pilot and Organiser (`docs/users.md`): a duplicated person means a pilot's capture rights and competitor entry do not follow them, found out on the day.

## Before starting
- **Premises re-verified 2026-12-07** (plan audit): `FindByEmailAsync` at `DocumentPeopleQuery.cs:25` uses `p.Email == email`; `LinkSignIn.cs:162` calls it in step 2; `RegisterPerson` and `ChangePersonContactDetails` do no email handling, so the unique index (`MartenConfig.cs:57`, `FisherConfig.cs:88`) is the only duplicate check and surfaces as `eventStore.uniqueConstraintViolation` (409). Other callers of `FindByEmailAsync`: `FindPeople` (`GET /people?email=`) and `MockPersonaSeederHost`.
- **Existing data:** none to migrate (green-field), so no backfill.
- **Not corpus-affecting:** scores do not change.
- **Caveat for the owner:** strictly, the part of an address before the `@` can be case-sensitive (RFC 5321). Google, Auth0 and every real provider treat it as case-insensitive, which is fine for a small trusted group.
- **Doc line (owner-approved 2026-12-07):** `docs/aggregate-roots.md` §2 now says email is unique system-wide ignoring letter case, stored lowercase. The `ContactDetails` comment in `Person.cs` is corrected in WI-1.
- **Open sign-ups (not part of this story's code):** `deferred-decisions.md` (D4 amendment, 2026-09-16) already accepts "open IdP signups". Any Google login becomes a registered person, can read every competition, roster and audit log, and could enter scores under capture mode `AnyRegisteredPerson`. Option A (recommended): close sign-ups or allow-list emails in the Auth0 tenant, no code. Option B: leave as is and record that `AnyRegisteredPerson` means "anyone on the internet". The owner keeps this decision in this story and will answer before the green step; WI-2 records it.

## Decisions (owner, 2026-12-07)
**Track:** full — changes sign-in and person-registration behaviour (test-first, red tests locked).
- Email is lowercased in the Domain decide functions `Person.Register` and `Person.ChangeContactDetails`, following the `NormaliseProvider` precedent (`Person.cs:255`), so events carry the lowercase form and the existing unique index enforces it with no index change. `DocumentPeopleQuery.FindByEmailAsync` lowercases its argument.
- Registering the same email in another casing is refused as a duplicate (409), not resolved to the same person.

## Test plan
- **Invariants** (a re-casing E′ of E is E with any subset of its ASCII letters case-flipped; generated emails are plausible ASCII):
  - Domain: for any E, `Person.Register` and `Person.ChangeContactDetails` emit an event whose `Contact.Email` is E lowercased, and deciding twice gives the same value.
  - Registering E then any re-casing E′ is refused as a duplicate (409 `eventStore.uniqueConstraintViolation`), pinned in `Infrastructure.Tests` on both stores.
  - `ChangePersonContactDetails` to a re-casing of another person's email returns 409 `eventStore.uniqueConstraintViolation` (`Infrastructure.Tests`, both stores).
  - Signing in with a verified E′ links the person registered as E, if that person has no sign-in yet, and creates no new person (Application tests through the fixed fake, and the `SigningIn.feature` scenario).
  - After any sequence of `RegisterPerson`, `ChangePersonContactDetails` and `LinkSignIn`, no two people in the read model have emails equal ignoring case (`Infrastructure.Tests`, reading the read model directly).
  - `FindByEmailAsync` finds a person whatever the casing of the argument.
- **Scenarios** (`SigningIn.feature`, beside "A first sign-in links to an organiser pre-registered person"):
  - "A pilot signs in with a differently-cased email and is linked to the pre-registered person".
  - "Registering the same email in a different case is refused as a duplicate".

## Work items
- **WI-1** Add `Person.NormaliseEmail(string)` (lowercase invariant, one justified CA1308 suppression, as `NormaliseProvider`); use it in `Person.Register`, `Person.ChangeContactDetails` and `DocumentPeopleQuery.FindByEmailAsync`; make `FakePeopleQuery.FindByEmailAsync` (`tests/Soarscore.Application.Tests/Common/People/TestDoubles.cs`) lowercase its argument like the adapter; correct the `ContactDetails` comment in `Person.cs`.
- **WI-2** Record the owner's open sign-ups answer in `deferred-decisions.md`; the owner answers before the green step.

## Acceptance criteria
- Registering `Tama.Smith@Gmail.com` then signing in with a verified `tama.smith@gmail.com` returns the pre-registered person's id; `GET /people?name=Tama Smith` returns exactly one person, whose email is `tama.smith@gmail.com`.
- Registering `TAMA.SMITH@gmail.com` after `tama.smith@gmail.com` returns 409.
- `deferred-decisions.md` states the owner's answer on open sign-ups.
