# Story — One read for the competitions I am a competitor in

**Started:** 2026-12-27

**Raised:** 2026-12-27 (hand-over `ss_my-competitions-read` from SoarscoreUI, raised there 2026-11-12)

## What

Add a query that answers, for the signed-in person, which competitions they are
a competitor in, at any date, and whether they have withdrawn from each. It
takes no person parameter: the answer is always the caller's own.

## Why it matters

The Pilot (`docs/users.md`) opens the competition list to find their own
competition. The UI now shows "my competitions" by default, for every signed-in
person, past ones included. No read says which competitions a person is in, so
the UI reads `/competition` once for every competition it does not already list
as organised by them. Those records are large and the number only grows. A club
with 40 past competitions means about 40 reads to open the list.

## Before starting

- **Premises (re-verified 2026-12-27 at `90e1963c`):**
  - `GET /competitions` filters only by `OnOrAfter` and `ClassContentHash`
    (`src/Soarscore.Application/Queries/Competitions/FindCompetitions.cs`), and
    its `CompetitionSummary` names no competitor.
  - `GET /competition-roster` names competitors but carries no person id, so it
    cannot answer the question.
  - A `CompetitionCompetitorRow` read model already holds competition, person,
    competitor and the withdrawal time, kept up to date inline on both stores.
    It serves only the capture policy today
    (`ICompetitionsQuery.FindCompetitorForPersonAsync`).
  - No event removes a competitor: a registration is either live or withdrawn.
- **Audit corrections (owner approved, 2026-12-28):**
  - The glossary says a competitor who pulls out before the draw is accepted is
    removed; the code records a withdrawal. This story follows the code, so that
    competition stays in the list, flagged withdrawn. The docs mismatch is in
    `kanban/tech-debt.md`.
  - `CompetitionCompetitorRow`'s header says it is never served to list views.
    The read returns its own response record and that comment is corrected.
  - The test plan now fixes the row order and covers the signed-out caller, the
    unlinked caller and the OpenAPI entry.
- **Two corrections to the hand-over:**
  - It says "competitor entry". In the glossary a **Competitor** is a person's
    participation in a competition; an **Entry** is one turn within a group.
    This story reads competitors.
  - It says a "role-less person gets an empty list". Roles do not decide this:
    a person registered as a competitor sees that competition whatever roles
    they hold. The list is empty only when the caller has no linked person or
    that person is in no competition.
- **Out of scope:** the hand-over's optional cross-competition entry list is
  `kanban/backlog/my-entries-read.md`.

## Decisions (owner, 2026-12-27)

**Track:** standard — a query and API surface over an existing read model. No
scoring behaviour changes.

- **A new `GET /my-competitions` read, not a `MineOnly` flag on `/competitions`.**
  It matches the existing "mine" read for pilot groups, and leaves
  `/competitions` as it is.
- **Each row is the competition reference, the caller's competitor reference
  and a withdrawn flag.** The UI already holds the competition list, which has
  the name, dates, state and capture policy, so the row does not repeat them.
- **Withdrawn registrations are included and flagged.** The UI treats them as
  not "mine" today and can keep doing so; dropping them in the engine would
  hide the fact for good.
- **Any authenticated caller may ask.** There is no parameter to spoof, so the
  policy is the plain authenticated one.

No conflict with users, NFRs, rules or deferred decisions: NFR-2 (additive,
existing reads keep their shape) and NFR-4 (a read, gating nothing). No new
domain concept and no `docs/` change.

## Test plan

Not corpus-affecting.

- **Invariants:**
  - The list holds exactly one row for each competition in which the caller's
    person is registered as a competitor, and no other row.
  - A row is flagged withdrawn exactly when that competitor has been withdrawn.
  - Each row's competitor reference is the one `/competition` shows for the
    caller's person in that competition.
  - Another person's registrations never change the caller's list.
  - A caller with no linked person gets an empty list, not an error.
  - The list is the same whatever roles the caller holds.
  - Rows are ordered by competition reference, so two reads of the same state
    return the same list.
  - The read gives the same rows, in the same order, on both stores.
- **Scenarios:**
  - `FindingMyCompetitions.feature`: "I see the competitions I am entered in, past and future"
  - `FindingMyCompetitions.feature`: "A competition I have withdrawn from is shown as withdrawn"
  - `FindingMyCompetitions.feature`: "Another pilot's competitions are not in my list"
  - `FindingMyCompetitions.feature`: "Someone who is in no competition sees an empty list"
  - `FindingMyCompetitions.feature`: "An organiser who also flies sees only the competitions they fly in"
  - `FindingMyCompetitions.feature`: "Someone who is not signed in is refused"
- **Other tests:** a handler test for the caller with no linked person (and an
  HTTP check if such a sign-in is easy to set up), and an OpenAPI test that the
  read is published, like `CompetitionPenaltiesOpenApiTests`.

## Work items

- **WI-1** — Add the "my competitions" query and its handler, reading the
  competitor rows for the caller's person. Return a new response record, never
  `CompetitionCompetitorRow`, and correct that row's header comment. User: Pilot.
- **WI-2** — Answer it from both stores, with a store-backed test.
- **WI-3** — Map it as a GET query, give it its authorisation policy row, and
  publish it in the OpenAPI document.

## Acceptance criteria

- One `GET /my-competitions` call returns every competition the signed-in person
  is a competitor in, across all dates, each with their competitor reference and
  whether they withdrew.
- A signed-in caller with no linked person, or in no competition, gets `200`
  with an empty list. An unauthenticated caller is refused as on other reads.
- The read is in `/openapi/v1.json`, so the UI's `npm run api:generate` picks it
  up and can drop its per-competition `/competition` reads for the "mine" list.
- `/competitions` and `/competition` are unchanged.
