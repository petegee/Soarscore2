#!/usr/bin/env python3
"""Ranking-oracle derivation of record for f3k-ni-series-1-2019.

Reconstructs the GliderScore Overall Results ladder for CompNo=33 "2019 F3K NI
Series 1 3 heats" (F3K, 15 rounds x groups G1-G3, 14 entrants) from this
fixture's own files only, and (re)writes expected-result.json with
byte-stable content.

Documented decisions (each encoded as executable assertions below):

D1 PENALTY -- exactly one row carries Penalty=300 (round 5, group 2, pilot 80,
   raw 418, normalised 793.2). GliderScore subtracts a pilot's penalty total
   from the sum of the round cells (the f3k-sample-comp transcript shows
   3602 - 200 = 3402). The persisted round cell stays pre-penalty. No other
   pilot has a deduction.

D2 FAITHFUL-NULL ROUNDING GRID -- GroupScoreOption / GroupScoreDecimals /
   RoundOrTruncate persist as Jet-null. The per-cell recompute proves the
   effective grid was points-normalisation rounded half-up to 1 dp, so every
   NormalisedScore cell, and every sum of cells, is an exact multiple of 0.1;
   the report-time re-round at 1 dp is the identity. All arithmetic uses
   decimal.Decimal so the totals carry no float residue.

D3 NO DROPS CAN FIRE -- Drop1AtRound/Drop2AtRound/DropScoreOption are Jet-null,
   Drop3AtRound..Drop5AtRound are the 99 sentinel and F3QDrop6to10 is
   '99,99,99,99,99', against at most 15 scored rounds. Hence Score == RawScore
   == sum of round cells minus the penalty, and the ladder is Score DESC,
   RawScore DESC, then shared rank.

D4 LADDER ROUND -- round 6 is task D. 8 of its 14 rows use the landing slot and 4
   of those the deduction slot; those slots hold real ladder rungs 6 and 7, not
   landing or deduction evidence. This script never reads Landing or
   FlightScoreDeduction; Phase B pins the census so a change fails loudly.

D5 STALE MOTOR FLAG -- 12 rows carry F5JMotorReStarted=true. It is an F5J-only
   column, not meaningful on an F3K comp, and nothing here reads it.

RANK DISPLAY -- standard competition numbering: tied leaders of equal Score
show "=n". Order within a tie is pilotNo ascending and insignificant.

MISMATCH POLICY -- every reconciliation is an assert: on failure the script
stops rather than emit a re-baselined oracle. A committed expected-result.json
must match this script's output byte-for-byte.
"""

import json
import sys
from collections import defaultdict
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

HERE = Path(__file__).resolve().parent
ORACLE = HERE / "expected-result.json"
Q1 = Decimal("0.1")
EVIDENCE = ("reconstructed ladder over persisted cells (ladder.py derivation of "
            "record beside the fixture; no transcript exists)")


def stop(msg):
    raise SystemExit(f"ladder.py: STOP-AND-REPORT: {msg}")


def require(cond, msg):
    if not cond:
        stop(msg)


def dec(value):
    return Decimal(str(value))


def round_half_up_decimal(ratio):
    """Exact-decimal half-up round to 1 dp."""
    return ratio.quantize(Q1, rounding=ROUND_HALF_UP)


def round_gs_binary64_emulation(ratio_float):
    """GS's RoundNumber(v, d=1) = Int(Nbr + 0.5*10^-d) floor semantics in binary64."""
    return int((ratio_float * 10) + 0.5) / 10.0


