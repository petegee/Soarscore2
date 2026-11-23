#!/usr/bin/env python3
"""Proxy for GliderScore's Overall Results report, and the oracle generator.

A Python (stdlib only) transpilation of the report code in GliderScore's
Rpt_Results_Overall_MOD / Rpt_Results_Calculations_MOD. It reads a fixture's
persisted cells and settings and prints the same Overall Results CSV
GliderScore saves; the oracle (expected-result.json) is written from the
internal results, never by parsing that CSV.

Usage:
    python3 gs_report.py <slug-or-fixture-dir>                 # CSV to stdout
    python3 gs_report.py <slug-or-fixture-dir> --check         # CSV vs the held transcript
    python3 gs_report.py <slug-or-fixture-dir> --write         # expected-result.json (+ teams when it exists; --teams creates it)
    python3 gs_report.py <slug-or-fixture-dir> --write --check-only
        (rebuilds the oracle in memory and fails if the committed file differs)
    python3 gs_report.py <slug-or-fixture-dir> --sync-settings [COMPS_JSON]
        (copies the Comps row's scoring knobs and report shape into competition.json)
    python3 gs_report.py <fixture-dir> --init-from-extract COMP_NO ORACLE_SPEC_JSON
        (writes the four input files from <fixture-dir>/extract/ for a comp not yet curated)

Inputs (all in the fixture directory): competition.json (settings, report
shape, oracle metadata), entries.json, scores-raw.json, expected-scores.json.
"""

import argparse
import hashlib
import json
import math
import sys
from decimal import ROUND_HALF_UP, Decimal
from pathlib import Path

CORPUS_DIR = Path(__file__).resolve().parent.parent
KEY_FORMAT = "{TaskNo}/{RoundNo}/{GroupNo}/{ReFlightNo}/{PilotNo}"
UNDROPPABLE_ZERO = 0.00001
BOM = "﻿"
CRLF = "\r\n"

TASK_NAMES = {1: "Dur", 2: "Dis", 3: "Spd", 4: "F5B", 5: "F3K", 6: "F5K"}

# Create_dtF3KTaskList: task code -> Abbr, as printed in the round headings.
F3K_ABBR = {
    "A(1)": "L1 5max in 10m", "A(2)": "L1 5max in 7m",
    "B(1)": "L2 4max in 10m", "B(2)": "L2 3max in 7m",
    "C(1)": "AllUp 3:00*3", "C(2)": "AllUp 3:00*4", "C(3)": "AllUp 3:00*5",
    "D": "Ladder  (Not FAI)", "D(1)": "2 flights 5max",
    "E": "Poker - 5 in 10m (Not FAI)", "E(1)": "Poker 3 in 10m", "E(2)": "Poker 3 in 15m",
    "F": "Best3 3:00max", "G": "Best5 2:00max", "H": "1, 2, 3, 4", "I": "Best3 3:20max",
    "J": "L3 3:00max", "K": "Big Ladder", "L": "1 flight 9:59max", "L(1)": "1 flight 6:59max",
    "M": "Huge Ladder", "N": "Best Flight",
    "U10": "User task 10m (Not FAI)", "U15": "User task 15m (Not FAI)", "X": "NoTaskSet",
}

EVIDENCE_PROXY = (
    "gs_report.py, a proxy of GliderScore's Overall Results report, run over the persisted "
    "cells and settings; no real GS report is held for this comp"
)


class ProxyError(Exception):
    """An input the transpiled report cannot interpret; stop and report."""


# --------------------------------------------------------------------------
# Number formatting and rounding
# --------------------------------------------------------------------------


def round_number(nbr, decs):
    """Port of RoundNumber: Int(Nbr+k)/scale; any other Decs yields 0."""
    if decs == 0:
        return float(math.floor(nbr + 0.5))
    if decs == 1:
        return math.floor((nbr + 0.05) * 10) / 10
    if decs == 2:
        return math.floor((nbr + 0.005) * 100) / 100
    if decs == 3:
        return math.floor((nbr + 0.0005) * 1000) / 1000
    return 0.0


def vb_double_str(value):
    """Double.ToString() as the report prints it: 15 significant digits."""
    if value == 0:
        return "0"
    return ("%.15g" % value).replace("e", "E")


def percent_str(value):
    """CDbl(x).ToString("0.00"): half away from zero on the 15-digit value."""
    exact = Decimal(vb_double_str(value))
    return str(exact.quantize(Decimal("0.01"), rounding=ROUND_HALF_UP))


# --------------------------------------------------------------------------
# Loading
# --------------------------------------------------------------------------


def resolve_fixture(arg):
    path = Path(arg)
    if path.is_dir():
        return path.resolve()
    candidate = CORPUS_DIR / arg
    if candidate.is_dir():
        return candidate
    raise ProxyError(f"no such fixture: {arg}")


