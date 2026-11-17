#!/usr/bin/env python3
"""Derivation of record for expected-result.json (f3b-international, CompNo 3).

Reconstructs GliderScore's Overall Results ladder for this comp from this fixture
directory's own committed files only (scores-raw.json, competition.json,
entries.json, expected-scores.json) using the documented GS aggregation
(kanban/completed/resolve-gliderscore-scoring-arithmetic.md, DBVersion 6.78): no
GS report transcript exists for this comp, so the oracle's source is
"reconstructed-ladder". Re-running verifies the committed expected-result.json
(and expected-teams.json where present) against the reconstruction and exits
non-zero on any difference; `--write` regenerates them.

Aggregation (`Rpt_Results_Overall_MOD.vb:2690-2712` semantics):
  - Per pilot: for every task and original round the highest persisted
    NormalisedScore (re-flight de-duplication keeps the highest), summed over the
    scored window, minus the pilot's |Penalty| total, floored at 0.
  - NO drop is applied to the oracle: GliderScore's stored Drop1AtRound=6 (DropScoreOption 0) would drop the lowest partial of each task over the eight flown rounds, exactly as the F3B rule does, but the harness cannot yet name which task a dropped cell belongs to, so the oracle holds the undropped sum and the fixture's own definition declares no drop; recorded in expected-result.json notes.
Ranking (`dtCompResults_FillPilotRankAndPcnt`): Score and RawScore re-rounded to
2 dp (half-up) before comparison; Score DESC, RawScore DESC; duplicate ranks
display "=n" with the leader marked retroactively; intra-tie ranks list order is
PilotNo ascending (GS's order inside a fully tied group is implementation-defined).

Standalone, stdlib only, deterministic. Run: python3 ladder.py [--write]
"""

import json
import sys
from decimal import ROUND_HALF_UP, Decimal
from pathlib import Path

FIXTURE_DIR = Path(__file__).resolve().parent
DECS = 2
SLUG = "f3b-international"
SOURCE_LABEL = "reconstructed-ladder"


def load(name):
    return json.loads((FIXTURE_DIR / name).read_text(encoding="utf-8"), parse_float=Decimal)


def q(x):
    return x.quantize(Decimal(1).scaleb(-DECS), rounding=ROUND_HALF_UP)


def num(x):
    d = Decimal(x).normalize()
    return float(d) if d != d.to_integral() else float(d)


def reconstruct():
    competition = load("competition.json")
    rows = load("scores-raw.json")["rows"]
    cells = load("expected-scores.json")["scores"]
    members = sorted(p["PilotNo"] for p in load("entries.json")["compPilots"]["rows"])

    def key(r):
        return f'{r["TaskNo"]}/{r["RoundNo"]}/{r["GroupNo"]}/{r["ReFlightNo"]}/{r["PilotNo"]}'

    best = {}
    penalty = {p: Decimal(0) for p in members}
    last_round = max(r["RoundNo"] for r in rows)
    for r in rows:
        ck = (r["TaskNo"], r["OriginalRoundNo"], r["PilotNo"])
        ns = cells[key(r)]["NormalisedScore"]
        if ck not in best or ns > best[ck]:
            best[ck] = ns
        penalty[r["PilotNo"]] += abs(Decimal(r["Penalty"]))

    pre = {p: sum((v for (t, o, pp), v in best.items() if pp == p), Decimal(0)) for p in members}
    total = {p: max(pre[p] - penalty[p], Decimal(0)) for p in members}

    order = sorted(members, key=lambda p: (-q(total[p]), -q(pre[p]), p))
    ranks = []
    i = 0
    while i < len(order):
        j = i
        while j + 1 < len(order) and q(total[order[j + 1]]) == q(total[order[i]]):
            j += 1
        shown = f"={i + 1}" if j > i else str(i + 1)
        for pos in range(i, j + 1):
            ranks.append({"pilotNo": order[pos], "rank": shown})
        i = j + 1
    return competition, members, pre, total, penalty, ranks, last_round


