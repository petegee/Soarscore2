# Story — A dummy flight completes a regular group

**Started:** 2026-11-25

**Raised:** 2026-11-24 (owner: pilots routinely fly as "dummies" so a lone pilot has
someone to normalise against, especially in NZ, and the system has to deal with it;
found while reviewing NZ master comp 118, `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md`)

## What

Let the draw make up a short group with one or more **dummies**. A dummy is a placeholder
slot in a group, not a competitor: it has no place or standing of its own. Every read of
the group, round or results shows it, labelled "Dummy X", "Dummy Y", with its raw and
normalised score for reference only, flagged so a client can grey it out. Each dummy is
either **drawn from the field** at draw time (a pilot who flies it without scoring, in
addition to their own group) or **left open** for the Contest Director to fill just in time
from whoever is free. Who flew each dummy is recorded and the dummy's flight is captured, but
neither ever counts for that pilot. A group flown against dummies is a complete group: its
real competitors are normalised against the dummy flights like any other group. The replay of
GliderScore data containing such a group must express this instead of refusing it. (Filename
kept so board citations survive; it predates the term.)

## Why it matters

The Contest Director and Scorer (`docs/users.md`) need a group of one never to block a
contest, and the Organiser needs the results to match what GliderScore printed.

Worked example (NZ master comp 118, F3B NI Round 2, Distance round 3): eleven pilots,
group size 2. With dummies Drawn, the draw makes five full pairs and then a short group: pilot
77 (Joe) plus one dummy. The draw drew pilot 102 (Steve) as that dummy, so Steve is told he
is "Dummy A" in round 3 group 6. Joe, with 16 legs against Steve's 7, is the highest in the
group and normalises to 1000. Steve is recorded as having flown it (7 legs), and it scores
him nothing: his round 2 and round 3 Distance stay 850 each. Had the Organiser asked for
groups of 3, Joe would get two dummies. GliderScore has no dummy concept, so it stored
Steve's flight as a row against Steve (7 legs, 437.5) as if it counted; the owner says that
was a mistake.

## Decisions (owner, 2026-11-24 / 25)

**Track:** full - new draw and scoring behaviour.

Corrected 2026-11-25: the first refinement had a Scorer record a dummy after the draw. The
owner replaced that: dummies are known at draw time. Corrected again after the plan audit
(2026-11-25), recorded below.

- **"Dummy" is a new term**, separate from a re-flight `Filler`; it is not a Competitor.
- **The draw option changes group sizing.** With dummies Drawn or Open, the draw makes full groups of the
  requested size, then one short group made up with dummies. Dummies make a group up to the
  size the Organiser asked for (the class minimum if none was given), not to the class
  minimum when that is larger. Today's generator spreads the remainder instead (eleven
  pilots at size 2 draw 3,2,2,2,2), so no lone pilot is ever drawn without this.
- **One dummy setting per draw: Off, Drawn or Open** (owner, 2026-11-25). Drawn: the draw
  names every dummy's pilot. Open: every dummy waits for the Contest Director to fill it on the
  day. Mixing drawn and open dummies in one draw is out of scope (new backlog stub if wanted).
- **Drawn dummy pilots are picked by a fixed rule** so the draw stays repeatable: the pilot
  with the fewest dummies in earlier rounds of this competition (drawn and Contest-Director-
  filled both count, whether or not the flight is entered yet), not in that group, ties broken by field order; the dummies in one group
  have distinct flyers; the pick is recorded in the draw event.
- **Dummies count toward the group's size and its valid-result count**, so `F3B.1.8 c`'s
  annulment (a group where only one competitor has a valid result re-flies) does not apply
  once a dummy has a valid flight. This is the owner's reading, club practice and not a rule.
- **Who flew a dummy is recorded**, for a drawn dummy and for an open one the Contest
  Director fills; the dummy's flight is captured. It is never scored for that pilot, and there
  is no better-of.