def _load_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def _required(mapping, key, where):
    value = mapping.get(key)
    if value is None:
        raise ProxyError(
            f"{where}.{key} is unset. GliderScore reads this as a stored value; a null here "
            "is an extraction artefact (a misread null bitmap), never a GS value. "
            "Record the real setting in competition.json."
        )
    return value


def load_inputs(fixture_dir):
    """Build the plain-dict inputs the report computation consumes."""
    fixture_dir = Path(fixture_dir)
    competition = _load_json(fixture_dir / "competition.json")
    entries = _load_json(fixture_dir / "entries.json")
    raw_rows = _load_json(fixture_dir / "scores-raw.json")["rows"]
    cells = _load_json(fixture_dir / "expected-scores.json")["scores"]

    scores = []
    for row in raw_rows:
        key = KEY_FORMAT.format(**row)
        if key not in cells:
            raise ProxyError(f"scores-raw row {key} has no expected-scores cell")
        scores.append({
            "TaskNo": row["TaskNo"],
            "RoundNo": row["RoundNo"],
            "OriginalRoundNo": row["OriginalRoundNo"],
            "PilotNo": row["PilotNo"],
            "Penalty": row.get("Penalty") or 0,
            "Updated": str(row.get("Updated")) == "True",
            "F5JMotorReStarted": bool(row.get("F5JMotorReStarted")),
            "RawScore": cells[key]["RawScore"],
            "NormalisedScore": cells[key]["NormalisedScore"],
        })

    pilots = {}
    people = {p["PilotNo"]: p for p in entries["pilots"]["rows"]}
    for member in entries["compPilots"]["rows"]:
        person = people.get(member["PilotNo"], {})
        pilots[member["PilotNo"]] = {
            "FirstName": person.get("FirstName") or "",
            "LastName": person.get("LastName") or "",
            "Country": person.get("Country"),
            "Club": person.get("Club"),
            "Team": member.get("Team") or 0,
            "StartNo": member.get("StartNo") or 0,
            "PilotClass": member.get("PilotClass"),
        }

    scoring = competition["scoring"]
    drops = [_required(scoring, f"Drop{n}AtRound", "scoring") for n in range(1, 6)]
    if competition["identity"]["GSCompClass"] == "F3Q":
        drops += [int(x) for x in scoring["F3QDrop6to10"].split(",")]
    oracle = competition.get("oracle") or {}
    window = oracle.get("scoredWindow") or {}
    dur = (competition.get("familyRows") or {}).get("Dur") or {}
    f3k_rows = ((competition.get("scheduleTables") or {}).get("F3KTaskByRound") or {}).get("rows") or []

    return {
        "identity": competition["identity"],
        "decimals": _required(scoring, "GroupScoreDecimals", "scoring"),
        "drop_score_option": _required(scoring, "DropScoreOption", "scoring"),
        "drops": drops,
        "shape": competition.get("gsReport") or {},
        "first_round": 1,
        "last_round": max(r["OriginalRoundNo"] for r in scores),
        "oracle_window": {"firstRound": window.get("firstRound", 1), "lastRound": window.get("lastRound")},
        "restart_option": dur.get("F5JMotorRestartOption") or 0,
        "f3k_task_by_round": {r["RoundNo"]: r["Task"] for r in f3k_rows},
        "pilots": pilots,
        "scores": scores,
        "oracle": oracle,
        "nbr_for_team_score": (competition.get("triage") or {}).get("NbrForTeamScore"),
    }


# --------------------------------------------------------------------------
# The report
# --------------------------------------------------------------------------


def rounds_flown_for_task(scores, task, first, last):
    """GetRoundsFlownForTask (range overload): distinct RoundNo with RawScore > 0."""
    return len({
        r["RoundNo"] for r in scores
        if r["TaskNo"] == task and first <= r["RoundNo"] <= last and r["RawScore"] > 0
    })


def last_updated_round(scores, task):
    """GetRoundsFlownForTask / GetMaxOfRoundsFlown: highest RoundNo flagged Updated, else none."""
    rounds = [r["RoundNo"] for r in scores if r["TaskNo"] == task and r["Updated"]]
    return max(rounds) if rounds else None


def collapse_to_best_cells(scores, pilots, first, last, restart_option, comp_class):
    """dtCompResults_Create de-duplication: highest NormalisedScore per pilot, original round and task.

    F5J with restart option 1 keeps a motor-restart zero as the undroppable
    marker instead of any re-flight."""
    undroppable = comp_class == "F5J" and restart_option == 1
    best = {}
    for r in scores:
        if r["PilotNo"] not in pilots or not first <= r["OriginalRoundNo"] <= last or r["OriginalRoundNo"] <= 0:
            continue
        value = 99999 if undroppable and r["F5JMotorReStarted"] else r["NormalisedScore"]
        key = (r["PilotNo"], r["OriginalRoundNo"], r["TaskNo"])
        if key not in best or value > best[key]:
            best[key] = value
    return {k: (UNDROPPABLE_ZERO if v == 99999 else v) for k, v in best.items()}