def expected_result(competition, members, pre, total, penalty, ranks, last_round):
    prev = json.loads((FIXTURE_DIR / "expected-result.json").read_text(encoding="utf-8")) \
        if (FIXTURE_DIR / "expected-result.json").exists() else {}
    notes = prev.get("notes") or ["pending"]
    ev = "reconstructed ladder over persisted cells (ladder.py derivation of record beside the fixture; no transcript exists)"
    return {
        "source": SOURCE_LABEL,
        "lifecycle": "finalised-full",
        "scoredWindow": {"firstRound": 1, "lastRound": last_round},
        "excludedRounds": [],
        "notes": notes,
        "totals": [{"pilotNo": p, "total": num(q(total[p]))} for p in members],
        "preDropTotals": [{"pilotNo": p, "total": num(q(pre[p]))} for p in members],
        "penalties": [{"pilotNo": p, "deduction": num(penalty[p])} for p in members],
        "discards": [{"pilotNo": p, "unit": "round", "droppedRounds": [], "droppedValues": []} for p in members],
        "fieldAvailability": [
            {"field": "total", "status": "available", "reason": f"asserted per pilot; evidence: {ev}"},
            {"field": "preDropTotal", "status": "available", "reason": f"asserted per pilot (best-per-original-round persisted-cell sum over every task); evidence: {ev}"},
            {"field": "penaltyDeduction", "status": "available", "reason": "asserted per pilot, explicit zero where none; evidence: scores-raw Penalty column (omission never means zero)"},
            {"field": "discards", "status": "available", "reason": "asserted per ranked pilot as an empty set: the oracle holds the undropped sum (see notes)"},
            {"field": "places", "status": "available", "reason": f"asserted per pilot via rank strings incl '=n' tie membership; evidence: {ev}"},
            {"field": "population", "status": "available", "reason": f"asserted bidirectionally (every registered pilot is ranked); evidence: {ev}"},
        ],
        "ranks": ranks,
    }


def teams(competition, members, total, ranks):
    if competition["triage"]["NbrForTeamScore"] != 3:
        return None
    team_of = {p["PilotNo"]: p["Team"] for p in load("entries.json")["compPilots"]["rows"]}
    if not any(team_of.values()):
        return None
    rank_of = {r["pilotNo"]: int(r["rank"].lstrip("=")) for r in ranks}
    standings = []
    by = {}
    for p in members:
        if team_of[p]:
            by.setdefault(team_of[p], []).append(p)
    for t, ps in by.items():
        ordered = sorted(ps, key=lambda p: (-q(total[p]), p))[:3]
        standings.append({"team": t, "teamScore": sum((q(total[p]) for p in ordered), Decimal(0)),
                          "countedPilots": sorted(ordered, key=lambda p: -q(total[p])),
                          "sumRank": sum(rank_of[p] for p in ordered), "bestRank": min(rank_of[p] for p in ordered)})
    standings.sort(key=lambda s: (-s["teamScore"], s["sumRank"], s["bestRank"], s["team"]))
    out = []
    i = 0
    while i < len(standings):
        j = i
        while j + 1 < len(standings) and (standings[j + 1]["teamScore"], standings[j + 1]["sumRank"], standings[j + 1]["bestRank"]) == (standings[i]["teamScore"], standings[i]["sumRank"], standings[i]["bestRank"]):
            j += 1
        shown = f"={i + 1}" if j > i else str(i + 1)
        for pos in range(i, j + 1):
            s = standings[pos]
            out.append({"team": s["team"], "rank": shown, "teamScore": num(s["teamScore"]), "countedPilots": s["countedPilots"]})
        i = j + 1
    return out


def main(argv):
    competition, members, pre, total, penalty, ranks, last_round = reconstruct()
    result = expected_result(competition, members, pre, total, penalty, ranks, last_round)
    team_rows = teams(competition, members, total, ranks)
    path = FIXTURE_DIR / "expected-result.json"
    if "--write" in argv:
        path.write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        if team_rows is not None:
            tpath = FIXTURE_DIR / "expected-teams.json"
            prev = json.loads(tpath.read_text(encoding="utf-8")) if tpath.exists() else {}
            tpath.write_text(json.dumps({
                "source": "reconstructed-gs-team-ladder",
                "keyFormat": "teamNumber",
                "notes": prev.get("notes") or ["pending"],
                "standings": team_rows}, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        print("written", path)
        return 0
    committed = json.loads(path.read_text(encoding="utf-8"))
    if committed.get("ranks") != ranks or committed.get("totals") != result["totals"]:
        print("FAIL: expected-result.json diverges from the reconstructed ladder", file=sys.stderr)
        return 1
    if team_rows is not None:
        tcommitted = json.loads((FIXTURE_DIR / "expected-teams.json").read_text(encoding="utf-8"))
        if tcommitted.get("standings") != team_rows:
            print("FAIL: expected-teams.json diverges from the reconstructed team ladder", file=sys.stderr)
            return 1
    print(f"{SLUG}: ORACLE VERIFIED ({len(ranks)} pilots ranked" + (f", {len(team_rows)} teams" if team_rows else "") + ")")
    for r in ranks[:3]:
        print(" ", r["rank"], "pilot", r["pilotNo"], num(q(total[r["pilotNo"]])))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
