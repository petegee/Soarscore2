# Deferred decisions

Things the project has **decided** not to do yet, with the reasoning. Recorded so
nobody "fixes" them by mistake, and so a thread that needs one reopens it deliberately
rather than rediscovering it.

Not a backlog — a backlog item is work waiting for a turn; an item here is a settled
decision. When one is taken up, move it into a `backlog/` story and delete it from
here, carrying the reasoning across.

Drained from `gap.md` (deleted 2026-08-16); decisions dated where the record has a date.

**Contents** — read only the section you need:
`sed -n '/^## Draw$/,/^## /p' kanban/deferred-decisions.md`

- Event store
- Draw
- Task-round lifecycle and finalisation
- Competition class model
- GliderScore replay harness
- Teams
- Pilot groups
- Score capture and corrections
- Annulments and penalties
- Authentication and authorisation
- Mutation testing
- Decisions that have since been taken up

## Event store

- **`IEventStore.ReadAllAsync` stays, and stays per-store.** **Decided 2026-08-16**
  (`kanban/completed/jasperfx-shared-store-contracts.md`). It is the one method on the
  port with no equivalent on the JasperFx shared contracts, and it has zero production
  callers — so the portability refactor had to either drop it or keep it deliberately.
  Kept. `IReadOnlyEventStore.QueryEventsAsync` is not a substitute: flat filters plus
  page-number paging give no sequence cursor, and therefore no replay ordering
  guarantee, which is the entire reason LADR-0001 §4.10's replay path wants the method.
  Deleting the port instead is a larger question — it changes what `IEventStore`
  promises — and should be argued on its own terms rather than as a side effect of a
  type-level refactor. It is `abstract` on `JasperFxEventStore`, so a second backend is
  forced to answer this rather than inherit a silently-wrong implementation.

- **The four query ports are not collapsed into their handlers.** **Decided
  2026-08-16**, same story. A store-agnostic `IDocumentSessionFactory` could now appear
  in `Application`, which would make `IPeopleQuery` / `IClassLibraryQuery` /
  `ICompetitionsQuery` / `IEntryQuery` and their adapters redundant. Refused: LADR-0001
  §4.2's stated reason is hexagonal dependencies pointing inward, *independently* of
  portability, and that reason is untouched by the contracts becoming portable.
  `LayerRuleTests` now excludes `JasperFx` alongside `Marten` so the temptation fails
  the build rather than being rediscovered as a judgement call.

- **Fisher/SQLite is built and tested, but not yet *announced* as a supported
  deployment.** **Decided 2026-08-16** (`kanban/completed/multi-backend-deployment.md`).
  The code ships it: `Soarscore:Store=sqlite` composes the whole system on a SQLite file,
  and every store-backed test plus the whole BDD acceptance suite passes on it. What is
  deliberately not done is the *claim*, because Fisher is **0.7.1** — pre-1.0, where a
  minor bump may still be a breaking one, which is also why the package version is pinned
  rather than floated. The story's own "Before starting" proposed exactly this split:
  gate a deployment claim on 1.0, allow the test-store use immediately. Nothing in the
  code changes when Fisher reaches 1.0; this is a README/§Decision sentence and a version
  bump. LADR-0001 §8's "gated on Fisher reaching 1.0" still stands and is the reason.

- **Polecat / SQL Server is not built.** **Decided 2026-08-16**
  (`kanban/completed/multi-backend-deployment.md`). The story was raised for three
  stores and shipped two. The shape it set out to prove — one shared adapter body plus a
  thin composition root per backend — is proved by a *second* store; a third adds cost
  without adding evidence until someone actually wants SQL Server. Nothing about the
  code blocks it: `JasperFxEventStore` has four abstract members, and answering them for
  Polecat is the whole job (`FisherEventStore.cs` is 140 lines including its comments,
  most of them explaining findings that a third backend would not have to rediscover).
  The one thing a Polecat author must not assume is that `AppendExpectedVersion` can be
  inherited — see the note there; Marten and Fisher disagree, so a third store must be
  measured, not guessed.

- **`Soarscore.Infrastructure` is one assembly for both stores.** **Decided 2026-08-16**,
  same story. A SQLite deployment therefore carries an Npgsql it never loads, and vice
  versa. Splitting into `Soarscore.Infrastructure.Marten` / `.Fisher` costs a project per
  store plus edits to the layer rules, the Api and three test projects, and buys a few
  hundred KB at a scale where the whole database is a file on a laptop. Revisit if
  Polecat lands, or if a deployment ever cares about assembly count.

- **The JasperFx compliance suite is not enrolled.** **Decided 2026-08-16**, same story.
  `JasperFx.Events.ComplianceTests` proves *Fisher* correct, which is JasperFx's job and
  already done. Our suites' job is to prove *Soarscore* correct on Fisher — a different
  question, answered by running every existing store-backed test and the whole BDD
  acceptance suite against both backends.

## Draw

- **Flyoff-phase draws.** The current draw's field is unconditionally "every
  non-withdrawn Competitor". Flyoff field selection is a different algorithm, not a
  variation on this one.