def make_task_drop_negative(cells, rnd, task):
    """MakeTaskDropScoreNegative."""
    value = cells[(rnd, task)]
    if value == 0:
        value = UNDROPPABLE_ZERO
    cells[(rnd, task)] = -value


def make_round_drop_negative(cells, rnd, tasks):
    """MakeRoundDropScoreNegative: a zero cell becomes -0.00001 so the report can star it."""
    for task in tasks:
        value = cells.get((rnd, task))
        if value is None or value == 0:
            cells[(rnd, task)] = -UNDROPPABLE_ZERO
        else:
            cells[(rnd, task)] = -value


def apply_drop_by_task(row, ctx):
    """dtCompResults_ApplyDropScores + dtCompResults_UpdateScores_DropTasks (DropScoreOption 0)."""
    cells = row["cells"]
    final = row["score"]
    f3k_drops = [0.0] * 5
    for task in ctx["tasks"]:
        task_last = last_updated_round(ctx["all_scores"], task)
        table = []
        for rnd in range(ctx["first"], ctx["last"] + 1):
            if task_last is None or rnd > task_last:
                continue
            value = cells.setdefault((rnd, task), 0)
            if ctx["comp_class"] == "F5J" and value == UNDROPPABLE_ZERO:
                continue
            table.append((value, rnd))
        table.sort(key=lambda t: (t[0], -t[1]))
        flown = rounds_flown_for_task(ctx["all_scores"], task, ctx["first"], ctx["last"])
        thresholds = ctx["drops"][:5] if task == 5 else ctx["drops"][:2]
        for index, threshold in enumerate(thresholds):
            if flown < threshold:
                continue
            if index >= len(table):
                raise ProxyError(f"drop {index + 1} for task {task} needs {index + 1} scores, found {len(table)}")
            value, rnd = table[index]
            final -= value
            make_task_drop_negative(cells, rnd, task)
            row["discards"].append((rnd, task, value))
            if task == 5:
                f3k_drops[index] = value
    row["score"] = final
    row["f3k_drops"] = f3k_drops


def apply_drop_by_round(row, ctx):
    """dtCompResults_ApplyDropScores + dtCompResults_UpdateScores_DropRounds (DropScoreOption 1)."""
    cells = row["cells"]
    round_scores = {rnd: 0 for rnd in range(ctx["first"], ctx["last"] + 1)}
    for task in ctx["tasks"]:
        task_last = last_updated_round(ctx["all_scores"], task)
        for rnd in round_scores:
            if task_last is None or rnd > task_last:
                continue
            round_scores[rnd] += cells.setdefault((rnd, task), 0)
    ordered = sorted(round_scores.items(), key=lambda t: (t[1], -t[0]))
    rounds_flown = ctx["last"] - ctx["first"] + 1
    final = row["score"]
    for index, threshold in enumerate(ctx["drops"]):
        if rounds_flown < threshold:
            continue
        rnd, value = ordered[index]
        final -= value
        make_round_drop_negative(cells, rnd, ctx["tasks"])
        for task in ctx["tasks"]:
            row["discards"].append((rnd, task, value))
    row["score"] = final


def build_rows(inputs):
    """dtCompResults_Create: one row per pilot with cells, penalties and totals, then the drops."""
    first, last = inputs["first_round"], inputs["last_round"]
    comp_class = inputs["identity"]["GSCompClass"]
    all_scores = inputs["scores"]
    pilots = inputs["pilots"]
    best = collapse_to_best_cells(all_scores, pilots, first, last, inputs["restart_option"], comp_class)
    tasks = sorted({task for (_, _, task) in best})
    present = sorted({p for (p, _, _) in best})

    penalty_by_pilot = {}
    for r in all_scores:
        if first <= r["OriginalRoundNo"] <= last:
            penalty_by_pilot[r["PilotNo"]] = penalty_by_pilot.get(r["PilotNo"], 0) + r["Penalty"]
    total_penalties = abs(sum(r["Penalty"] for r in all_scores if first <= r["RoundNo"] <= last))

    rows = []
    for pilot_no in present:
        cells = {}
        score = 0
        for task in tasks:
            max_round = last_updated_round(all_scores, task)
            top = min(-1 if max_round is None else max_round, last)
            for rnd in range(first, top + 1):
                value = best.get((pilot_no, rnd, task))
                if value is None:
                    cells[(rnd, task)] = 0
                else:
                    cells[(rnd, task)] = value
                    score += value
        penalty = penalty_by_pilot.get(pilot_no, 0)
        raw = score - abs(penalty)
        rows.append({
            "pilot": pilot_no,
            "cells": cells,
            "pre_drop": score,
            "penalty": penalty,
            "raw": raw,
            "score": max(raw, 0),
            "discards": [],
            "f3k_drops": [0.0] * 5,
        })

    drops = inputs["drops"]
    ctx = {
        "tasks": tasks, "first": first, "last": last, "drops": drops,
        "all_scores": all_scores, "comp_class": comp_class,
    }
    if any(d < 99 for d in drops[:5]):
        apply = apply_drop_by_task if inputs["drop_score_option"] == 0 else apply_drop_by_round
        for row in rows:
            apply(row, ctx)
    return rows, tasks, total_penalties