- **Dummies are visible, for reference only:** every read of a group, round or results shows
  each dummy as "Dummy X", "Dummy Y" with its raw and normalised score and a reference-only
  flag; no place, rank, standing or total.
- **Who is shown as the flyer:** the draw sheet and the entry reads show "Dummy A, flown by
  Steve (102)"; score, round and standings reads show only "Dummy A".
- **Before the dummy's flight exists** the group shows the real pilots normalised against
  themselves and stays flagged as awaiting the dummy's flight; the flag clears when the dummy
  is scored. The annulled flag follows the valid-result count as it does today, so it also
  shows until a valid dummy flight exists (owner, 2026-11-25). Both are display only and never
  block the round (NFR-4).
- **Scoring is ordinary normalisation.** The dummy flights are part of the group's
  normalisation: a real pilot scores their raw points as a proportion of the highest in the
  group (dummy flights included), times 1000. A zero flight scores zero, and a group where
  everyone scores zero scores zero for all, as usual.
- A pilot is still drawn into only one scored group per round; flying a dummy is the only
  exception, and never scores.
- **Plan (audit, for the contract step):** a dummy lives on the Competition's `Group` (not on
  `PilotGroup`, which no draw or score reads); `Group.CompetitorRefs` stays real competitors
  only. The Contest Director's assignment of an open dummy is opening the dummy's entry with a
  dummy label and the flyer as competitor. Scoring keys results by entry, so no change to the
  normalisation engine is expected. The draw is pure. Drawn dummies are counted inside the
  draw from the Competition's own earlier groups plus the rounds already drawn earlier in the
  same call (a drawn dummy has no entry until its flight is entered, and NFR-4 means the draw
  must not wait for that). Only dummies the Contest Director filled are read from the entries,
  and the handler passes that count in, as it already passes `phaseHasEntries` to
  `RejectDraw`.
- **Scope (audit):** WI-5 adds the comp 118 fixture as this story's acceptance check; the
  blocked story gets its own product-owner review afterwards, not completion here.

## Before starting

Re-verify (rule 8). Line numbers re-checked 2026-11-25 by the plan audit.

- **Rule reading to record (house rule 2).** `F3B.1.8 c` (`docs/rules/source-docs/f3-soaring-2025.md`
  line 194) re-flies a group where only one competitor has a valid result. It is class data
  (`MinValidResults = 2`, `tools/Soarscore.SeedData/SeedF3B.cs:103`, checked at
  `NormalisationEngine.cs:57`), so a valid dummy flight satisfies it with no class branch.
  `docs/rules/` is silent on dummies; the story states this as club practice and the rules
  docs are not edited.
- **New concept - stop the line (house rules 3, 4, 7).** `docs/soaring-domain-glossary.md`
  has no "dummy" entry. WI-1 reconciles the glossary, `docs/soaring-domain-class-diagram.md`
  (a Dummy-versus-Filler contrast beside the Filler role, ~308), `docs/aggregate-roots.md`
  (Competition `Group`, not `PilotGroup`) and AGENTS.md's map. The "Draw allocates 2..*
  Competitor" rule (`aggregate-roots.md` ~332, class diagram ~371) becomes "at least 2
  counting dummies, at least 1 real competitor". **Wording approved by the owner 2026-11-25, corrected
  2026-11-25 after the plan audit** (doc edits land with WI-1, not before): *Dummy - a
  placeholder the draw adds to the one short group, up to the requested group size, so the
  group can fly. It is not a competitor and has no place or standing; its score is shown for
  reference only. It is flown by a pilot the draw picks or one the Contest Director names on
  the day; who flew it is recorded, and the flight never scores for them.*
