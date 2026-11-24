# Story — A dummy flight completes a regular group

**Started:** 2026-11-25

**Raised:** 2026-11-24 (owner: pilots routinely fly as "dummies" so a lone pilot has
someone to normalise against, especially in NZ, and the system has to deal with it;
found while reviewing NZ master comp 118, `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md`)

## What

Let the draw make up a group that is short of its class minimum with one or more **dummies**.
A dummy is a placeholder slot in a group, not a competitor: it has no score or place of its own
and is never a standing. Every read of the group, round or results shows it, labelled
"Dummy X", "Dummy Y", with its raw and normalised score for reference only, flagged so a
client can grey it out. Each dummy is either **randomly drawn from the field** at draw time (a
pilot who flies it without scoring, in addition to their own group) or **left open** for the
Contest Director to fill just in time from whoever is free. Who flew each dummy is recorded,
and the dummy's flight is captured, but neither ever counts for that pilot. A group flown against dummies
is a complete group: its real competitor is normalised against the dummy flights like any
other group. The replay of GliderScore data containing such a group must express this instead of
refusing it. (Filename kept so board citations survive; it predates the term.)

## Why it matters

The Contest Director and Scorer (`docs/users.md`) need a group of one never to block a
contest, and the Organiser needs the results to match what GliderScore printed.

Worked example (NZ master comp 118, F3B NI Round 2, Distance round 3): eleven pilots
make five pairs and one pilot over, so the draw would leave pilot 77 (Joe) alone in group 6.
Task B's minimum is 3, so the draw adds two dummies to group 6 (the club in fact flew one).
Say the draw drew pilot 102 (Steve) as one dummy and left the other open; just before group 6
flies, the Contest Director asks whoever is free to take the open one. Joe, with 16 legs against Steve's 7, is the highest in the group and
normalises to 1000; Steve is recorded as having flown it (7 legs). Steve's flight scores him nothing: his round 2 and round 3 Distance stay
850 each. GliderScore has no dummy concept, so it stored Steve's flight as a row against
Steve (7 legs, 437.5) as if it counted; the owner says that was a mistake. Here it is a
dummy flight that Steve flew.

## Decisions (owner, 2026-11-24 / 25)

**Track:** full - new draw and scoring behaviour.

Corrected 2026-11-25: the first refinement had a Scorer record a dummy after the draw. The
owner replaced that: dummies are known at draw time, and the draw can add N of them.

- **"Dummy" is a new term**, separate from a re-flight `Filler`; it is not a Competitor.
- **The draw adds dummies** to a group short of its minimum, as an option on the draw: N
  dummies to make up the class minimum. Each is **randomly drawn from the field** and/or
  **left open for the Contest Director to assign just in time**.
- **Dummies count toward the minimum.** A group with a dummy is not a group with only one
  competitor, so `F3B.1.8 c`'s annulment (a group where only one competitor has a valid
  result re-flies) does not apply: the owner's reading is that the lone pilot flies against
  the dummy. (This replaces the earlier "never counts toward the minimum".)
- **Who flew a dummy is recorded** (owner, 2026-11-25), for a drawn dummy and for an open one
  the Contest Director fills; the dummy's flight is captured too. It is never scored for
  that pilot, and there is no better-of.
- **Dummies are visible, for reference only** (owner, 2026-11-25): every GET of a group, round
  or results shows each dummy as "Dummy X", "Dummy Y" with its raw and normalised score and a
  reference-only flag; no place, no rank, no standing, no total.
- **Scoring is ordinary normalisation.** The dummy flights are part of the group's
  normalisation: the lone pilot scores their raw points as a proportion of the highest in the
  group (dummy flights included), times 1000. A zero flight scores zero, and a group where
  everyone scores zero scores zero for all, as usual. There is no special lone-pilot rule.
- A pilot is still drawn into only one scored group per round; flying as a dummy is the
  only exception, and never scores.

## Before starting