def fill_rank_and_percent(rows, decimals, is_f3k):
    """dtCompResults_FillPilotRankAndPcnt: re-round, rank with '=n' ties, percent, F3K tie separation."""
    for row in rows:
        row["score"] = round_number(row["score"], decimals)
        row["raw"] = round_number(row["raw"], decimals)
    view = sorted(rows, key=lambda r: (-r["score"], -r["raw"]))
    high_score = round_number(view[0]["score"], decimals)
    ranking = 1
    last_score = 0
    for index, row in enumerate(view):
        this_score = round_number(row["score"], decimals)
        if this_score != last_score:
            last_score = this_score
            ranking = index + 1
            row["rank"] = str(ranking)
            row["hidden"] = ranking
        elif index > 0:
            view[index - 1]["rank"] = f"={ranking}"
            row["rank"] = f"={ranking}"
            row["hidden"] = index + 1
        else:
            row["rank"] = "1"
            row["hidden"] = 1
        row["percent"] = 0 if high_score == 0 else 100 * row["score"] / high_score
    if is_f3k:
        separate_f3k_ties(rows, view)
    return view


def separate_f3k_ties(rows, view):
    """The F3K block of dtCompResults_FillPilotRankAndPcnt: the highest dropper breaks a tie."""
    index = 0
    while index < len(view):
        if view[index]["rank"].startswith("="):
            txt_rank = view[index]["rank"][1:]
            group = [r for r in rows if r["rank"] == "=" + txt_rank]
            index += len(group)
            _separate_tied_group(group, int(txt_rank))
        index += 1


def _separate_tied_group(group, rank):
    pending = [
        {"row": r, "score": r["score"], "drops": sorted(r["f3k_drops"], reverse=True)}
        for r in group
    ]
    while pending:
        if len(pending) == 1:
            _assign(pending.pop()["row"], str(rank), rank)
            return
        contenders = pending
        for step in range(5):
            for c in contenders:
                c["plus"] = (c["score"] if step == 0 else c["plus"]) + c["drops"][step]
            ordered = sorted(contenders, key=lambda c: -c["plus"])
            if ordered[0]["plus"] != ordered[1]["plus"]:
                winner = ordered[0]
                _assign(winner["row"], str(rank), rank)
                pending.remove(winner)
                rank += 1
                break
            contenders = [c for c in ordered if c["plus"] == ordered[0]["plus"]]
        else:
            for c in contenders:
                _assign(c["row"], f"={rank}", rank)
                pending.remove(c)
            rank += len(contenders)


def _assign(row, rank_text, hidden):
    row["rank"] = rank_text
    row["hidden"] = hidden


def run_report(inputs):
    """The whole report: rows in print order plus the report-level facts."""
    rows, tasks, total_penalties = build_rows(inputs)
    is_f3k = 5 in tasks and bool(inputs["f3k_task_by_round"])
    view = fill_rank_and_percent(rows, inputs["decimals"], is_f3k)
    printed = sorted(view, key=lambda r: (r["hidden"], -r["raw"], -r["score"]))
    return {"rows": printed, "tasks": tasks, "total_penalties": total_penalties, "is_f3k": is_f3k}


# --------------------------------------------------------------------------
# CSV
# --------------------------------------------------------------------------


def _blank_to_space(value):
    return " " if value is None or str(value).strip() in ("", "?") else str(value)


def _gs_date(text):
    year, month, day = text[:10].split("-")
    return f"{int(month)}/{int(day)}/{int(year)}"