- **Checked 2026-11-25 against the tree:**
  - `prescribeDraw.competitorRepeated` `Competition.cs:1642`; `groupTooSmall` `:1663` (a hard
    floor of 2); `groupBelowClassMinimum` `:1687/1692` (SHOULD-level for F3B Task B, so it
    warns).
  - `PhaseDraw.BuildGroups` sizes groups as field / size and spreads the remainder
    (`PhaseDraw.cs:119-120`, `GroupSizes` `:157`); it is pure, with no unseeded randomness.
  - `Group` is at `Competition.cs:357`; `PrescribedGroup` `:482` has no dummy field; the
    replay goes through `/prescribe-draw` (`ReplayDriver.cs:749`).
  - Entry reflight guards: `openEntry.competitorNotDrawn` `Competition.cs:1910`,
    `OpenEntry.Guard.cs:38-45`, `openEntry.reflightDestinationTaken` `OpenEntry.Guard.cs:106`,
    `ScoringService.Walk.cs:407` `ValidateReflightShape`, `CollectCandidates` from `:263`.
    Each needs an explicit dummy exemption.
  - Task B's minimum of 3: `docs/rules/f3b.md:21`.
  - Today's replay routes Steve's row to the make-up path (`ReplayDriver.cs:1256`); the
    phantom-repeat step at `:1265` must stay untouched so f3j-international stays green.
- **Real GliderScore result exists.** The owner supplied
  `gliderscore/oracle-reports/F3B NI Round2 - Overall Results R1-R4.csv` (GliderScore's own
  Overall Results report for comp 118; the folder is gitignored, so the story copies it byte
  for byte into the fixture as `overall-results-transcript.csv`; UTF-8 with BOM, CRLF).
  Checked 2026-11-24: its Score column equals the sum of the best normalised score per pilot,
  original round and task, for all 11 pilots (Botherway 9591.57, Williams 9501.81, Wurts
  6998.57, Warner 5410.86). Joe Wurts shows 1000 for round 3 Distance; Steve Warner shows 850
  for round 2 and 850 for round 3 Distance, his 437.5 appearing nowhere. Ground truth and
  acceptance check. The fixture keeps GliderScore's rows as persisted; the replay driver
  translates Steve's group 6 row into a dummy flight he flew, it does not edit the data. A
  row whose `OriginalRoundNo` differs from `RoundNo`, where the pilot also has a regular row for
  that original round and task, is a dummy; pilot 152's Duration row has no such row and stays
  a make-up.
- **Not yet checked:** that `GetCompetitionProgress` running totals and
  `ScoreTaskRound.AwaitingCapture` ignore a dummy entry; the comp 118 data itself.
- **Unblocks** `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md` (comp 118). May help NZ master comp
  49's round 1 Distance group 6 (pilot 95 beside pilot 82); confirm its shape before
  claiming it, and treat it as a new backlog stub if it differs (rule 6).

## Test plan

