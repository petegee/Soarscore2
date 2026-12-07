# Story — Fix the findings of the 2026-11-24 repo audit

**Started:** 2026-12-07

**Raised:** 2026-11-24 (ponytail audit of the whole repo; the load assumed was ~65 pilots, 16 rounds, a few dozen people watching results on a contest day)

## What
Close four defects the audit found, none of which the board already covers:

1. **Email matching ignores letter case.** Sign-in finds a pre-registered person with `p.Email == email` (`Infrastructure/People/DocumentPeopleQuery.cs`, `FindByEmailAsync`), and the unique email index is case-sensitive too. An organiser registers `Tama.Smith@Gmail.com`; Google's token says `tama.smith@gmail.com`; arm 2 of `LinkSignIn` misses and arm 3 creates a second person. The bootstrap-organiser check already ignores case, so the two rules disagree. Emails are matched and stored in one case-insensitive form.
2. **Every scoring read re-reads about 1,000 event streams one at a time.** `EntryCollector.CollectAsync` fans out one stream read per entry, and five queries plus `FinaliseCompetition` use it. Thirty phones refreshing the leaderboard on a 1-CPU VM means tens of thousands of reads a minute. A leaderboard refresh costs a bounded, small number of reads.
3. **Only `/publish-class-definition` caps its request body.** Every other POST route keeps Kestrel's 30 MB default, and the body is bound before the login check, so an anonymous caller can send 30 MB to any command route on a 1 GB VM. All command routes get a small global cap; the class route keeps its own larger one.
4. **The production-safety guards may be under-tested.** `AuthSettings.From` refuses `none`/`mock` auth and the pinned test key in Production. Every refusal branch is pinned by a test, and the new body cap has one.

## Why it matters
- Pilot and Organiser (`docs/users.md`): a duplicated person means a pilot's capture rights and competitor entry do not follow them, found out on the day.
- Contest Director and Pilot: results pages slow down exactly when most people are watching (NFR-4's spirit: the contest must not wait on the system).
- Organiser: an unauthenticated memory-exhaustion path on the deployed API.

## Before starting
- **Re-verify premises (rule 8):** every `file:line` above was read on 2026-11-24; check `FindByEmailAsync`, `RegisterPerson`/`ChangePersonContactDetails` email handling, `EntryCollector`, and the Kestrel limits still look as described.
- **Owner decision, finding 2:** cache each competition's scored result in memory for a few seconds (simplest, results up to a few seconds stale), or read all of a competition's entry events in one query (always fresh, more code; Fisher offers `QueryEventsAsync`, Marten a LINQ query). Recommend the single batched read: LADR-0001 §3 forbids projecting scores, and a cache hides staleness from scorers who just captured a flight.
- **Owner decision, open sign-ups (not scheduled here):** `deferred-decisions.md` (D4 amendment, 2026-09-16) already accepts "open IdP signups". The audit notes that any Google login still becomes a registered person, can read every competition, roster and audit log (which shows raw IdP subjects), and could enter scores under capture mode `AnyRegisteredPerson`. Option A (recommended): close sign-ups or allow-list emails in the Auth0 tenant, no code. Option B: leave as is and record that `AnyRegisteredPerson` means "anyone on the internet". Say which; this story then records it in `deferred-decisions.md` and does not change code.
- **Existing data:** none to migrate (green-field), so lower-casing emails needs no backfill.
- **Possible conflict to check:** whether any rule or glossary entry treats email case as significant (none known).
- **Not covered, split to a stub if wanted:** `IEventStore.ReadAllAsync` has no production caller (tests only); trimming story and `WI-n` references from comments in `Composition.cs`, `AuthSettings.cs`, `LinkSignIn.cs` and others (the `AGENTS.md` comment rule says to fix comments only on lines you change).

## Decisions (owner, pending)
**Track:** full — finding 1 changes sign-in and person-registration behaviour (test-first); findings 2–4 are standard-track work that can ride in the same story only if the owner prefers one story. Recommend splitting 1 (full) from 2–4 (standard) at refinement.

## Test plan
- **Invariants:**
  - Two emails that differ only in letter case never produce two people: registering or signing in with either resolves to the same person (CsCheck over generated case-mixed emails).
  - Signing in with any casing of a pre-registered, unlinked person's email links that person and creates no new one.
  - A scored result for a competition equals the result of the one-stream-at-a-time read, for any set of entries (batched read is equivalent).
  - A leaderboard request performs a bounded number of store reads, independent of the number of entries.
  - An anonymous POST above the cap is refused before model binding on every command route except `/publish-class-definition`, which still accepts up to its own cap.
- **Scenarios:**
  - `People` feature: "Pilot signs in with a differently-cased email and is linked to the pre-registered person".
  - `People` feature: "Registering the same email in a different case is refused as a duplicate".
  - `Scoring` feature: "Leaderboard matches the per-entry reads" on the 63 × 14 corpus fixture.
  - `Auth` feature: "Oversized request body is rejected without a login".
  - Composition guard tests: one per refusal branch of `AuthSettings.From`.

## Work items
- **WI-1** Normalise email to one case at registration, contact-detail change and lookup; the unique index enforces it.
- **WI-2** Replace the per-stream loop in `EntryCollector` with one batched read (or the owner's chosen cache).
- **WI-3** Set a global `MaxRequestBodySize` of 1 MiB; keep the class route's own raised limit.
- **WI-4** Add any missing `AuthSettings.From` refusal-branch tests and the oversized-POST test.
- **WI-5** Record the sign-up decision in `deferred-decisions.md` once the owner answers.

## Acceptance criteria
- Registering `Tama.Smith@Gmail.com` then signing in as `tama.smith@gmail.com` yields one person (`GET /people` shows one row).
- `GET /competition-result` on the 63 × 14 fixture issues a small, constant number of event-store reads (asserted in an Infrastructure test on both backends) and returns the same scores as before.
- A 2 MiB POST to a command route returns 413 with no login; `/publish-class-definition` still accepts a legal class definition.
- Every Production refusal in `AuthSettings.From` has a failing-then-passing test.
- `deferred-decisions.md` states the owner's answer on open sign-ups.