def render_csv(inputs, report):
    """SaveReportGetRptHeading / SaveReportGetColHeadings / SaveReportGetData, as the file is written."""
    identity = inputs["identity"]
    shape = inputs["shape"]
    first, last = inputs["first_round"], inputs["last_round"]
    tasks = report["tasks"]
    show_team = bool(shape.get("UseTeams"))
    show_pilot = bool(shape.get("UsePilotNumbering"))
    show_class = bool(shape.get("UseClasses"))
    penalised = report["total_penalties"] > 0

    heading = (
        f"{identity['CompName']} - Overall Results  "
        f"[{identity.get('CompVenue') or ''} {_gs_date(identity['CompDate'])}]{CRLF}"
        f"< Scores - Original >{CRLF}"
        f"www.GliderScore.com{CRLF}"
    )

    columns = ["Rank", "Name", "Ctry", "Club"]
    if show_team:
        columns.append("Team")
    if show_pilot:
        columns.append("Pilot")
    if show_class:
        columns.append("Class")
    columns += ["Score", "Pcnt", "Raw Score"]
    col_line = "".join(c + "," for c in columns)
    for rnd in range(first, last + 1):
        if report["is_f3k"]:
            abbr = F3K_ABBR[inputs["f3k_task_by_round"][rnd]]
            col_line += f'"Rnd{rnd} {abbr}",'
        elif len(tasks) == 1:
            col_line += f"Rnd{rnd},"
        else:
            for task in tasks:
                col_line += f"Rnd{rnd} {TASK_NAMES[task]},"
    if penalised:
        col_line += "Penalty" + CRLF

    data = ""
    for row in report["rows"]:
        pilot = inputs["pilots"][row["pilot"]]
        name = f"{pilot['LastName'].upper()}, {pilot['FirstName']}"
        line = f'" {row["rank"]}","{name}",{_blank_to_space(pilot["Country"])},{_blank_to_space(pilot["Club"])},'
        if show_team:
            line += f"{pilot['Team']},"
        if show_pilot:
            line += f"{pilot['StartNo']},"
        if show_class:
            line += f"{_blank_to_space(pilot['PilotClass'])},"
        line += f"{vb_double_str(row['score'])},{percent_str(row['percent'])},{vb_double_str(row['raw'])},"
        for rnd in range(first, last + 1):
            for task in tasks:
                line += _cell_text(row["cells"].get((rnd, task))) + ","
        if penalised:
            line += str(row["penalty"])
        data += line + CRLF

    return BOM + heading + CRLF + col_line + CRLF + data + CRLF


def _cell_text(value):
    if value is None:
        return "0"
    if value == -UNDROPPABLE_ZERO:
        return "*0"
    if value == UNDROPPABLE_ZERO:
        return "Motor 0"
    if value < -UNDROPPABLE_ZERO:
        return "*" + vb_double_str(-value)
    return vb_double_str(value)


# --------------------------------------------------------------------------
# Oracle
# --------------------------------------------------------------------------


def _number(value):
    return float(Decimal(vb_double_str(value)))


def transcript_path(fixture_dir):
    return Path(fixture_dir) / "overall-results-transcript.csv"


def transcript_sha256(fixture_dir):
    return hashlib.sha256(transcript_path(fixture_dir).read_bytes()).hexdigest()


def build_oracle(inputs, report, fixture_dir):
    """expected-result.json from the internal results; source says whether a real report backs it."""
    rows = sorted(report["rows"], key=lambda r: r["pilot"])
    decimals = inputs["decimals"]
    oracle = inputs["oracle"]
    tasks = report["tasks"]
    multi_task = len(tasks) > 1
    any_drop = any(r["discards"] for r in report["rows"])
    unit = oracle.get("discardUnit") or ("task" if inputs["drop_score_option"] == 0 else "round")

    csv_text = render_csv(inputs, report)
    held = transcript_path(fixture_dir)
    if held.exists():
        if held.read_bytes() != csv_text.encode("utf-8"):
            raise ProxyError("the proxy report differs from the held transcript; fix the transpilation first")
        source = "gs-report-transcript"
        evidence = (
            "GS Overall Results report transcript overall-results-transcript.csv "
            f"(sha256 {transcript_sha256(fixture_dir)}), reproduced byte for byte by gs_report.py"
        )
    else:
        source = "proxy-gs-report"
        evidence = EVIDENCE_PROXY

    zero_only_multi_task_drops = multi_task and any_drop
    if zero_only_multi_task_drops and any(v != 0 for r in rows for _, _, v in r["discards"]):
        raise ProxyError(
            "a multi-task comp drops a non-zero cell; the oracle names dropped round numbers only, "
            "so it cannot say which task's cell it was"
        )
    if zero_only_multi_task_drops:
        discards_reason = (
            "asserted per ranked pilot as an empty set; evidence: " + evidence + ". GS drops only zero-valued "
            "cells here (the task of a dropped cell cannot be named in this oracle), so totals are unaffected"
        )
    else:
        discards_reason = "asserted per ranked pilot (unit + round identities + values); evidence: " + evidence
    discards_field = {"field": "discards", "status": "available", "reason": discards_reason}

    notes = [_settings_note(inputs, source)]
    if zero_only_multi_task_drops:
        dropped = sorted({(rnd, TASK_NAMES[task]) for r in rows for rnd, task, _ in r["discards"]})
        notes.append(
            "GS drops the lowest cell of each task once the task has enough rounds flown; here every dropped "
            f"cell is a zero ({', '.join(f'R{rnd} {name}' for rnd, name in dropped)}), so totals equal the "
            "undropped sums. The oracle cannot name the task of a dropped cell, so discards are held empty."
        )
    notes += list(oracle.get("notes") or [])
    document = {
        "source": source,
        "lifecycle": oracle["lifecycle"],
        "scoredWindow": {
            "firstRound": inputs["oracle_window"]["firstRound"],
            "lastRound": inputs["oracle_window"]["lastRound"] or inputs["last_round"],
        },
        "excludedRounds": list(oracle.get("excludedRounds") or []),
        "notes": notes,
        "totals": [{"pilotNo": r["pilot"], "total": _number(r["score"])} for r in rows],
        "preDropTotals": [
            {"pilotNo": r["pilot"], "total": _number(round_number(r["pre_drop"], decimals))} for r in rows
        ],
        "penalties": [{"pilotNo": r["pilot"], "deduction": abs(r["penalty"])} for r in rows],
    }
    document["discards"] = [
        {
            "pilotNo": r["pilot"],
            "unit": unit,
            "droppedRounds": [] if zero_only_multi_task_drops else [rnd for rnd, _, _ in sorted(r["discards"])],
            "droppedValues": [] if zero_only_multi_task_drops else [_number(v) for _, _, v in sorted(r["discards"])],
        }
        for r in rows
    ]
    document["fieldAvailability"] = [
        {"field": "total", "status": "available", "reason": f"asserted per pilot; evidence: {evidence}"},
        {"field": "preDropTotal", "status": "available",
         "reason": f"asserted per pilot (best-per-original-round cell sum before drops and penalties); evidence: {evidence}"},
        {"field": "penaltyDeduction", "status": "available",
         "reason": "asserted per pilot, explicit zero where none; evidence: scores-raw Penalty column summed per pilot (omission never means zero)"},
        discards_field,
        {"field": "places", "status": "available",
         "reason": f"asserted per pilot via rank strings incl '=n' tie membership; evidence: {evidence}"},
        {"field": "population", "status": "available",
         "reason": f"asserted bidirectionally (every pilot the report ranks is registered and ranked); evidence: {evidence}"},
    ]
    document["ranks"] = [{"pilotNo": r["pilot"], "rank": r["rank"]} for r in report["rows"]]
    return document