def main():
    competition = json.loads((HERE / "competition.json").read_text(encoding="utf-8"))
    entries = json.loads((HERE / "entries.json").read_text(encoding="utf-8"))
    scores_raw = json.loads((HERE / "scores-raw.json").read_text(encoding="utf-8"))
    expected_scores = json.loads((HERE / "expected-scores.json").read_text(encoding="utf-8"))

    rows = scores_raw["rows"]
    cells = expected_scores["scores"]

    def cell_key(row):
        return f"{row['TaskNo']}/{row['RoundNo']}/{row['GroupNo']}/{row['ReFlightNo']}/{row['PilotNo']}"

    members = sorted(r["PilotNo"] for r in entries["compPilots"]["rows"])
    names = {r["PilotNo"]: f"{r['FirstName']} {r['LastName']}" for r in entries["pilots"]["rows"]}

    # ---------- Phase A: fixture shape ----------
    require(len(rows) == 210, f"expected 210 score rows, found {len(rows)}")
    require(len(cells) == 210, f"expected 210 expected-score cells, found {len(cells)}")
    require(len(members) == 14, f"expected 14 entrants, found {len(members)}")
    require(members == sorted({r["PilotNo"] for r in rows}),
            "scores-raw PilotNos != entries membership")
    require(not [r for r in entries["compPilots"]["rows"] if r["Retired"]],
            "a pilot is retired: revisit the retired-pilot semantics")
    require(all(r["OriginalRoundNo"] == r["RoundNo"] and r["ReFlightNo"] == 0 for r in rows),
            "fixture should have no re-flights (OriginalRoundNo==RoundNo, ReFlightNo==0)")
    seen_pairs = defaultdict(int)
    for r in rows:
        seen_pairs[(r["PilotNo"], r["OriginalRoundNo"])] += 1
    require(all(v == 1 for v in seen_pairs.values()), "duplicate (pilot, original-round) pairs")
    require(sorted({r["RoundNo"] for r in rows}) == list(range(1, 16)), "rounds are not 1-15")
    per_pilot = sorted({len([r for r in rows if r["PilotNo"] == p]) for p in members})
    require(per_pilot == [15], f"every pilot should hold 15 cells, saw counts {per_pilot}")

    # ---------- Phase A2: the penalty (D1) ----------
    penalised = [r for r in rows if r["Penalty"] != 0]
    require(len(penalised) == 1, f"expected exactly one penalty row, found {len(penalised)}")
    pen = penalised[0]
    require((pen["RoundNo"], pen["GroupNo"], pen["PilotNo"], pen["Penalty"]) == (5, 2, 80, 300),
            "the penalty row moved: expected R5 G2 pilot 80, Penalty 300")
    require(cells[cell_key(pen)] == {"RawScore": 418.0, "NormalisedScore": 793.2},
            "pilot 80's penalised round cell drifted")

    # ---------- Phase B: ladder-round slot census (D4) ----------
    r6 = [r for r in rows if r["RoundNo"] == 6]
    require(len(r6) == 14, f"R6 should hold 14 rows, found {len(r6)}")
    require(len([r for r in r6 if r["Landing"] != 0.0]) == 8,
            "ladder census drifted: expected 8 R6 rows using the landing slot")
    require(len([r for r in r6 if r["FlightScoreDeduction"] != 0.0]) == 4,
            "ladder census drifted: expected 4 R6 rows using the deduction slot")
    require(not [r for r in rows if r["RoundNo"] != 6
                 and (r["Landing"] != 0.0 or r["FlightScoreDeduction"] != 0.0)],
            "non-zero landing/deduction outside R6 would contradict the recorded scope")
    require(competition["lookups"]["landingSchemes"] == []
            and "Dur" not in competition["familyRows"],
            "a landing scheme appeared: re-triage the ladder-round census")

    # ---------- Phase C: per-cell normalisation invariant (recomputed) ----------
    groups = defaultdict(list)
    for r in rows:
        groups[(r["TaskNo"], r["RoundNo"], r["GroupNo"], r["ReFlightNo"])].append(r)
    require(len(groups) == 45, f"expected 45 normalisation groups, found {len(groups)}")

    thousand = Decimal("1000")
    tied_winner_groups = 0
    for grows in groups.values():
        raws = {r["PilotNo"]: dec(cells[cell_key(r)]["RawScore"]) for r in grows}
        best = max(raws.values())
        winners = [p for p, v in raws.items()
                   if round_half_up_decimal(thousand * v / best) == Decimal("1000.0")]
        if len(winners) > 1:
            tied_winner_groups += 1
        for r in grows:
            ratio = thousand * raws[r["PilotNo"]] / best
            expect_dec = round_half_up_decimal(ratio)
            expect_flt = round_gs_binary64_emulation(float(ratio))
            got = dec(cells[cell_key(r)]["NormalisedScore"])
            require(expect_dec == got,
                    f"normalisation recompute (exact-decimal half-up) mismatch at "
                    f"{cell_key(r)}: recomputed {expect_dec} vs persisted {got}")
            require(abs(float(expect_flt) - float(got)) < 1e-9,
                    f"binary64-emulated recompute mismatch at {cell_key(r)}: "
                    f"{expect_flt} vs persisted {got}")

    # ---------- Phase D: persisted grid + knobs (D2, D3) ----------
    require(all(dec(c["NormalisedScore"]) == dec(c["NormalisedScore"]).quantize(Q1)
                for c in cells.values()),
            "persisted NormalisedScore left the 1 dp grid: revisit decision D2")
    scoring = competition["scoring"]
    for knob in ("GroupScoreOption", "GroupScoreDecimals", "RoundOrTruncate",
                 "DropScoreOption", "Drop1AtRound", "Drop2AtRound"):
        require(scoring[knob] is None, f"{knob} no longer Jet-null: revisit D2/D3")
    for knob in ("Drop3AtRound", "Drop4AtRound", "Drop5AtRound"):
        require(scoring[knob] == 99, f"{knob} no longer 99 sentinel: revisit D3")
    require(scoring["F3QDrop6to10"].split(",") == ["99"] * 5,
            "F3QDrop6to10 no longer all-99: revisit D3")

    # ---------- Phase E: aggregate (D1, D3) ----------
    totals = {}
    for p in members:
        own = [dec(cells[cell_key(r)]["NormalisedScore"]) for r in rows if r["PilotNo"] == p]
        deduction = sum((dec(r["Penalty"]) for r in rows if r["PilotNo"] == p), Decimal(0))
        pre_drop = sum(own)
        raw_total = pre_drop - deduction
        thresholds = [scoring[k] for k in ("Drop1AtRound", "Drop2AtRound", "Drop3AtRound",
                                           "Drop4AtRound", "Drop5AtRound")]
        fired = [t for t in thresholds if t is not None and t <= len(own)]
        require(not fired, f"drops unexpectedly fireable for pilot {p}: {fired}")
        require(raw_total >= 0, f"floor engaged for pilot {p}: unexpected negative total")
        totals[p] = {"score": raw_total, "pre_drop": pre_drop, "deduction": deduction}
    require({p for p, t in totals.items() if t["deduction"]} == {80},
            "only pilot 80 should carry a deduction")

    # ---------- Phase F: THE LADDER -> ranks ----------
    order = sorted(members, key=lambda p: (-totals[p]["score"], p))
    displayed = []
    i = 0
    while i < len(order):
        j = i
        while j + 1 < len(order) and totals[order[j + 1]]["score"] == totals[order[i]]["score"]:
            j += 1
        group = order[i:j + 1]
        rank_str = str(i + 1) if len(group) == 1 else f"={i + 1}"
        for p in group:
            displayed.append({"pilotNo": p, "rank": rank_str})
        i = j + 1
    tie_groups = sum(1 for d in displayed if d["rank"].startswith("="))
    require(tie_groups == 0, "a final-ladder tie appeared: revisit the rank-display note")

    # ---------- Phase G: emit oracle (byte-deterministic) ----------
    doc = {
        "source": "reconstructed-ladder",
        "lifecycle": "finalised-full-with-one-penalty",
        "scoredWindow": {"firstRound": 1, "lastRound": 15},
        "excludedRounds": [],
        "notes": [
            "Derivation of record: ladder.py beside this fixture (python3 stdlib, standalone) recomputes and writes this file; rerun must reproduce it byte-for-byte.",
            "Per-cell ground truth re-verified in-run: all 210/210 persisted NormalisedScore values equal round-half-up(1000 x RawScore / best-in-(TaskNo,RoundNo,GroupNo,ReFlightNo), 1 dp) under BOTH exact-decimal AND GS binary64 Int(Nbr+0.5e-d) emulation; per-cell normalisation basis is the GROUP throughout (F3K).",
            "Penalty (decision D1 in ladder.py): the single Penalty=300 row (round 5, group 2, pilot 80, raw 418, normalised 793.2) is subtracted once from that pilot's sum of round cells, as GliderScore does (f3k-sample-comp transcript: 3602 - 200 = 3402); the round cell itself stays pre-penalty and no other pilot has a deduction. GliderScore records no cause for the 300.",
            "Scoring knobs are faithfully Jet-null (GroupScoreOption/GroupScoreDecimals/RoundOrTruncate/DropScoreOption/Drop1AtRound/Drop2AtRound null; Drop3-5AtRound=99 sentinel; F3QDrop6to10 '99x5'): the effective grid was empirically points-normalisation half-up at 1 dp, every cell is an exact multiple of 0.1, so totals are too and the report-time re-round at 1 dp is the identity (decision D2; no default invented, no 0 dp re-round).",
            "NO drops can fire (decision D3): unset/null Drop1-2 and DropScoreOption, 99 sentinels on Drop3-5 and Drop6-10 versus at most 15 scored rounds; hence Score == RawScore == sum of round NormalisedScore cells minus the penalty for every pilot, and the F3K-only dropped-score rescue chain (THE LADDER rung 3) is vacuous. Effective ladder: Score DESC, RawScore DESC, then share rank.",
            "Round 6 is ladder D (decision D4): 8 of 14 rows use the landing slot and 4 of those also the deduction slot; both columns hold real ladder rungs 6 and 7 stored as minutes-and-seconds, not landing or deduction evidence. No landing scheme exists in this comp's schema (no Dur family row; empty landingSchemes), and the pipeline never reads Landing or FlightScoreDeduction.",
            "Round 8 group 3 holds one all-zero row for pilot 120 with Updated='False' (an unscored placeholder); it is the comp's only zero and counts as a zero cell in the rollup.",
            f"Round-winner tie census: {tied_winner_groups} of 45 groups carry tied winners at 1000.0, yet every final Score is distinct, so no '=n' marks appear below.",
            "Intra-tie emission order (pilotNo ASC) is insignificant - identical displayed rank; HiddenRanking within ties is implementation-defined in GliderScore. Percent is display-only and deliberately not recorded.",
            "A mismatch against this oracle needs source-level triage before it can indict the Soarscore engine. If an Overall Results transcript for this comp surfaces, upgrade this oracle to gs-report-transcript.",
            "GS 02 complete-result oracle: Scope: 15 drawn rounds (210 rows); included-in-standings R1-R15. All 14 entrants fly every round; no retirements.",
        ],
        "totals": [{"pilotNo": p, "total": float(totals[p]["score"])} for p in members],
        "preDropTotals": [{"pilotNo": p, "total": float(totals[p]["pre_drop"])} for p in members],
        "penalties": [{"pilotNo": p, "deduction": int(totals[p]["deduction"])} for p in members],
        "discards": [{"pilotNo": p, "unit": "round", "droppedRounds": [], "droppedValues": []}
                     for p in members],
        "fieldAvailability": [
            {"field": "total", "status": "available",
             "reason": f"asserted per pilot; evidence: {EVIDENCE}"},
            {"field": "preDropTotal", "status": "available",
             "reason": f"asserted per pilot (sum of the persisted round cells, before the penalty); evidence: {EVIDENCE}"},
            {"field": "penaltyDeduction", "status": "available",
             "reason": "asserted per pilot, explicit zero where none; evidence: scores-raw Penalty is 300 on exactly one row (round 5 group 2, pilot 80) and 0 on every other row; GS subtracts the per-pilot total after summing the round cells"},
            {"field": "discards", "status": "available",
             "reason": "asserted per ranked pilot (unit + round identities + values); evidence: proven empty: unset/null Drop1-2 and DropScoreOption with 99 sentinels on Drop3-5/Drop6-10 versus at most 15 scored rounds"},
            {"field": "places", "status": "available",
             "reason": f"asserted per pilot via rank strings incl '=n' tie membership; evidence: {EVIDENCE}"},
            {"field": "population", "status": "available",
             "reason": f"asserted bidirectionally (extra/missing ranked competitor fails; every registered pilot is ranked); evidence: {EVIDENCE}"},
        ],
        "ranks": displayed,
    }
    ORACLE.write_text(json.dumps(doc, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")

    def fmt(p):
        t = totals[p]
        return f"P{p:<3} {names[p]:<18} Score {t['score']:>8}"

    print(f"ladder.py: OK - wrote {ORACLE.name}")
    print(f"pilots ranked: {len(displayed)}; top 3:")
    for d in displayed[:3]:
        print(f"  rank {d['rank']:>3}: {fmt(d['pilotNo'])}")
    print(f"  pilot 80 (penalty 300): {fmt(80)}")
    print(f"tied-winner groups: {tied_winner_groups} of 45; drop-firing: none")


if __name__ == "__main__":
    sys.exit(main())