- **A draw-history read surface.** **Decided 2026-08-24**
  (`kanban/completed/draw-acceptance-redraw.md`, decision D2's stated consequence).
  Rejection removes the phase from the fold, so prior rejected draws are invisible
  through `GET /competition` — they live only in the event log (the audit trail is
  the stream, per house style). No query reads them today; if a CD ever wants to
  review *why* a draw was rejected without reading raw events, that read surface is
  a new story, not an omission here.
- **Whether `AppendReflightGroup` should also require an accepted draw.** **Decided
  2026-08-24**, same story. It is left ungated in the decide function: unreachable
  through the API today under D4 — a reflight group needs a task-round, which needs
  an entry, and opening an entry requires acceptance. The decide function does not
  enforce what the command graph already makes unreachable; revisit only if a new
  entry path bypasses the gate.
- **Prescribing reflight groups.** **Decided 2026-08-26**
  (`kanban/completed/prescribed-draw-import.md`, decision 6 / WI-8). v1 prescribes
  base rounds only; GS re-flight rows (`ReFlightNo > 0`,
  `OriginalRoundNo ≠ RoundNo`) have no prescription path — their analogue is
  `AppendReflightGroup`, not the base draw — and fixtures exercising them stay
  skip-listed until prescribing reflight groups is actually wanted.
  **Scoped 2026-08-26** (`kanban/completed/grow-gliderscore-fixture-corpus.md`):
  this deferral is about the *draw-prescription* path. The fixture corpus now
  holds an ACTIVE comp whose `Scores` carry a re-flight row
  (`jerilderie-2010`, R13 pilot 29, `OriginalRoundNo=12`) — curated as score
  data with GS-persisted oracles, which needs no prescription path. What stays
  unavailable is feeding such rows through draw import; a future
  replay/compare-harness thread must replay jerilderie-2010's re-flight via the
  reflight-group mechanics, not the base draw.
  **Resolved 2026-08-26** (`kanban/completed/gliderscore-replay-and-compare-harness.md`
  WI-6): the harness does not replay the row through any draw or reflight-group
  mechanics — no faithful mapping exists (three candidate mappings ruled out
  with numeric evidence in that story's WI-6 design section). It replays with
  the row excluded under D5 step 1 and ledgers every arithmetic consequence in
  the fixture's `divergences.json`.
  **Resolved 2026-08-28** (`kanban/completed/reflight-aggregate-destination.md`):
  the faithful replay exists — the engine concept (Entry.CountsForRoundOrdinal,
  the destination-aware scoring law) is implemented and both make-up fixtures
  (jerilderie-2010, f5j-hawkes-bay-trials) replay exact at all three grains
  with their make-up cells aggregated into their destination rounds (residual
  ledgers: jerilderie 1 trap-3 entry; comp 135 empty). This bullet's
  prescription half stands unchanged: base-draw import of re-flight rows is
  still deferred.
- **Mid-comp-withdrawal reproduction.** **Decided 2026-08-26**, same story (WI-8).
  An imported comp where someone withdrew mid-event flew earlier rounds alongside
  pilots our field-freeze model would have kept in every group; reproducing that
  faithfully needs either withdrawal-timing import or per-round eligibility, neither
  designed. Skip-listed at fixture curation until a fixture demands it.
- **How SHOULD-level breaches surface as warnings.** **Decided 2026-09-10**
  (owner decision on the R5 finding in
  `kanban/completed/f5j-christchurch-parallel-run-witness.md`, worked in
  `kanban/completed/should-level-minima-warn-dont-refuse.md`). The principle is
  settled: rules that read as "SHOULD" are non-terminal — a SHOULD-level breach
  (the case in hand: a drawn 5-group against F5J's SHOULD-schedule min-6,
  `5.5.11.8.1 a)`, which the club flew legitimately since `5.5.11.14.1 e)`
  triggers repair only at 4-or-fewer for that field size) prescribes with a
  warning, never refuses. The *mechanism* — where a warning lives
  (`Result<T>`/defect vocabulary vs event log vs read model) — is deferred to
  the backlog story, deliberately, so the witness run is gated on the hardness
  recalibration and not on the surfacing design. Do not "resolve" this by
  lowering a seed minimum: the minimum stays rulebook-faithful; only the
  hardness changes, and generically, never per-class.
  **Landed 2026-09-10** (`kanban/completed/should-level-minima-warn-dont-refuse.md`,
  WI-1–WI-4; history above retained). The mechanism is event-carried warning +
  synchronous advisory, read-model for free: `GroupConstraint.MinEnforcement`
  (`Shall`, the default = today's hard refusal, | `Should`) authored beside the
  number with the rulebook citation; a SHOULD breach prescribes and records one
  `PhaseDrawn.Warnings` entry per breach (retained on the phase, so the log
  keeps the trace and the existing `GET /competition` surfaces it), carried
  synchronously on `Result<T>.Advisories` (200 with an advisory extension).
  SHOULD-marked: F3J / F5J / F5J-NDC min-6; shall-hard unchanged: FAI F3K 5
  (the `85e` NZ GliderScore F3K seed is `Should` by owner decision 2026-11-19, recording
  NZ club practice), F3F 10 (contingency scope noted). F3B 5/3/8 is also `Should` by owner decision
  2026-11-16, recording NZ club practice and not the rule (`F3B.1.8 b` says "must"),
  so the seed deliberately runs looser than the rulebook. The mechanism half of this
  deferral is discharged; the principle half stands.

## Task-round lifecycle and finalisation

Deferred by `kanban/completed/task-round-lifecycle.md` (2026-08-18).

- **Phase-scope finalisation and `PromotionRule`.** `Finalisation.Scope` discriminates
  Phase and Competition; only Competition is built. Phase scope exists to name who was
  *promoted* into the next phase, and no second phase can be drawn
  (`Competition.DrawPhase` fails on `!Phases.IsEmpty`), so `PromotionRule` has nothing to
  promote into. `DeclaredResult.Promoted` is written `false` throughout.
- **Reopening a finalisation (revision ≥ 2).** The model supports it
  (`Finalisation.Revision`, "nothing is overwritten") and `Competition.Finalise` computes
  `Revision` generically, but no read model or query surfaces a finalisation, so a second
  revision would be write-only. Becomes a backlog stub if a CD asks for it.
- **Blocking score capture on `Finalised`.** `OpenEntry` closes on task-round state,
  which is the right granularity. A competition-level write lock is a separate concern
  and no rule requires one.
- **`TaskRoundState.InProgress` stays unreachable.** A `TaskRoundInProgress` event
  emitted on the first Entry opened was considered and rejected: it would make
  `OpenEntryHandler` append to two streams on the highest-volume write path, for a signal
  that is already derivable and that nothing reads. The debt it was meant to close was
  closed differently — see `kanban/tech-debt.md`'s round-scoped-rebind item.
- **Automatic completion, and deriving completion from recorded data.** *Not* deferrals
  but a standing stance, recorded here so it is not mistaken for an unfinished item:
  nothing infers "the round is done because everyone flew" — the CD says so (NFR-4).
  Presence of data can prove a task-round is *not* ready; absence can never prove it is,
  because a pilot who took three of five allowed launches, a metric legitimately absent,
  and a `NoResult` all look identical to "not typed in yet". A later thread proposing to
  infer completion should reopen that plan's governing-principle section rather than
  treat this as an open box. The read-side indicator that shows without deciding shipped
  as `kanban/completed/entry-completeness-indicator.md`.
- **No "did not fly" record; "expected" means drawn minus withdrawn.** **Decided
  2026-08-24** (`kanban/completed/entry-completeness-indicator.md`). The indicator's stub
  floated an explicit did-not-fly marker so its count could reach 20/20 for a pilot who
  never launched. Refused, on the user's call: withdrawal already exists and is the
  established way to record "won't fly" (`OpenEntry` refuses withdrawn competitors,
  `CompetitorWithdrawn` leaves the draw intact), so Expected = `Group.CompetitorRefs`
  ∧ `WithdrawnAt is null`, and a pilot who never launched *should* read as not recorded —
  that is the truth of the record, which only the CD can resolve (by withdrawal or by
  capture). A new first-class marker would add a concept to the glossary for a distinction
  one existing event already carries. Reopen only if a CD asks for a lighter-weight mark
  than withdrawal.

## Competition class model

- **The exact-zero landing convention stops at the tape path (direct-entry
  distances only) — and no engine zero-branch is needed.** **Decided
  2026-09-28** (`kanban/completed/landing-zero-and-flyaway-encoding.md`,
  WI-6; engine-branch half **declined** 2026-09-29, owner direction: "zero
  should always mean zero ... if there's no other alternative" — there is).
  Tapes are pre-marked in awarded points at measured distances: an on-the-nail
  landing reads the top award (100) straight off the tape, and a beyond-the-end
  landing reads the off-scale 0 — the tape path has no zero-ambiguity to
  resolve. The corpus tables' leading `{0, 0}` row reserves exact 0 as paper
  language ("beyond the tape" → zero points) for directly entered distances
  only, where a genuine exact-0.000 m nose-to-spot measurement is physically
  impossible (any real measurement shows a small delta and lands in the top
  band as before). Zero means zero on every real capture path with no engine
  change: direct entry via the `{0, 0}` row, points-tape reading 0 via the
  existing `OffScaleReading`, and tape-measure 0.0 via off-scale once the
  tape-measure scale exists (`kanban/completed/tape-measure-scale.md`). The
  only remaining split is synthetic — composing a mathematical d=0 distance
  through the physical scale reads the top mark — at an unphysical point no
  scorer can produce; it is pinned, not fixed (`TapeLandingScaleProofTests`:
  catalogue comparison excludes the convention row — the physical tape has
  no 0 m mark; d==0 composition divergence asserted deterministically).
  Revisit with the tape-measure-scale story or
  `kanban/completed/gs_13_jerilderie-2010-tape-witness.md`. Do not add an engine
  zero-branch, do not "fix" the tape-path first-band award at 0, and do not
  drop the convention row to reunify them.

- **Scoring predicates cannot reference task timing or parameters.**
  **Decided 2026-09-28** (same story, WI-4). `Comparison` is
  metric↔metric/literal only (`ScoringVocabulary.cs:156-166`); `ParameterRef`
  has no predicate slot and `ParameterResolver` never rewrites predicates —
  so `flightTime < W` is written as a literal on every Fixed-time task
  (the whole stopwatch-pair set: 600/900/540). A parameterised or
  `UntilAllFlightsComplete` task with a horn-blind conditional would need
  new vocabulary; invent none speculatively. Reopen only when such a task
  actually needs a timing-aware predicate.

- **The `.class` notation parser** (the writing notation, withdrawn 2026-10-29, was
  never an input format) and **class-definition drift detection** — both settled
  out of scope.

- **No fly-offs and no tie-breaking in the NZ NDC pipelines.** **Decided
  2026-09-04** (`kanban/completed/nz-ndc-seed-classes.md`, Interpretation 1).
  `NZ.2.4(d)` and `NZ.7.8(mm)(i)+c` fix the contest score at the raw sum of four
  rounds; an FAI-style fly-off (`5.5.11.13` / `NZ.7.8(ff)`) would nullify that
  total, so `SeedF5jNdc` and `SeedF5kNdc` are single-phase with no promotion
  and no drop, as `SeedNzF3kNdc` already was (Pete's 2026-08-30 ruling). X5J
  needs no decision — `NZ.7.6` states no fly-off. **Amended 2026-09-04
  (Pete's ruling): there are never any fly-offs in NZ NDC — not even the
  tie-break fly-off.** `NZ.7.8(ee)` a's fly-off half does not carry into the
  F5K NDC, superseding the story's Interpretation 2 and the "still binding"
  carry this entry first recorded. The best-dropped-score half of `3.16.26` a
  is doubly dead — vacuous at a fixed four rounds with no discard (`7.8(dd)(ii)`
  can never fire) and refused by adoption check 19 regardless. **Amended again
  2026-09-04 (Pete's ruling): NZ has NO tie-breaking at all — ties are never
  broken, announced equal ("1st equal") at EVERY placing — covering all eight
  NZ classes.** `UndefinedRequiresRuling` was the wrong shape (it asserts a CD
  ruling is required); the eight NZ seeds ship the new `EqualPlaces` directive
  — the "ties are never broken" rung the model had withheld until a rulebook
  context stated one — with adoption check 21 (it must stand alone) and no
  `PendingTieBreak` (nothing is pending).   `UndefinedRequiresRuling` remains
  for genuine silence: F5L and FAI General `C.15.6.1`. Reopen only if NZMAA
  amends `NZ.2.4` / `NZ.7.8(mm)` / `NZ.7.8(ee)`.

  **Narrowed 2026-12-05 (owner):** the ruling no longer covers the
  standard-format Class Q (`85f-nz-q-f5k`). It breaks ties as `NZ.7.8(ee)(i)`
  says — the best dropped score, then a tie-break fly-off on a task the Contest
  Director names — through `BestDroppedScore` and `TieBreakFlyoff`. The NDC
  seeds and the other NZ seeds keep `EqualPlaces`.

- **Class Q reads two clauses that disagree as follows.** **Decided 2026-12-05**
  (owner, `kanban/completed/nz-class-q-f5k-seed-and-parallel-runs.md`
  decisions 2 and 3). (1) A flight landed outside the Launch and Landing Area
  scores **zero** (`NZ.7.8(l)(iv)`); `NZ.7.8(cc)(iii)` also mentions a penalty
  for it but gives no amount, so none is applied — GliderScore's "landed out of
  pilot area" tick is read as this landing. (2) Task A and D total flight time
  is capped at **585 s**, the tasks' own number (`NZ.7.8(ll)(i)`, `(iv)`), not
  the working time less one second per scored flight (`NZ.7.8(w)(v)`).
  `docs/rules/nz/` is untouched by either reading (house-keeping rule 1).
  Reopen if the NZMAA amends `NZ.7.8`.

- **The ALES 200 NDC format is scored without the 75 m flight cancellation.**
  **Decided 2026-09-27** (Joe Wurts, senior MFNZ Soaring SIG member, verbal
  ruling). The rulebook clause `NZ.4.13(c)` cancels a flight landing more than
  75 m from the designated spot, and reaches Class M through the electric
  precision-landing table the class adopts (`NZ.7.4(c)(ii)`); the parent
  definition (`SeedNzMAles200`) encodes it as a `flightValidWhen` gate. The NDC
  definition (`SeedNzMNdc`) deliberately drops both the flag and the gate: an
  outside-75 m landing forfeits the landing bonus and keeps its flight points.
  This contradicts the published rulebook as written — the ruling is local
  practice, not rulebook text — and `docs/rules/nz/` is untouched by it
  (house-keeping rule 1). Note also the companion corpus decision taken the
  same day: the corpus moved to the October 2024 Rev 3.0 edition, which scopes
  the 75 m rule to electric precision-landing classes only, so Classes N and P
  are no longer subject to it at all (they had been, under the March edition's
  standalone-clause placement). Reopen if the NZMAA next revises Section 5, if
  the SIG ruling is confirmed in writing in different terms, or if it is
  withdrawn.

- **ALES 200 / N / P task-round scores floor at zero as local practice.**
  **Decided 2026-09-30** (Joe Wurts, senior MFNZ Soaring SIG member, WhatsApp
  verbatim: Q "For Class M ALES200 + NDC, where NZ.7.4 states no floor, is the
  intended scoring max(0, raw) per round — same for N (NZ.7.5) and P (NZ.7.7)?"
  A "I would go with the assumption of no negative scores"). `NZ.7.4/7.5/7.7`
  state `+1/-1` bands with no floor — the corpus-wide scan hits only
  `NZ.7.8(c)(iv)` — so `80/81/83/85` carry `FloorAtZero = true` against silent
  text, same standing as the 75 m NDC deviation above: `docs/rules/nz/`
  untouched (house-keeping rule 1). Hedged wording ("assumption") recorded as
  given; scope is exactly the four definitions asked about, not H/O/Q. Reopen
  if NZMAA writes a floor into Section 5 or the SIG ruling is refined/withdrawn.

- **NZ Class R and Class R NDC floor the round score and the competition total at
  zero as local practice.** **Decided 2026-12-05** (owner;
  `kanban/completed/nz-class-r-eres-2m-seed.md`, Decision 7). `NZ.7.9` states no
  floor, yet a long overrun prints a negative raw score: a 650 s flight scores
  300 − 350 = −50. `SeedNzREres2M` and `SeedNzRNdc` therefore carry
  `FloorAtZero = true` and `FloorTotalAtZero = true`, extending the NZ ALES local
  practice recorded above, whose ruling covered Classes M, N and P only.
  `docs/rules/nz/` is untouched (house-keeping rule 1). Reopen if NZMAA writes a
  floor, or rules one out, in Section 5.

- **OPEN CD question — 50-f3j all-negative group: no datum seeded against silent
  text.** **Recorded 2026-09-30** (WI-6 of
  `kanban/completed/competition-total-floor-and-fai-floor-audit.md`, no local ruling
  sought or given). F3J's scoring clauses state no floor anywhere: `F3J.10.10`
  (winner = highest aggregate flight-plus-landing-minus-penalties → 1000, no floor
  sentence), `F3J.10.11` (losers = own/winner × 1000, no floor), `F3J.11.4` (final
  placing, no floor). But the raw CAN print negative without any penalty — the
  `Constant(-30)` overfly deduction (`SeedF3J.cs:109`, F3J.10.3) drags a near-zero
  flight below zero (e.g. 25 s flight − 30 overfly = −5) — so an all-negative
  group is reachable in principle, and there the 1000-basis inverts (a −20 loser
  against a −5 winner normalises to 4000, unclamped). Per the fai-rules rule this
  stays UNSEEDED: silence without a ruling is a question, never an inference, never
  an engine default. Scope is exactly `50-f3j` TaskD plus its fly-off task;
  `docs/rules/` untouched. Companion rows closed the same day with no question:
  20-f3b (Task A raw provably ≥ 480 by working-time-capped arithmetic) and 60-f5l
  (raw provably ≥ 480 the same way), while 40-f5k seeded `FloorAtZero` on a stated
  clause (5.5.10.1). Close this by seeding (if the CD states a floor) or by a
  recorded ruling either way.

- **NZ Class H (Thermal 2 Metre) — three settled calls.** **Decided 2026-09-27**
  (Pete; `kanban/completed/nz-class-h-thermal-2m-seed.md`). **(a) The
  `NZ.3.6(b)` repeat-attempt grounds reach Class H** (it is the first modelled
  tow-launched NZ class) **but nothing is encoded**: the grounds state no
  scoring outcome, so `SeedNzHThermal2m` carries
  `UndefinedRequiresRuling`/`UndefinedRequiresRuling` with the `minNewGroup`
  no-default parameter and **`MaxLaunches` unset** — a repeat is CD workflow,
  its recorded evidence an additional attempt that `LastFlight` selection
  ignores. Don't "fix" the unset `MaxLaunches` to 1 or 2: the `(c)(vii)`
  once-per-official-flight limit and its interference exception are not
  enforceable as a single launch count, and the CD-frees-it shape was
  considered and declined. **(b) `NZ.5.5(d)(iii)`'s contest-time expiry is
  contest flow, not scoring** — `contestTime` is a no-default parameter no
  scoring stage consumes (the F3F unconsumed-parameter precedent); don't add
  expiry gating to the scoring pipeline. **(c) The `(e)(iii)` >60 s forfeit is
  a whole-flight forfeit** — flight points AND landing bonus, a cliff not a
  clamp (240 s against the 3-minute target scores 120, 241 s scores 0); the
  "flight points only, landing survives" alternative was considered and
  rejected. Validity is also fixed at five (`MinRounds = 5`, the `(d)(ii)`
  "required to complete" reading) — a weather-truncated contest scores invalid,
  accepted. Reopen on an NZMAA revision of Section 5.

- **NZ Class C (Premier Thermal Duration) — three readings of defective or silent
  text.** **Decided 2026-12-06** (owner;
  `kanban/completed/add-premier-duration-class.md`, Decisions 1, 2 and 5).
  **(a) Flight points run to 600.** `NZ.5.3(e)(i)` says "up to a maximum of 360
  points"; it is read as an error against the 10 minute flight of `(a)` and the
  deduction from 600 s of `(e)(ii)`, so `SeedNzCPremier` scores 9:50 as 590, not
  360. Don't add a 360 cap. **(b) Landing points use the gliding table of
  `NZ.4.12`** (100 within 0.2 m down to 30 within 15 m, nothing beyond):
  `NZ.5.3` assumes precision landings and gives no table. **(c) Timing ends at
  first touch of the ground** (`NZ.4.10(b)`), not when the model comes to rest
  as `NZ.5.3(e)(i)` words it. This is how the timekeeper reads the watch, so no
  seed datum carries it. `docs/rules/nz/source-docs/` is untouched
  (house-keeping rule 1). Reopen if NZMAA revises `NZ.5.3` or rules otherwise.
- **NZ class P, airborne at round end, follows `NZ.7.5(k)`.** **Decided 2026-12-11:**
  the wording of `NZ.7.7(e)(x)` cannot be meant, so the class P seed treats a model
  still airborne when the round ends as `NZ.7.5(k)` does. Example: Sam is still flying
  when the 60-minute round ends, so his flight time stops at 60:00 and he scores no
  landing points; read literally, `NZ.7.7(e)(x)` says a model must still be flying
  for its landing to count. Reopen when NZMAA confirms what it means.

## GliderScore replay harness

- **The FAI F5L seed `60-f5l` has no corpus witness, by choice.** **Decided
  2026-12-05** (owner; `kanban/completed/nz-class-r-eres-2m-seed.md`, Decision
  3). The only fixtures that flew it are NZ eRES competitions, and those are scored
  under the national Class R (`NZ.7.9`), so their parallel runs pair with
  `88-nz-r-eres2m` or `89-nz-r-ndc` instead. Nothing replays `60-f5l` against a
  GliderScore result; its tests are the seed's own. Don't restore an F5L parallel
  run on an eRES fixture for coverage. Reopen when the corpus gains a competition
  flown under the FAI F5L rules.

- **Exact-decimal oracle comparison stands; GliderScore's binary64 raw artefacts are
  ledgered, never tolerated or emulated.** **Decided 2026-08-28** (WI-6 stop-and-triage
  of `kanban/completed/nz-fixture-replay-scenarios.md`, story-owner ruling). Comp 54's
  committed oracle deliberately preserves three unrounded double-sum RawScore values
  verbatim (281.70000000000005, 682.5999999999999, 385.20000000000005 — named by the
  fixture's own `valuesAsPersisted` note), because GS computes and persists raws in
  binary64 while Soarscore's `FlightInterpreter` computes exact decimal; deltas ≤ 1e-13
  and the 1-dp normalisation grid washes them out. The rejected alternatives: a
  comparison tolerance (the harness exists to catch exactly this class of noise — the
  original D6 stance), rounding the oracle (frozen output), and emulating binary64 in
  the engine (bending the model to a storage artefact). Resolution: citation token
  **R1** joins the accepted ledger tokens (D1–D6, trap 3, N1) and the three cells are
  ledgered raw-grain divergences with the count pinned as `ledgerSize` in the registry. Anyone tempted
  to "fix" the remaining 3-cell mismatch on f3k-june-2020 is looking at this decision.

- **`NbrForTeamScore ≠ 3` is a ledgered semantic divergence (citation token `T1`),
  never emulated.** **Decided 2026-09-02** (teams-mvp.md WI-9, owner decision 8).
  GS's `NbrForTeamScore` knob names how many members score per team; the MVP
  classification method is fixed at three (`bestThreeScoreSum`). A fixture
  declaring a different count (witnessed: f3k-sample-comp = 2, jerilderie-2010
  = 4) declares a method the MVP does not have. The adapter maps what is
  representable — team-number → scoring-team membership (decision 8) and →
  protection-group membership — but never bends the MVP to the knob: the
  team-classification configuration stays unset, the harness's team grain does
  not run for such fixtures, and one documentary `T1` entry per fixture's
  `divergences.json` pins why. Ledgered only where team scoring is actually
  active (`UseTeams=true`); an inert `NbrForTeamScore` under `UseTeams=false`
  (f3j-international-flyoff) is not a divergence. The corpus-wide extraction
  carries zero `OmitFromTeamScore=true` rows, so decision 8's
  protection-only mapping arm is implemented (Contributes = !OmitFromTeamScore)
  but unexercised by any replay fixture — a coverage fact, not a deferral.

- **Pass-through (a task with no `Normalise`) stays an identity on raws,
  including negative ones — GS's option-0 floor is not replicated.** **Decided
  2026-08-28** (`kanban/completed/normalisation-lower-clamp.md`, decision D4).
  GS floors the rounded raw when a task has no normalisation
  (`Scoring_MOD.vb:277`), but no fixture exercises a no-normalisation negative
  raw, and flooring the pass-through would change raw-grain semantics the
  fixture oracles pin — comp 121's negative raw (−2026) matches GS's persisted
  score sheet exactly at the raw grain, and the negative-to-zero outcome is
  implemented one grain later, uniformly, in `NormalisationEngine`'s lower
  clamp (every task whose `Normalise` is non-null, both directions). If a
  future fixture ever witnesses a negative pass-through raw, that is a new
  triaged divergence, not a reason to floor here.
  **Amended 2026-09-27** (`kanban/completed/minimum-score-floor.md`): the
  identity default stands, but the engine now floors where a task's
  `FloorAtZero` definition datum states it — the rulebook-stated route
  (e.g. F5J 5.5.11.12 f; NZ.7.8(c)(iv)), not the engine policy this decision
  refused. Comp 121's fixture-local definition states no datum, so its −2026
  oracle is untouched.
  **Amended 2026-09-30** (`kanban/completed/competition-total-floor-and-fai-floor-audit.md`):
  the second rulebook-stated route lands at the competition grain — a phase-level
  `FloorTotalAtZero` datum (`PhaseDefinition`), floored once at final assembly
  per phase (`max(0, phaseAggregate − deduction)` on both `Score` and
  `PreDropScore`), seeded only where a phase's own clause states it (30-f5j
  preliminary and 85c single phase, both via FAI F5J 5.5.11.12 n — "at the end
  of the preliminary rounds", so fly-off phases stay absent). The identity
  default is untouched at both grains: unfloored phases contribute as today,
  and the D-A4 acceptance pin keeps a floored-off fixture class to prove the
  raw −1000 still passes through where no datum is stated.
  **Amended again 2026-09-30 (owner ruling — design questions on the same story):**
  the datum moves to **class level** (`ClassDefinition.FloorTotalAtZero`) and is
  **seeded corpus-wide (all 17 classes)** — the owner rules that the floor "in
  general applies to all classes", with `docs/rules/00-general-rules.md` sec 6
  ("A score that would go negative is recorded as zero (penalties still stand)")
  as the common statement. Authority recorded honestly: sec 6 is digest synthesis
  of the common rule, not verbatim CIAM text (the only verbatim
  competition-grain floor in the sources is 5.5.11.12 n; the per-class finals —
  F3B.2.8, F3J.11, F3K.10.1, 5.5.10.16, 5.5.12.12 — are each silent, checked
  clause by clause), corroborated by GS prior art flooring the final score after
  penalties (`Rpt_Results_Overall_MOD.vb:2690-2712`); NZ classes ride on this
  ruling, their rulebooks silent (85c additionally via NZ.2.4(c)). The identity
  default survives only in principle now (an unseeded definition still passes
  through); every corpus class floors `max(0, total − penalties)` on both keys,
  fly-off totals uniformly with the rest. The D-A4 acceptance fixture clears the
  class datum to keep pinning the raw −1000. Full suite green unchanged at every
  stage (including all GS replay and parallel-run oracles — no negative
  post-deduction total in any oracle).

- **The parallel-run comparator runs the ranking and score-cell grains only;
  the parity comparator's conservation and team grains are deliberately not
  run there.** **Decided 2026-09-06**
  (`kanban/completed/seed-definition-parallel-run.md` WI-2). The parallel
  claim is stated at the grains the ledger triages — the ranking grain
  against the GS oracle plus the raw/normalised cells — and the landed ales
  pair is `UseTeams=false` anyway, so neither unrun grain is exercised by it.
  Add them when a pair actually needs them, not before; the comparator was
  widened private→internal only (`Comparator.cs`), so this is a scope
  decision, not a structural limitation.
  **Reopened 2026-10-03** (`kanban/completed/gs_10_teams-grain-parallel-comparison.md`):
  the gated teams grain lands for exactly the pairs the parity
  `TeamGrainOverlap` predicate opens with a team oracle present
  (f3j-international: `UseTeams=true`, `NbrForTeamScore=3`, populated teams,
  `expected-teams.json` present) — the pair this decision's own "when a pair
  actually needs them" clause anticipates. The conservation grain stays out;
  pairs where the gate stays shut (ales, christchurch) run unchanged.
- **The NZ F3K GliderScore class leaves out the user tasks `U10` and `U15`.**
  **Decided 2026-11-18** (`kanban/completed/f3k-gliderscore-variant-mapping.md`). In
  GliderScore they are "user task, all times count" over 10 or 15 minutes: the
  organiser's own rule, scored by hand. The class model holds task rules as data, and
  any rule chosen for them would be invented. No NZ-master competition schedules
  either. A club that wants them selectable would add them as "all flights count,
  no cap" tasks, which the existing vocabulary can say.

## Teams

- **The teams-MVP standing exclusions stay out — each is an Option-3 upgrade
  path, not an omission.** **Decided 2026-09-02**
  (`kanban/completed/teams-mvp.md`, §Standing exclusions). No
  officials/team managers, no delegation/eligibility validation, no roster
  sizes or substitutions, no event-type mandatory/prohibited protection
  policy, no adjacent-group preference, no placing-sum classification method
  (the vocabulary's one MVP member is `bestThreeScoreSum`), no fly-off
  protection (subsumed by the fly-off draw deferral above), no team rename or
  team-removal events, no reopen/refinalise command (the existing §Task-round
  lifecycle stub). Post-finalisation scoring-team corrections are allowed and
  surface as declared-vs-derived divergence through
  `GET /competition-team-result` — never a retroactive mutation of the
  declaration.

- **A scoring team and its protection group stay in step by TOP-UP ON DEMAND,
  never by ongoing sync — and there is no "unprotect this team" path.**
  **Decided 2026-10-20** (`kanban/completed/ui_protect-scoring-team.md`,
  decisions 2, 3 and D1/D6). `POST /protect-scoring-team` re-derives the
  group's membership from the team's current live members each time it is
  pressed, and never removes anyone; the link is stored on the protection
  group (`ScoringTeamRef`), so the group follows a team if rename ever lands.
  Two things are deliberately NOT built: (a) an ongoing sync, because
  `/assign-scoring-team-membership` and `/clear-scoring-team-membership` would
  then write protection membership and acquire a draw gate by the back door —
  contradicting teams-mvp.md decision 6 (scoring-team commands stay ungated);
  and (b) a removal path — no "unprotect this team", no protection-group
  delete — because a half-applied batch of protection memberships is
  unrecoverable (protection freezes at the draw and no delete command exists).
  The client renders the reverse drift (a member kept apart but no longer on
  the team) from the two reads; the engine does not detect it. Reopen as a
  backlog story if an organiser needs either, not silently.

## Pilot groups

- **Bulk registration from a group is refused *for now* — the picker client
  fans out over the existing `RegisterCompetitor`.** **Decided 2026-10-17**
  (`kanban/completed/pilot-groups.md`, WI-9). One person, one command, with
  its own existence + duplicate checks intact: a bulk command would duplicate
  that enforcement surface for one fewer round trip, at club scale (≤ 65
  pilots) tens of local requests. Reopen deliberately as
  `kanban/backlog/bulk-register-from-group.md` (which carries the
  all-or-nothing-vs-per-person design question) only if organisers feel the
  pain — never as a silent scope increase on the pilot-groups thread.

## Score capture and corrections

- **Correcting a flight's launch time is not built, and `Flight.LaunchAt` is not a
  scoring input.** **Decided 2026-08-18** (`kanban/completed/amend-a-measurement.md`,
  working WI-6). The thread began intending to close `FlightOpened`'s uncorrectable
  `launchAt` alongside `MeasurementAmended`. A rule check reversed that: **no rule in
  either rulebook requires the clock time at which a flight was launched.** The rule
  map's "What the timer records" table lists flight-time precision, landing distance
  and launch height across all seven FAI classes — durations, distances and heights,
  no wall-clock instant. Every timing-validity rule is a captured *flag* instead:
  `launchedInWorkingTime` (`F3K.7`), `landedWithinWindow` (`F3K.9.3`),
  `launchedOnSignal` (`F3K.11.3`), `launchedWithin30s` (F3F). F3B Task C records
  elapsed leg time; F5J's AMRT is a motor-run duration; reflight adjudication turns
  on an official witnessing the hindrance.

  It could not have been otherwise: deriving flight validity in the core system by
  comparing `LaunchAt` against the working-time window is exactly the class-specific
  leak `TimeWindow`'s doc comment (`src/Soarscore.Domain/Entries/Entry.cs:32-45`) and
  AGENTS.md's core architectural law forbid — the class model owns it as data, via
  `TaskDefinition.FlightValidWhen`. So the scoring-relevant fact about a launch is a
  `Measurement`, corrected by `MeasurementAmended` like any other, and a mistyped
  `LaunchAt` has no scoring consequence now or later.

  Do not reopen this as "the launch amendment we forgot". The follow-on question —
  whether the field should exist at all — is a story, not a deferral:
  `kanban/completed/remove-flight-launchat.md`.

- **A mislabeled launch sequence cannot be corrected.** **Decided 2026-08-24**
  (`kanban/completed/out-of-order-flight-entry.md`, WI-7). Out-of-order entry made
  `flight.sequence` a caller-supplied launch label — but once opened it is immutable:
  there is no renumbering event and `FlightOpened` is deliberately not correctable the
  way a `Measurement` is (an amendment would have to rewrite history rather than append
  beside it, since the label *is* the address measurements are filed under). Today's
  remedy for a mislabel is annulling the Entry and starting a fresh one — a CD act,
  proportionate to how rarely a scorer mislabels a launch at club scale (≤ 65 pilots,
  scorecard in hand). Reopen only if CDs hit it in practice.

## Annulments and penalties

- **The task-round coordinate on an aggregate penalty is recorded but read by
  nothing.** **Decided 2026-08-21** (`kanban/completed/annul-and-penalise-the-second-entry-thread.md`).
  F3B.1.7.b asks for a deduction "listed on the score sheet of the round in which
  the penalisation was applied", so `Penalty.TaskRound` records the coordinate when
  the client supplies it and the decide function validates it exists — but no
  score-sheet report exists to read it. The deferred half is that report; the
  recorded coordinate itself is correct to keep (it is data the rules ask to
  associate with the infraction, and retrofitting it later would be expensive once
  penalties are in real logs). Reopen as a `backlog/` story if a score-sheet read
  surface is wanted; today the audit trail is the stream itself.
  *Amended 2026-08-30* (`kanban/completed/aggregated-scoped-zero-effects-and-entry-scoped-disqualify-no-op.md`,
  D-A2/WI-1): the coordinate now also has a **scoring** reader — aggregate-scoped
  Zero* effects are routed by it to the task-round stage that zeroes. The deferred
  *score-sheet report* half above stands unchanged.
  *Amended 2026-12-06*
  (`kanban/completed/aggregate-penalties-accrue-per-task-round.md`): every declared
  points deduction now names a task-round, and aggregate-stage accrual, the cap and
  exclusion groups are resolved per task-round and flight number, so the coordinate
  also decides what a points penalty costs. The *score-sheet report* half still
  stands unchanged.

- **A declared-points deduction pre-normalisation stays direction-blind: no
  LowerIsBetter-aware behaviour until a rulebook or fixture exercises it.**
  **Decided 2026-08-27**
  (`kanban/completed/entry-scoped-deduct-points-penalties-inert.md`, design
  decision D4). At the raw stage a DeductPoints effect subtracts and floors at
  zero — the HigherIsBetter analogue of FAI General §6 / C.19. For
  LowerIsBetter tasks (F3B speed / F3F) deducting *points* from *seconds*
  pre-normalisation has no rule-grounded meaning in either rulebook, and no
  rulebook or fixture does it today; since `TaskResult` carries no direction,
  giving one would add machinery only to make an arbitrary choice precise.
  `ApplyRawPenalties`' function comment documents this. Surface it if a rulebook
  or fixture ever records a points penalty against a lower-is-better raw score.

- **A discretionary points deduction applies to the normalised score, on every task
  type.** **Decided 2026-11-03** (`kanban/completed/discretionary-penalties.md`). A
  discretionary `DeductPoints` (a conduct penalty the Contest Director sets under
  `C.19.1`) is taken off the final, normalised total, after the drop, on higher- and
  lower-is-better tasks alike. The recorder does not choose a basis: general rule §6
  subtracts class points penalties from the final score, and no rule gives a
  non-normalised deduction. So the direction-blind pre-normalisation decision above is
  not reopened, and a discretionary deduction never touches a raw score.

- **A discretionary `ZeroRound` zeroes the named task-round, not the whole round.**
  **Decided 2026-11-04** (`kanban/completed/discretionary-penalties.md`). The general
  rules give no zero scope for a discretionary penalty (`C.19.1`, general rule §6), and
  F3B scores each task separately, so the task-round is the unit a zero can name. The
  whole-round zero that F3K defines for specific infractions (`F3K.1.2`, `F3K.4.1`) is
  not extended to discretionary penalties. A class that needs whole-round scope would
  carry it as class data, not as a core branch.

## Authentication and authorisation

Deferred by `kanban/completed/authentication-and-authorisation.md` (2026-09-16,
WI-11).

- **CORS for a direct-SPA (non-BFF) caller.** **Decided 2026-09-16**
  (`kanban/completed/authentication-and-authorisation.md` WI-11). The planned
  web front-end is a separate consuming system (NFR-3) expected to use an SPA
  redirect/BFF flow, and the API's CORS surface today serves only the NdcScore
  companion SPA's origins (`kanban/completed/cors-for-ndcscore-spa.md`). If a
  future front-end calls the API directly from a browser origin with no BFF,
  its CORS policy is a decision of that front-end story — the origin list is
  knowable only once the consuming system exists. Do not "pre-open" CORS for a
  caller nobody has named.
- **Swagger UI stays anonymous under `oidc` in v1.** **Decided 2026-09-16**
  (`kanban/completed/authentication-and-authorisation.md` WI-11). The OpenAPI
  document
  carries the bearer security scheme (WI-9), so Swagger UI can be exercised by
  pasting a token; what is *not* wired is Swagger's interactive
  authorization-code/PKCE dance against Auth0, which would let a browser user
  sign in from the UI without ever holding a token. Deliberate: the UI is a
  developer surface, the SPA/BFF flow is the real front door, and wiring an
  OAuth2 redirect into Swagger is front-end-shape work that belongs with the
  front-end story. Reopen if the club ever wants organiser-only ad-hoc API
  poking without a token manager.
- **D5's email-second arm and the S kind's contact-details authority are
  narrowed.** **Decided 2026-09-17** (owner-approved amendment from the
  security review of PR #1; worked and **discharged** in
  `kanban/completed/secure-automatic-identity-linking.md`, closed 2026-10-19 —
  both guards shipped). D5's
  get-or-create let any verified token's email link onto the person
  registered under it — but that stored contact email was freely
  self-editable (`ChangePersonContactDetails` was plain self-or-organiser),
  so a linked person could point it at the bootstrap-listed organiser's
  address before that person ever signed in and capture the organiser's
  first verified sign-in — its `IdentityLinked` and `RoleGranted(Organiser)`
  both — onto their own person. The `email_verified` gate (2026-09-16)
  vouches for the incoming claim, never the stored match, so it did not
  close this. Two changes: the email-match arm now links only a person with
  **no identity links yet** (organiser pre-registration; a person that
  already signs in refuses with `auth.signIn.explicitLinkRequired` 409 — no
  events, no bootstrap grant, no PersonId in the response; cross-provider
  linking becomes an organiser `/bind-identity` act), and self-service
  contact-email changes accept only the stored address unchanged or the
  IdP-verified token email (`ContactDetailsPolicy`,
  `auth.contact.emailOwnership` 403; organisers unrestricted). D3's
  bootstrap rule itself is unchanged. The closed story's D5 text stands as
  history; where the two disagree, this entry wins.
- **D4's "every query is `Authenticated`" is narrowed: `FindPeople` is
  organiser-only and `GetPerson` is self-or-organiser.** **Decided 2026-09-16**
  (owner-approved amendment during the security review of PR #1 against the
  auth story). D4's blanket rule let any validated token read the whole roster
  (`/people`: every pilot's name, email, phone, home city, club and roles) and
  any person's full aggregate (`/person`: contact details, membership number,
  and — since WI-3/WI-6 — the raw `provider|subject` identity links). With
  open IdP signups that is effectively a public roster plus IdP-subject dump.
  The per-message policy table now maps `FindPeople` → `OrganiserPolicy` and
  `GetPerson` → `SelfOrOrganiserPolicy` (the S kind's own semantics — one's
  own record is one's own to read; `GetPerson` implements
  `ISelfPersonCommand`). `WhoAmI` and every other query stay `Authenticated`,
  and D4's per-query public-read opt-out (e.g. a public leaderboard) remains
  with its backlog stub. The closed story's D4 text stands as history; where
  the two disagree, this entry is the newer decision and wins.
- **D4 is narrowed a third time: `GetCompetitionEventLog` is organiser-only.**
  **Decided 2026-12-08.** The competition event log carries every actor and
  ruling, so any validated token (including a bound machine client) reading it
  was an over-grant. The policy table maps `GetCompetitionEventLog` ->
  `OrganiserPolicy`; non-organisers get 403 `auth.forbidden`. Every other
  query stays `Authenticated`. Earlier D4 text stands as history; this entry wins.
- **Open IdP sign-ups are closed in the Auth0 tenant, not in code.** **Decided
  2026-12-07** (owner, `kanban/completed/repo-audit-hardening.md` WI-2). The
  2026-09-16 D4 amendment above assumes "open IdP signups": any Google login
  that passes `email_verified` becomes a registered person and can read
  competitions and their audit logs, and could enter scores wherever a
  competition's capture mode is `AnyRegisteredPerson`. The decision is to restrict who can sign in at
  the identity provider — close sign-ups or allow-list the club's emails in the
  Auth0 tenant — so the people who reach the API are the people the organisers
  have named. No code changes: the API keeps trusting any validated token.
  Until the
  tenant is configured, the open-sign-up exposure stands; that is an
  operational step for the owner, not something the repository enforces.
  Reopen if the club ever wants the API itself to refuse unlisted people.

---

## Mutation testing

- **No mutation-testing gate until the runner is repeatable.** **Decided 2026-12-12**
  (`kanban/blocked/mutation-testing-with-stryker.md`). Stryker.NET 5.2.0 with its
  preview Microsoft.Testing.Platform runner is the only one that works with
  xunit.v3, and on this repo it cannot be gated. Same tree, same settings, the
  same 22 planted bugs in `Teams.cs` and `UnorderedPairs.cs` gave 9, 4, 6 and 6
  unnoticed (truth: 6), and a timeout counts as a kill. Removing
  `ArgumentNullException.ThrowIfNull(items)` from `UnorderedPairs.PairsOf`
  breaks no test, yet one run reported it caught because the tests timed out, so
  a gate would have passed a change that weakened the tests. A full Domain run
  had not finished after about 27 minutes (limit: 15), mostly from the heavy
  CsCheck properties running against every planted bug. Until then, test
  hardening checks hand-plant faults, as `kanban/completed/rem_scoring-test-coverage-gaps.md`
  did. Reopen when the MTP runner leaves preview and the kill and timeout
  results repeat (the nearest open report is stryker-net#3832), then pick up the
  parked story.

---

## Decisions that have since been taken up

Kept briefly, because the reasoning still binds the code that resulted.

- **`AnyRegisteredPerson` keeps meaning "any person the IdP lets in" — no code
  change needed beyond closing the tenant.** **Decided 2026-12-07**
  (`kanban/completed/repo-audit-hardening.md` WI-2, alongside the tenant
  decision above); **taken up 2026-12-11** by
  `kanban/completed/remove-any-registered-person-capture-mode.md` — the mode
  is removed outright, so configuring it is refused like any unknown mode and a
  stored configuration naming it reads fail-closed as organisers-only. The
  Auth0 tenant allow-list decision itself stands: closing sign-ups (or
  allow-listing the club's emails) at the identity provider remains the
  owner's operational step, independent of the mode's removal.

- **The ranking ladder stopped at rung 2 (Score DESC, PreDropScore DESC); the
  dropped-score rescue chain and the F3J/F5J qualifying-position rung stayed
  out.** **Decided 2026-08-29**
  (`kanban/completed/ranking-secondary-rawscore-key.md`, decision D2);
  **absorbed 2026-08-30** by
  `kanban/completed/tie-break-policy-in-class-definition.md` — both rungs
  are now stated per phase as `TieBreakDirective`s
  (`bestDroppedScore`, `qualifyingPosition`), read generically by the engine,
  with the display ladder kept as the absent-policy fallback. Still binding:
  the core system never branches on a class name — the directives are class
  data, and multi-phase orchestration (the fly-off qualifying-position wiring)
  remains future contest-flow work (story D9).

- **Multi-task rounds (F3B).** **Decided 2026-10-08: each task-round of a multi-task
  round gets its own independent grouping, tasks in definition order, no task selection
  input** (`kanban/completed/ss_multi-task-round-draws.md`, Recommendation). Rules basis:
  F3B.1.8 b sets per-task minima (5/3/8) that each bind their own task-round, and only
  requires composition to change every round. A shared grouping per round was rejected.
  Consequence recorded: a pair meeting in all three task-rounds of a round counts three
  meetings in the draw matrix. Task C starting order is not modelled. **Added
  2026-11-17, corrected 2026-11-18:** comp 3's F3B parallel run leaves its oracle
  undropped because the harness cannot name per-task discards. Comp 3 flew only five
  full rounds plus Duration and Speed of round 6, so the seed's per-task drop (F3B.2.8)
  removes only zeros and moves no total or place; its four ranking swaps and one team
  swap are GliderScore's stale stored cells (for example pilot 70's round 5 Distance
  cell stored as 18.0 against 818.18), the same swaps the parity ledger shows with no
  drop declared. Example: the seed puts pilot 42 at 20 and pilot 70 at 19, while GS's
  stale cells give 19 and 20. A non-zero per-task drop is witnessed by no fixture; it
  needs a fixture with more than five full rounds
  (`kanban/tech-debt.md`), and naming discards needs
  `kanban/backlog/gliderscore-multi-task-discard-identity.md`.
- **Catalogue-choice rounds.** **Decided 2026-08-08: each round's task is set at draw
  time** — `PhaseDrawn` grows a per-round task selection rather than a separate later
  event. Shipped as `kanban/completed/catalogue-choice-draws-plan.md`.
- **`Parameter.DefaultValue` was inert.** **Decided 2026-08-08: `ParameterResolver`
  falls back to the declared default**, rather than seeding `ParameterBound` events at
  `CreateCompetition`. The objection to a fallback does not hold —
  `AdoptedRules.Definition` is an immutable copy already in the log, so defaults are
  auditable and the effective value is reconstructible — and seeding would silently
  defeat `RulesAmended`'s retroactive intent. Shipped as WI-2 of
  `kanban/completed/bind-parameter-steel-thread-plan.md`.
- **Class-agnosticism enforcement is a text scan.** **Decided 2026-10-28**
  (`kanban/completed/rem_scoring-test-coverage-gaps.md`, WI-3). The guard in
  `tests/Soarscore.Architecture.Tests/ClassAgnosticismTests.cs` greps `src/`
  for class-specific tokens caselessly — `f3b|f3f|f3j|f3k|f5j|f5k|f5l|nzmaa|ales|radian|f3|f5` — rather than asking the compiler. A token list is finite by
  nature: a future class (or a class-named comment) outside the list would pass
  silently. A stricter check (for example, refusing any `F\d` or `Nz`-prefixed
  identifier in `src/`) produces false positives from legitimate words (`f3`
  appears in hex-like contexts, `Nz` in "Nzmaa" glossary prose) — the
  scan-plus-seed-rationale pair is the settled trade-off. Reopen if a new class
  lands and the scan misses it.