def _settings_note(inputs, source):
    drops = ", ".join(f"Drop{i + 1}AtRound={v}" for i, v in enumerate(inputs["drops"][:5]))
    option = "by task" if inputs["drop_score_option"] == 0 else "by round"
    return (
        f"Generated by gs_report.py from the persisted cells. Settings used: DropScoreOption="
        f"{inputs['drop_score_option']} (drops {option}), {drops}, GroupScoreDecimals={inputs['decimals']}. "
        "Cells keep each pilot's highest normalised score per original round and task; "
        "Score = max(0, cells - |penalties|) minus the dropped cells, ranked Score DESC then Raw Score DESC."
        + (
            " No real GliderScore Overall Results report is held for this comp."
            if source == "proxy-gs-report"
            else ""
        )
    )


# --------------------------------------------------------------------------
# F3B team ladder (a separate output; not the GS Team Results report)
# --------------------------------------------------------------------------


def team_ladder(report, pilots, nbr_for_team_score, decimals):
    """GetTeamScores / Resolve_Team_Rank_If_Same_Scores as reconstructed for the F3B fixtures.

    Each team's best NbrForTeamScore individual Scores are summed; teams rank by
    team score, then the counted pilots' summed ranks, then their best rank."""
    if nbr_for_team_score != 3:
        return None
    team_of = {p: info["Team"] for p, info in pilots.items()}
    if not any(team_of.values()):
        return None

    def q(value):
        return Decimal(vb_double_str(value)).quantize(Decimal(1).scaleb(-decimals), rounding=ROUND_HALF_UP)

    by_pilot = {r["pilot"]: r for r in report["rows"]}
    rank_of = {p: int(r["rank"].lstrip("=")) for p, r in by_pilot.items()}
    members = sorted(by_pilot)
    teams = {}
    for p in members:
        if team_of.get(p):
            teams.setdefault(team_of[p], []).append(p)
    standings = []
    for team, team_pilots in teams.items():
        counted = sorted(team_pilots, key=lambda p: (-q(by_pilot[p]["score"]), p))[:3]
        standings.append({
            "team": team,
            "score": sum((q(by_pilot[p]["score"]) for p in counted), Decimal(0)),
            "counted": sorted(counted, key=lambda p: -q(by_pilot[p]["score"])),
            "sum_rank": sum(rank_of[p] for p in counted),
            "best_rank": min(rank_of[p] for p in counted),
        })
    standings.sort(key=lambda s: (-s["score"], s["sum_rank"], s["best_rank"], s["team"]))
    keys = [(s["score"], s["sum_rank"], s["best_rank"]) for s in standings]
    out = []
    i = 0
    while i < len(standings):
        j = i
        while j + 1 < len(standings) and keys[j + 1] == keys[i]:
            j += 1
        shown = f"={i + 1}" if j > i else str(i + 1)
        for pos in range(i, j + 1):
            s = standings[pos]
            out.append({"team": s["team"], "rank": shown, "teamScore": float(s["score"]),
                        "countedPilots": s["counted"]})
        i = j + 1
    return out