- **Invariants:**
  - A dummy is never a competitor: it has no rank, place, standing or total, and is flagged
    reference-only wherever it is shown.
  - Every score, round and standings read that holds a dummy shows it as "Dummy <letter>" with
    its raw and normalised score and the reference-only flag, and never names a competitor
    for it; the draw sheet and entry reads show "Dummy <letter>, flown by <pilot>".
  - Ranks and places among real rows are consecutive, as if dummy rows were absent, and no
    real row's fields depend on whether dummy rows are listed.
  - The draw adds dummies only when the setting is Drawn or Open, only to the one short group,
    and only up to the requested group size (the class minimum if none was given).
  - The same field, settings and earlier dummy counts always give the same drawn dummy pilots; the pick is the pilot
    with the fewest dummies in earlier rounds of this competition (drawn and filled), not in
    the group, ties by field order; the dummies in one group have distinct flyers.
  - A competitor is drawn into at most one group per round, however many dummies the round
    has; a drawn dummy's pilot is never already in that group.
  - Dummy flights are in the group's normalisation: a real competitor's normalised score is the
    same as if the dummy were a competitor with that flight.
  - A real competitor who scores zero scores zero, even when every dummy also scores zero.
  - A valid dummy flight counts toward the class's minimum of valid results, so a lone pilot
    plus one valid dummy is never flagged annulled.
  - Before the dummy's flight is entered the group is flagged awaiting it, and the annulled flag
    follows the valid-result count; the awaiting flag clears when the dummy is scored (even
    for 0); the real pilots' scores never wait on it (NFR-4).
  - No dummy flight adds to or replaces any score of the pilot who flew it; the competition's
    event log names the flyer of each dummy.
  - Adding a dummy never changes any competitor's score in another group or round.
  - A dummy flyer never counts as having flown with the group's pilots in `GetDrawMatrix` /
    `PairwiseCoOccurrence`.
  - Neither the draw nor scoring branches on the competition class to treat a dummy.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/`):
  - `DrawingADummy.feature` (new): "An odd field gets one dummy beside the odd pilot out";
    "Asking for groups of three gives the odd pilot two dummies"; "An even field gets no
    dummy"; "The same draw gives the same dummy pilot"; "An open dummy is filled by the
    Contest Director on the day and recorded".
  - `ScoringAGroupWithADummy.feature` (new): "The lone pilot normalises against the dummy's
    flight"; "A lone pilot who scores zero scores zero, even if the dummies score zero too";
    "The group is flagged until the dummy is scored"; "A dummy is shown greyed-out in the group
    with raw and normalised scores"; "A dummy never appears in the standings or any pilot's
    total".
  - GliderScore replay of comp 118: "NZ F3B NI Round 2 matches GliderScore's Overall
    Results", pilots 77 and 102 included.

## Work items

- **WI-1** Using the owner-approved "dummy" wording, reconcile the glossary, class diagram,
  `aggregate-roots.md` (including the group-size rule) and AGENTS.md map.
- **WI-2** Domain: `Group` gains dummy slots (a label and an optional drawn flyer); the draw
  setting (Off, Drawn, Open) makes full groups then one short group made up with dummies by the fixed pick (drawn dummies counted inside the draw; the handler
  supplies each pilot's count of Contest-Director-filled dummies, read from the entries), recorded
  in the draw event; `PrescribeDraw` accepts prescribed dummies; dummies are exempt from
  competitor-once-per-round and the reflight guards listed above.
- **WI-3** Scoring: dummy entries normalise within the group but add no candidate for their
  flyer, rankings or totals; the group is flagged awaiting the dummy until its flight is scored; opening a
  dummy's entry names the flyer in the event log.
- **WI-3b** Reads: score, round and results queries expose dummies as labelled, reference-only
  rows with raw and normalised scores, GET only, excluded from rankings; the draw sheet and
  entry reads show the flyer; the draw matrix ignores dummy flyers.
- **WI-4** Replay driver: a GliderScore row meeting the dummy test replays as the group's
  dummy with its raw flight kept, never scored for the pilot; any other make-up stays an
  entitled re-flight.
- **WI-5** Add the comp 118 fixture with `overall-results-transcript.csv` as this story's
  acceptance check, then move `f3b-ni-round-2-2023-parallel-run` out of `blocked/` for its own
  product-owner review.

## Acceptance criteria

- Replaying comp 118 produces GliderScore's Overall Results for all 11 pilots (Wurts 1000 for
  round 3 Distance; Warner 850 and 850; Warner total 5410.86) with no row dropped.
- Through the API, drawing eleven pilots at group size 2 with dummies Drawn or Open gives five pairs and
  one group of the odd pilot plus one dummy; at group size 3 the odd group has two dummies.
- In the comp 118 replay, a GET of group 6 shows "Dummy A" with 7 legs raw and its normalised
  score, flagged reference-only; it appears in no standing or total, and Steve's totals are
  unchanged. `GetCompetition` and the entry queries show "Dummy A, flown by Steve (102)";
  `ScoreTaskRound` and `ScoreCompetition` show "Dummy A" only; `GetDrawMatrix` counts no
  Steve-Joe pairing for round 3.
- Build, tests on both stores, format, inspections, complexity and duplication gates pass.