Re-verify (rule 8). The first two items need the owner before anything starts.

- **Rule reading to record (house rule 2).** `F3B.1.8 c` (`docs/rules/source-docs/f3-soaring-2025.md`
  line 194) re-flies a group where only one competitor has a valid result. The owner's
  reading is that a dummy is someone the pilot flies against, so the group never has "only
  one competitor". `docs/rules/` is silent on dummies; the story states this as club
  practice, not a rule, and the rules docs are not edited.
- **Comp 118 replay:** GliderScore's group 6 is Joe plus one dummy, below Task B's minimum
  of 3 (`docs/rules/f3b.md` line 19). The replay takes today's below-minimum treatment
  (`prescribeDraw.groupBelowClassMinimum`, `Competition.cs` ~1753) rather than adding a
  second dummy the data does not have.
- **New concept - stop the line (house rules 3, 4, 7).** `docs/soaring-domain-glossary.md`
  has no "dummy" entry. The same story reconciles the glossary,
  `docs/soaring-domain-class-diagram.md`, `docs/aggregate-roots.md` (PilotGroup / Group
  membership) and AGENTS.md's map. **Wording approved by the owner 2026-11-25** (doc edits land with WI-1, not before): *Dummy - a
  placeholder the draw adds to a group short of its minimum, so the group can fly. It is
  not a competitor and has no score or place. It is flown by a pilot drawn at random or
  named by the Contest Director on the day; who flew it is recorded, and the flight
  never scores for them.* No `docs/` change until approved.