def build_teams_document(inputs, report, previous):
    standings = team_ladder(report, inputs["pilots"], inputs["nbr_for_team_score"], inputs["decimals"])
    if standings is None:
        return None
    return {
        "source": "reconstructed-gs-team-ladder",
        "keyFormat": "teamNumber",
        "notes": (previous or {}).get("notes") or ["pending"],
        "standings": standings,
    }


# --------------------------------------------------------------------------
# Settings from the extracted Comps row
# --------------------------------------------------------------------------

SCORING_KNOBS = (
    "GroupScoreOption", "GroupScoreDecimals", "RoundOrTruncate", "DropScoreOption",
    "Drop1AtRound", "Drop2AtRound", "Drop3AtRound", "Drop4AtRound", "Drop5AtRound",
    "F3QDrop6to10",
)
REPORT_SHAPE_KNOBS = ("UseTeams", "UsePilotNumbering", "UseClasses", "UseRegistration", "UseRegistrationIdx")


def sync_settings(fixture_dir, comps_json):
    """Copy the scoring knobs, report shape and CompDate of the comp's Comps row into competition.json.

    The row must come from an extraction that read the null bitmap correctly
    (extract.py without --plain); a null knob is refused rather than carried over."""
    fixture_dir = Path(fixture_dir)
    path = fixture_dir / "competition.json"
    competition = _load_json(path)
    comp_no = competition["identity"]["CompNo"]
    rows = [r for r in _load_json(comps_json)["rows"] if r["CompNo"] == comp_no]
    if len(rows) != 1:
        raise ProxyError(f"{comps_json} holds {len(rows)} Comps rows for CompNo {comp_no}")
    row = rows[0]
    missing = [k for k in SCORING_KNOBS + REPORT_SHAPE_KNOBS if row.get(k) is None]
    if missing:
        raise ProxyError(f"Comps row for CompNo {comp_no} has null {', '.join(missing)}; re-extract without --plain")
    for knob in SCORING_KNOBS:
        competition["scoring"][knob] = row[knob]
    competition["gsReport"] = {k: row[k] for k in REPORT_SHAPE_KNOBS}
    if row.get("CompDate"):
        competition["identity"]["CompDate"] = row["CompDate"]
    path.write_text(_dump(competition), encoding="utf-8")
    return competition


# --------------------------------------------------------------------------
# Proxy inputs from an extraction
# --------------------------------------------------------------------------


def _table_rows(extract_dir, table, comp_no):
    path = Path(extract_dir) / f"{table}.json"
    if not path.is_file():
        return []
    rows = _load_json(path)["rows"]
    return [r for r in rows if r.get("CompNo", comp_no) == comp_no]


def init_from_extract(fixture_dir, comp_no, oracle_spec):
    """Write the four input files the proxy reads from the fixture's extract/ tables.

    competition.json is the minimum the proxy needs (identity, settings, report
    shape, family and schedule rows it reads, oracle metadata); extend it by
    hand before the comp joins the replay corpus. Existing files are refused."""
    fixture_dir = Path(fixture_dir)
    extract_dir = fixture_dir / "extract"
    targets = [fixture_dir / n for n in ("competition.json", "entries.json", "scores-raw.json", "expected-scores.json")]
    existing = [t.name for t in targets if t.exists()]
    if existing:
        raise ProxyError(f"refusing to overwrite {', '.join(existing)}")
    comps = _table_rows(extract_dir, "Comps", comp_no)
    if len(comps) != 1:
        raise ProxyError(f"extract/Comps.json holds {len(comps)} rows for CompNo {comp_no}")
    comp = comps[0]
    scores = _table_rows(extract_dir, "Scores", comp_no)
    schema = _load_json(extract_dir / "Scores.json")["schema"]
    member_rows = _table_rows(extract_dir, "CompPilots", comp_no)
    member_nos = {r["PilotNo"] for r in member_rows}
    pilots = [
        {k: r.get(k) for k in ("PilotNo", "FirstName", "LastName", "Country", "Club")}
        for r in _table_rows(extract_dir, "Pilots", None) if r["PilotNo"] in member_nos
    ]
    cells = {
        KEY_FORMAT.format(**r): {"RawScore": r["RawScore"], "NormalisedScore": r["NormalisedScore"]}
        for r in scores
    }
    competition = {
        "identity": {
            "CompNo": comp_no, "CompName": comp["CompName"], "GSCompClass": comp["GSCompClass"],
            "CompDate": comp["CompDate"], "CompVenue": comp["CompVenue"],
        },
        "scoring": {"GSCompClass": comp["GSCompClass"]},
        "familyRows": {},
        "scheduleTables": {},
        "triage": {k: comp[k] for k in ("UseTeams", "UseTeamProtection", "NbrForTeamScore")},
    }
    for family in ("Dur",):
        rows = _table_rows(extract_dir, family, comp_no)
        if rows:
            competition["familyRows"][family] = rows[0]
    f3k_rows = _table_rows(extract_dir, "F3KTaskByRound", comp_no)
    if f3k_rows:
        competition["scheduleTables"]["F3KTaskByRound"] = {"rows": f3k_rows}
    competition["oracle"] = oracle_spec
    documents = {
        "competition.json": competition,
        "entries.json": {"compPilots": {"rows": member_rows}, "pilots": {"rows": pilots}},
        "scores-raw.json": {
            "schema": {k: v for k, v in schema.items() if k not in ("RawScore", "NormalisedScore")},
            "rows": [{k: v for k, v in r.items() if k not in ("RawScore", "NormalisedScore")} for r in scores],
        },
        "expected-scores.json": {
            "keyFormat": KEY_FORMAT,
            "valuesAsPersisted": "RawScore/NormalisedScore exactly as stored by GliderScore; nothing recomputed or repaired.",
            "scores": cells,
        },
    }
    for name, document in documents.items():
        (fixture_dir / name).write_text(_dump(document), encoding="utf-8")
    sync_settings(fixture_dir, extract_dir / "Comps.json")


