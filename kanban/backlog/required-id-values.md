# Story — Mark the id `value` required in the OpenAPI document

**Raised:** 2026-11-03 (hand-over `ss_required-id-values` from SoarscoreUI, raised 2026-10-23)

## What

Make the OpenAPI document served at `/openapi/v1.json` list `value` under
`required` on every strongly-typed id schema (`CompetitionId`, `CompetitorId`,
`EntryId`, `GroupId`, `PersonId`, `PilotGroupId`, `ProtectionGroupId`,
`ScoringTeamId`, and any other `XId(Guid Value)`). Wire behaviour does not change:
the engine already always sends `value`.

## Why it matters

The UI generates its types only from the OpenAPI document. Because `value` is
optional there, the UI has 46 `value ?? ''` fallbacks. If an id ever arrived
without `value`, a fallback would quietly turn it into an empty id rather than
fail where it is read. Marking `value` required makes the generated types say what
the engine does. This is a developer-surface fix that serves no user directly.

## Before starting

- **Premises (re-verified 2026-11-03):** the id structs are positional
  `readonly record struct`s over `Guid`, for example `PersonId` at
  `src/Soarscore.Domain/People/Person.cs:20`. The line in the hand-over (`:19`) is
  now one line out. The OpenAPI document comes from
  `src/Soarscore.Api/Composition.cs` (`AddOpenApi`), and the only document
  transformer is the bearer scheme in `src/Soarscore.Api/Auth/BearerSecurityScheme.cs`.
- **Likely cause (not verified):** the exporter marks a member required only when
  it is `required` or matches a constructor parameter that System.Text.Json
  deserialises through. A struct's implicit parameterless constructor makes `Value`
  optional. Engineering confirms this before choosing a fix.
- **Owner decisions needed:**
  1. Should a command body whose id is missing `value` be refused with a stable
     `validation.*` code, rather than bound as `Guid.Empty`? This is a behaviour
     change, not a document-only change. *Recommended: refuse, because a silent empty
     id is the hidden fault the hand-over describes.*
  2. Should a test pin the document, so a new id cannot regress it? None exists
     today. *Recommended: yes.*
  3. Annotate each id type, or add one schema transformer keyed on the
     `XId(Guid Value)` convention? Engineering's choice; the product requirement is
     the same either way. Recorded here so it is not lost.

## Decisions (proposed by product owner, 2026-11-03 — owner approval pending)

**Track:** standard — API surface (the published document). Tests sit alongside
the code.

No conflict with users, NFRs or rules. NFR-2 applies: the wire format does not
change for any existing client, because `value` was always sent.

**Pending:** owner decision 1 (refusal of id bodies without `value`) changes the
behaviour, so it stays open until answered. The document change can proceed without it.

## Test plan

- **Invariants:**
  - Every strongly-typed id schema in `/openapi/v1.json` lists `value` under
    `required`.
  - Every id the engine serialises in a response carries `value`. This is already
    true; the test pins it.
  - No existing read or command changes its JSON on the wire.
  - A command body whose id lacks `value` is refused with a stable `validation.*`
    code (only if owner decision 1 is yes).
  - A new `XId(Guid Value)` type is covered by the same rule, without a list to edit.
- **Scenarios** (new feature file `PublishingTheApiDescription.feature`):
  - "The API description marks every id's value as required"
  - "A new id type is required in the API description without being listed"
  - "An id sent without its value is refused" (only if decision 1 is yes)
  - "Existing reads keep their shape after the API description change"

## Work items

- **WI-1** — Mark `value` required on every strongly-typed id schema in the
  OpenAPI document, by annotation or by one schema transformer (engineering's choice).
- **WI-2** — Add a test that pins the document, so a new id type cannot regress it.
- **WI-3** — Refuse id bodies without `value` with a stable `validation.*` code
  (only if owner decision 1 is yes).
- **WI-4** — Confirm the wire format is unchanged for existing reads and commands,
  with regression tests.

## Acceptance criteria

- `/openapi/v1.json` lists `value` under `required` on every strongly-typed id
  schema.
- A test fails if a new id type is added without `value` marked required.
- Responses are unchanged on the wire.
- The UI's `npm run api:generate` gives `{ value: string }` for each id.
- If owner decision 1 is yes: a command body whose id lacks `value` is refused
  with a stable `validation.*` code.