- **Checked 2026-11-25 against the tree:**
  - A group below its minimum is refused or warned by the draw (`prescribeDraw.groupTooSmall`
    ~1724, `groupBelowClassMinimum` ~1753, `Competition.cs`).
  - The draw refuses a pilot twice in a round (`prescribeDraw.competitorRepeated`
    ~1703), which a dummy must not trip because it is not a competitor.
  - `Group.CompetitorRefs` is the drawn allocation (`docs/aggregate-roots.md` "Group
    membership"); how a dummy sits in it, and how normalisation reads a group with one
    real competitor, are for the plan audit.
  - GliderScore stores the dummy as a row against Steve in round 3 group 6 with
    `OriginalRoundNo` 2; today's replay reads it as an entitled make-up and
    `openEntry.reflightDestinationTaken` (`OpenEntry.cs` ~190) refuses it.
- **Real GliderScore result exists.** The owner supplied
  `gliderscore/oracle-reports/F3B NI Round2 - Overall Results R1-R4.csv` (GliderScore's own
  Overall Results report for comp 118; the folder is gitignored, so the story copies it byte
  for byte into the fixture as `overall-results-transcript.csv`; UTF-8 with BOM, CRLF).
  Checked 2026-11-24: its Score column equals the sum of the best normalised score per pilot,
  original round and task, for all 11 pilots (Botherway 9591.57, Williams 9501.81, Wurts
  6998.57, Warner 5410.86). Joe Wurts shows 1000 for round 3 Distance; Steve Warner shows 850
  for round 2 and 850 for round 3 Distance, his 437.5 appearing nowhere. Ground truth and
  acceptance check. The fixture keeps GliderScore's rows as persisted; the replay driver
  translates Steve's group 6 row into a dummy flight he flew, it does not edit the data.
- **Open for the plan audit (how, not what):** the shape of a dummy in a group and in the
  draw's output; how the replay driver recognises GliderScore's dummy row (a row against a
  pilot whose `OriginalRoundNo` is a round that pilot also flew); no class-specific branch.
- **Unblocks** `kanban/blocked/f3b-ni-round-2-2023-parallel-run.md` (comp 118). May help NZ
  master comp 49's round 1 Distance group 6 (pilot 95 beside pilot 82); confirm its shape
  before claiming it, and treat it as a new backlog stub if it differs (rule 6).

## Test plan

- **Invariants:**
  - A dummy is never a competitor: it has no rank, place, standing or total of its own, and
    is flagged reference-only wherever it is shown.
  - Every GET of a group, round or results that holds a dummy shows it as "Dummy <letter>" with
    its raw and normalised score and the reference-only flag, and never names a competitor
    for it (owner, 2026-11-25: label only; who flew it stays in the event log).
  - Removing every dummy from a read leaves every real competitor's score, rank and total
    unchanged.
  - The draw adds dummies only to a group below its minimum, and only when the option is on.
  - A competitor is still drawn into at most one group per round, however many dummies the
    round has.
  - Dummy flights are in the group's normalisation: a real competitor's normalised score is
    the same as if the dummy were a competitor with that flight.
  - A real competitor who scores zero scores zero, even when every dummy also scores zero.
  - No dummy flight ever adds to or replaces any score of the pilot who flew it; who flew a
    dummy is recorded; no other group's normalisation changes.
  - Dummies count toward the class minimum: with N dummies requested, a group of r real
    competitors is made up to the minimum, never beyond it, and never gets dummies when
    r already meets it.
  - A randomly drawn dummy is never a competitor already in that group, and never scores
    anything for the pilot who flies it.
  - Adding a dummy never changes any competitor's score in another group or round.
  - The lone pilot's score does not wait on the dummy's flight being captured (NFR-4).
  - Neither the draw nor scoring branches on the competition class to treat a dummy.
- **Scenarios** (`tests/Soarscore.Acceptance.Tests/Features/`):
  - `DrawingADummy.feature` (new): "An odd field gets dummies beside the odd pilot out";
    "An even field gets no dummy"; "A drawn dummy is a pilot who scores nothing for it";
    "An open dummy is filled by the Contest Director on the day and recorded".
  - `ScoringAGroupWithADummy.feature` (new): "The lone pilot normalises against the dummy's flight"; "A lone pilot who scores zero
    scores zero, even if the dummies score zero too"; "A dummy is shown
    greyed-out in the group with raw and normalised scores"; "A dummy never appears in the
    standings or any pilot's total".
  - GliderScore replay of comp 118: "NZ F3B NI Round 2 matches GliderScore's Overall
    Results", pilots 77 and 102 included.

## Work items

- **WI-1** Using the owner-approved
  "dummy" wording; reconcile the glossary, class diagram, `aggregate-roots.md` and AGENTS.md map.
- **WI-2** Domain: a group may hold dummy placeholders (drawn from the field or open); the
  draw option adds N to reach the class minimum; dummies count toward the minimum and are
  excluded from competitor-once-per-round, scoring, rankings and results.
- **WI-3** Scoring: dummy flights normalise within the group but are excluded from the pilot's own score, rankings and totals; who flew each is recorded.
- **WI-3b** Reads: group, round and results queries expose dummies as labelled,
  reference-only rows with raw and normalised scores (GET only), excluded from rankings.
- **WI-4** Replay driver: a GliderScore row against a pilot who also flew that row's
  `OriginalRoundNo` for the task replays as the group's dummy, its raw flight kept as the dummy flight, never scored for the pilot; a
  make-up for a round the pilot did not fly stays an entitled re-flight.
- **WI-5** Add the comp 118 fixture with `overall-results-transcript.csv`; unblock and complete
  `f3b-ni-round-2-2023-parallel-run`.

## Acceptance criteria

- Replaying comp 118 produces GliderScore's Overall Results for all 11 pilots (Wurts 1000 for
  round 3 Distance; Warner 850 and 850; Warner total 5410.86).
- Through the API, a draw of eleven pilots for a pairs task adds dummies to the odd group up to the minimum, and
  the lone pilot's round score is normalised against the dummy flights, nothing is scored for any dummy, and the pilot who flew each is recorded.
- A GET of group 6 shows "Dummy A" with 7 legs raw and its normalised score, flagged
  reference-only; it appears in no standing or total, and Steve's totals are unchanged.
- Build, tests on both stores, format, inspections, complexity and duplication gates pass.