# --------------------------------------------------------------------------
# CLI
# --------------------------------------------------------------------------


def _dump(document):
    return json.dumps(document, indent=2, ensure_ascii=False) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("fixture")
    parser.add_argument("--check", action="store_true", help="compare the CSV with overall-results-transcript.csv")
    parser.add_argument("--write", action="store_true", help="write expected-result.json (and expected-teams.json)")
    parser.add_argument("--check-only", action="store_true", help="with --write: fail if the committed files differ")
    parser.add_argument("--teams", action="store_true", help="with --write: also build expected-teams.json when none exists yet")
    parser.add_argument(
        "--init-from-extract", nargs=2, metavar=("COMP_NO", "ORACLE_SPEC_JSON"),
        help="write competition/entries/scores-raw/expected-scores.json from <fixture>/extract/ "
             "(ORACLE_SPEC_JSON holds the oracle block: lifecycle, scoredWindow, excludedRounds, notes)",
    )
    parser.add_argument(
        "--sync-settings", nargs="?", const="", metavar="COMPS_JSON",
        help="copy settings from the Comps row (default: <fixture>/extract/Comps.json) into competition.json",
    )
    args = parser.parse_args(argv)

    try:
        fixture_dir = resolve_fixture(args.fixture)
        if args.init_from_extract is not None:
            comp_no, spec_path = args.init_from_extract
            init_from_extract(fixture_dir, int(comp_no), _load_json(spec_path))
            print(f"{fixture_dir.name}: proxy inputs written from extract/")
            return 0
        if args.sync_settings is not None:
            source = args.sync_settings or str(fixture_dir / "extract" / "Comps.json")
            sync_settings(fixture_dir, source)
            print(f"{fixture_dir.name}: settings synced from {source}")
            return 0
        inputs = load_inputs(fixture_dir)
        report = run_report(inputs)
        csv_text = render_csv(inputs, report)
        if args.check:
            held = transcript_path(fixture_dir)
            if not held.exists():
                raise ProxyError("no overall-results-transcript.csv to check against")
            if held.read_bytes() != csv_text.encode("utf-8"):
                sys.stderr.write("gs_report.py: proxy report differs from the held transcript\n")
                return 1
            print(f"{fixture_dir.name}: proxy report equals the held transcript")
            return 0
        if args.write:
            outputs = {"expected-result.json": _dump(build_oracle(inputs, report, fixture_dir))}
            teams_path = fixture_dir / "expected-teams.json"
            previous = _load_json(teams_path) if teams_path.exists() else None
            teams = build_teams_document(inputs, report, previous) if previous or args.teams else None
            if teams is not None:
                outputs["expected-teams.json"] = _dump(teams)
            for name, text in outputs.items():
                target = fixture_dir / name
                if args.check_only:
                    if not target.exists() or target.read_text(encoding="utf-8") != text:
                        sys.stderr.write(f"gs_report.py: {name} differs from the rebuilt output\n")
                        return 1
                else:
                    target.write_text(text, encoding="utf-8")
                    print(f"wrote {target}")
            return 0
        sys.stdout.buffer.write(csv_text.encode("utf-8"))
        return 0
    except ProxyError as exc:
        sys.stderr.write(f"gs_report.py: {exc}\n")
        return 2


if __name__ == "__main__":
    sys.exit(main())
