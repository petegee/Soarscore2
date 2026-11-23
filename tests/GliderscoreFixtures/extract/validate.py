#!/usr/bin/env python3
"""Validate a curated GliderScore fixture directory against the WI-2 schema v1 rules.

Usage:
    python3 validate.py <fixture-dir> [--registry PATH]
    python3 validate.py --self-test

See README.md (same directory) for the enforced rules and the registry contract.
"""

import argparse
import contextlib
import io
import json
import re
import shutil
import sys
import tempfile
from decimal import Decimal
from pathlib import Path

REQUIRED_FILES = [
    "provenance.json",
    "competition.json",
    "entries.json",
    "scores-raw.json",
    "expected-scores.json",
]
# Final-ranking oracle: absent while a fixture is at the scores stage of the
# pipeline AND its provenance declares the deferral; otherwise required.
ORACLE_FILE = "expected-result.json"
DEFERRAL_FLAG = "expectedResultDeferred"
CANONICAL_KEY_FORMAT = "{TaskNo}/{RoundNo}/{GroupNo}/{ReFlightNo}/{PilotNo}"
SERIES_OFF = {"", "0"}
PRELIM_OFF = {-1, 0}
JUSTIFIABLE_CONCEPTS = {"series"}


def fail(errors, message):
    errors.append(message)


def load_json(fixture_dir, name, errors):
    path = fixture_dir / name
    if not path.is_file():
        fail(errors, f"missing file: {name}")
        return None
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (json.JSONDecodeError, UnicodeDecodeError) as exc:
        fail(errors, f"{name} is not valid JSON: {exc}")
        return None


def load_optional_json(fixture_dir, name, errors):
    if not (fixture_dir / name).is_file():
        return None
    return load_json(fixture_dir, name, errors)


def member_pilot_nos(entries, errors):
    comp_pilots = entries.get("compPilots") or {}
    rows = comp_pilots.get("rows") or []
    nos = set()
    for row in rows:
        pilot_no = row.get("PilotNo")
        if pilot_no is None:
            fail(errors, "entries.json compPilots row without PilotNo")
            continue
        nos.add(pilot_no)
    return nos


def check_rule_1(scores_raw, entries, errors):
    members = member_pilot_nos(entries, errors)
    for i, row in enumerate(scores_raw.get("rows") or []):
        pilot_no = row.get("PilotNo")
        if pilot_no not in members:
            fail(errors, f"rule 1: scores-raw row {i} PilotNo {pilot_no!r} not among entries members")
        for column in ("TaskNo", "RoundNo", "GroupNo", "SeqNo"):
            if row.get(column) is None:
                fail(errors, f"rule 1: scores-raw row {i} has null {column}")


def check_rule_2(competition, scores_raw, errors):
    family_rows = competition.get("familyRows") or {}
    dur = family_rows.get("Dur")
    if not isinstance(dur, dict):
        return
    scheme_no = dur.get("durLndg")
    schemes = {
        scheme.get("LndgNo"): {p.get("Distance") for p in (scheme.get("points") or [])}
        for scheme in competition.get("lookups", {}).get("landingSchemes", [])
    }
    if scheme_no not in schemes:
        fail(errors, f"rule 2: referenced landing scheme LndgNo={scheme_no!r} absent from competition.json")
        return
    distances = schemes[scheme_no]
    for i, row in enumerate(scores_raw.get("rows") or []):
        landing = row.get("Landing")
        if landing is None or landing == 0:
            continue
        if landing not in distances:
            fail(
                errors,
                f"rule 2: scores-raw row {i} Landing={landing!r} is off-table for scheme "
                f"LndgNo={scheme_no} (would silently score 0 in GliderScore)",
            )


def check_rule_3(competition, errors, warnings):
    scoring = competition.get("scoring") or {}
    decs = scoring.get("GroupScoreDecimals")
    rot = scoring.get("RoundOrTruncate")
    for field, value, allowed in (
        ("GroupScoreDecimals", decs, (0, 1, 2, 3)),
        ("RoundOrTruncate", rot, (0, 1)),
    ):
        if value is None:
            # An unset value is recorded and warned about; coercing it to a
            # default would falsify curation.
            warnings.append(
                f"rule 3 note: {field} unset (null) \u2014 recorded faithfully; "
                f"the out-of-range guard concerns actual values only"
            )
        elif value not in allowed:
            fail(
                errors,
                f"rule 3: {field}={value!r} outside {set(allowed)} (GS zeroes/stales scores)",
            )


def check_rule_4(competition, entries, scores_raw, errors):
    expected = (competition.get("identity") or {}).get("CompNo")
    found = {expected}
    label = {"competition.json identity"}
    for row in (entries.get("compPilots") or {}).get("rows") or []:
        found.add(row.get("CompNo"))
        label.add("entries.json compPilots")
    for row in scores_raw.get("rows") or []:
        found.add(row.get("CompNo"))
        label.add("scores-raw.json")
    if len(found) != 1 or expected is None:
        detail = ", ".join(f"{v!r}" for v in sorted(found, key=lambda v: (v is None, v)))
        fail(errors, f"rule 4: more than one CompNo across fixture ({detail}; sections seen: {sorted(label)})")


def gap_flags(competition):
    triage = competition.get("triage") or {}
    flags = []
    series = triage.get("CompSeriesNo")
    if isinstance(series, str) and series.strip() not in SERIES_OFF:
        flags.append(("series", f"CompSeriesNo={series!r} (comp-series concept gap)"))
    elif isinstance(series, int) and series not in PRELIM_OFF:
        flags.append(("series", f"CompSeriesNo={series!r} (comp-series concept gap)"))
    prelim = triage.get("PrelimCompNo")
    if prelim not in (None,) and prelim not in PRELIM_OFF:
        flags.append(("prelim", f"PrelimCompNo={prelim!r} (preliminary/fly-off concept gap)"))
    merged = triage.get("MergedComps")
    if isinstance(merged, str) and merged.strip():
        flags.append(("merged", f"MergedComps={merged!r} (merged-comp concept gap)"))
    return flags


def justification_problem(concept, competition):
    just = (competition.get("triage") or {}).get("triageJustification")
    entry = just.get(concept) if isinstance(just, dict) else None
    if not isinstance(entry, dict):
        return f"missing triageJustification.{concept}"
    evidence = entry.get("evidence")
    if not isinstance(evidence, str) or not evidence.strip():
        return f"triageJustification.{concept}.evidence must be a non-empty string"
    count = entry.get("deadLinkCount")
    if isinstance(count, bool) or not isinstance(count, int):
        return "triageJustification.series.deadLinkCount must be an integer"
    if count != 0:
        return (
            f"triageJustification.series.deadLinkCount={count!r} is non-zero "
            f"(a live series link plausibly alters the oracle)"
        )
    return None


def registry_skips(registry_path, slug, errors):
    try:
        document = json.loads(registry_path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError, UnicodeDecodeError) as exc:
        fail(errors, f"registry unreadable: {registry_path} ({exc})")
        return False
    entries = document.get("entries") if isinstance(document, dict) else None
    return any(
        isinstance(entry, dict) and entry.get("slug") == slug and entry.get("status") == "skipped"
        for entry in entries or []
    )


def check_rule_5(competition, slug, registry_path, warnings, errors):
    flags = gap_flags(competition)
    if not flags:
        return
    open_flags = []
    for concept, label in flags:
        if concept not in JUSTIFIABLE_CONCEPTS:
            open_flags.append(label)
            continue
        problem = justification_problem(concept, competition)
        if problem is None:
            continue
        open_flags.append(f"{label}; justification unsound ({problem})")
    if not open_flags:
        return
    reason = "; ".join(open_flags)
    if registry_path is None:
        warnings.append(
            f"rule 5 WARNING: {slug} trips a concept-gap flag ({reason}); "
            f"it MUST have status 'skipped' in tests/GliderscoreFixtures/corpus-registry.json before activation "
            f"(only a series flag can be excused by a sound competition.json triageJustification)"
        )
        return
    if not registry_skips(registry_path, slug, errors):
        fail(errors, f"rule 5: {slug} trips a concept-gap flag ({reason}) but is not skipped in {registry_path}")


def _as_int(value):
    try:
        return int(str(value).strip())
    except (TypeError, ValueError):
        return None


def check_team_expectations(competition, entries, fixture_dir, errors):
    """Rule 5's team framing (grow-corpus-team-parity-fixtures.md Move 3).

    Team scoring is not a concept gap — teams-mvp landed it — so UseTeams=true
    no longer forces skip-listing nor a no-effect triageJustification. What a
    team-bearing fixture must carry instead is its DECLARED TEAM-GRAIN
    EXPECTATION, mirroring the harness (Comparator.TeamGrainOverlap and the
    ladder grain's guard, teams-mvp.md decision 8):

    - UseTeams=true with populated CompPilots.Team (any Team > 0) and
      NbrForTeamScore == 3: expected-teams.json must exist (the GS team-ladder
      oracle the harness guard throws without);
    - UseTeams=true with populated teams and any other NbrForTeamScore: a
      documentary T1 entry (grain "team") must exist in divergences.json —
      the MVP classification method is fixed at three and is never emulated,
      so the team grain will not run and the incomparability is pinned;
    - team knobs without populated teams stay unflagged (no team grain can
      run), as does UseTeams=false (GS computes no team scores either).
    """
    triage = competition.get("triage") or {}
    if triage.get("UseTeams") is not True:
        return
    populated = False
    for row in (entries.get("compPilots") or {}).get("rows") or []:
        team = _as_int(row.get("Team"))
        if team is not None and team > 0:
            populated = True
            break
    if not populated:
        return
    if _as_int(triage.get("NbrForTeamScore")) == 3:
        if not (fixture_dir / "expected-teams.json").is_file():
            fail(
                errors,
                f"rule 5: team-bearing overlap fixture (UseTeams=true, NbrForTeamScore=3, "
                f"populated CompPilots.Team) requires expected-teams.json \u2014 author the GS "
                f"team-ladder oracle (grow-corpus-team-parity-fixtures.md WI-1C); the harness "
                f"ladder grain throws without it",
            )
        return
    path = fixture_dir / "divergences.json"
    cited = False
    if path.is_file():
        try:
            ledger = json.loads(path.read_text(encoding="utf-8"))
        except (json.JSONDecodeError, UnicodeDecodeError) as exc:
            fail(errors, f"rule 5: divergences.json is not valid JSON: {exc}")
            return
        if not isinstance(ledger, list):
            fail(errors, "rule 5: divergences.json must hold a JSON array of ledger entries")
            return
        cited = any(
            isinstance(entry, dict)
            and entry.get("grain") == "team"
            and "T1" in str(entry.get("reason") or "")
            for entry in ledger
        )
    if not cited:
        fail(
            errors,
            f"rule 5: team-bearing fixture (UseTeams=true, populated CompPilots.Team, "
            f"NbrForTeamScore={triage.get('NbrForTeamScore')!r}) declares a classification "
            f"method the MVP never emulates \u2014 pin the incomparability with a documentary "
            f"T1 entry (grain \u201cteam\u201d) in divergences.json (teams-mvp.md decision 8); "
            f"the harness team grain does not run for it",
        )


def check_triage_matches_comps_row(competition, fixture_dir, errors):
    """The triage team switches equal the master's Comps row where one is committed."""
    path = fixture_dir / "extract" / "Comps.json"
    if not path.is_file():
        return
    try:
        rows = json.loads(path.read_text(encoding="utf-8")).get("rows") or []
    except (json.JSONDecodeError, UnicodeDecodeError, AttributeError) as exc:
        fail(errors, f"triage: extract/Comps.json is not readable: {exc}")
        return
    if not rows:
        fail(errors, "triage: extract/Comps.json has no rows")
        return
    triage = competition.get("triage") or {}
    for field in ("UseTeams", "UseTeamProtection", "NbrForTeamScore"):
        if triage.get(field) != rows[0].get(field):
            fail(
                errors,
                f"triage: {field}={triage.get(field)!r} differs from the master Comps row "
                f"({rows[0].get(field)!r}) in extract/Comps.json",
            )


def composite_key(row):
    return CANONICAL_KEY_FORMAT.format(
        TaskNo=row["TaskNo"], RoundNo=row["RoundNo"], GroupNo=row["GroupNo"],
        ReFlightNo=row["ReFlightNo"], PilotNo=row["PilotNo"],
    )


def check_integrity(expected_scores, scores_raw, entries, errors):
    declared = expected_scores.get("keyFormat")
    if declared != CANONICAL_KEY_FORMAT:
        fail(errors, f"integrity: unexpected keyFormat {declared!r}, expected {CANONICAL_KEY_FORMAT!r}")
        return
    raw_keys = {}
    for i, row in enumerate(scores_raw.get("rows") or []):
        try:
            raw_keys[composite_key(row)] = i
        except TypeError:
            fail(errors, f"integrity: scores-raw row {i} lacks composite-key components")
    score_map = expected_scores.get("scores") or {}
    expected_keys = set(score_map)
    missing = sorted(raw_keys.keys() - expected_keys)
    extra = sorted(expected_keys - raw_keys.keys())
    if missing:
        fail(errors, f"integrity: scores-raw rows without an expected-scores key: {missing}")
    if extra:
        fail(errors, f"integrity: expected-scores keys without a scores-raw row: {extra}")
    members = member_pilot_nos(entries, errors)
    for key in expected_keys:
        pilot_no = key.rsplit("/", 1)[-1]
        if pilot_no.isdigit() and int(pilot_no) not in members:
            fail(errors, f"integrity: expected-scores key {key} pilot not among entries members")
    duplicates = len(raw_keys) != len(scores_raw.get("rows") or [])
    if duplicates:
        fail(errors, "integrity: duplicate composite keys across scores-raw rows")

DURATION_TASK, DISTANCE_TASK, SPEED_TASK = 1, 2, 3
ORACLE_ALLOWANCE = Decimal("0.05")
# F3B.2.3 d: no landing bonus for a flight over 630 s; the raw check skips such flights.
DURATION_SKIP_OVER_SECONDS = 630


def cell_label(grain, task, round_no, group, re_flight, pilot):
    return (
        f"{grain} cell task {task} round {round_no} group {group} "
        f"re-flight {re_flight} pilot {pilot}"
    )


def decode_packed_time(packed):
    whole = int(packed)
    return whole // 100 * 60 + whole % 100


def a1_excused_cells(divergences):
    excused = set()
    for line in divergences or []:
        if not isinstance(line, dict) or line.get("grain") not in ("raw", "normalised"):
            continue
        if not str(line.get("reason", "")).startswith("A1:"):
            continue
        excused.add((
            line.get("grain"), line.get("task"), line.get("round"), line.get("group"),
            line.get("reFlight") or 0, line.get("pilotNo"),
        ))
    return excused


def row_cell(row, grain):
    return (grain, row["TaskNo"], row["RoundNo"], row["GroupNo"], row["ReFlightNo"], row["PilotNo"])


def duration_target_seconds(competition, round_no):
    rows = ((competition.get("scheduleTables") or {}).get("DurTargetTimeByRound") or {}).get("rows") or []
    for entry in rows:
        if entry.get("RoundNo") == round_no and entry.get("TargetTime") is not None:
            return entry["TargetTime"]
    return competition["familyRows"]["Dur"].get("durTargetTime")


def landing_points_by_distance(competition):
    scheme_no = competition["familyRows"]["Dur"].get("durLndg")
    for scheme in competition.get("lookups", {}).get("landingSchemes", []):
        if scheme.get("LndgNo") == scheme_no:
            return {p.get("Distance"): p.get("Points") for p in scheme.get("points") or []}
    return {}


def oracle_flags(competition, scores_raw, expected_scores, errors):
    """Return {cell: [message, ...]} for every cell the fixture's oracle cannot justify."""
    flags = {}

    def flag(cell, message):
        flags.setdefault(cell, []).append(message)

    rows = scores_raw.get("rows") or []
    dur = (competition.get("familyRows") or {}).get("Dur")
    if isinstance(dur, dict):
        for row in rows:
            if row.get("TaskNo") != DURATION_TASK or row.get("Time1Mins") is None:
                continue
            if int(row["Time1Mins"]) % 100 >= 60:
                flag(
                    row_cell(row, "raw"),
                    f"oracle check 1: {cell_label(*row_cell(row, 'raw'))} packed time "
                    f"{row['Time1Mins']:g} has {int(row['Time1Mins']) % 100} seconds (60 or more)",
                )

    if (competition.get("identity") or {}).get("GSCompClass") != "F3B" or not isinstance(dur, dict):
        return flags

    rate = dur.get("DurPointsPerSecond")
    if rate != 1.0:
        fail(errors, f"oracle check 2: DurPointsPerSecond is {rate!r}, F3B fixes 1.0 point per second")
        return flags

    scores = expected_scores.get("scores") or {}
    landing_points = landing_points_by_distance(competition)
    stored = {}
    for row in rows:
        cell = scores.get(composite_key(row))
        if cell is not None:
            stored[composite_key(row)] = (row, Decimal(str(cell["RawScore"])), Decimal(str(cell["NormalisedScore"])))

    for row, raw, _ in stored.values():
        if row["TaskNo"] != DURATION_TASK or row.get("Time1Mins") is None:
            continue
        seconds = decode_packed_time(row["Time1Mins"])
        if seconds > DURATION_SKIP_OVER_SECONDS:
            continue
        target = duration_target_seconds(competition, row["RoundNo"])
        if target is None:
            fail(errors, f"oracle check 2: round {row['RoundNo']} has no target time "
                         "(familyRows.Dur.durTargetTime and DurTargetTimeByRound both lack one)")
            return flags
        # F3B 2.3: one point per full second up to the target time, minus one per second over it.
        expected = Decimal(min(seconds, target) - max(0, seconds - target))
        expected += Decimal(str(landing_points.get(row.get("Landing"), 0) if row.get("Landing") else 0))
        if abs(raw - expected) > ORACLE_ALLOWANCE:
            cell = row_cell(row, "raw")
            flag(cell, f"oracle check 2: {cell_label(*cell)} stored raw {raw} but time {seconds} s "
                       f"and landing {row.get('Landing')} give {expected}")

    groups = {}
    for row, raw, _ in stored.values():
        groups.setdefault((row["TaskNo"], row["RoundNo"], row["GroupNo"], row["ReFlightNo"]), []).append(raw)
    for row, raw, normalised in stored.values():
        task = row["TaskNo"]
        if task not in (DURATION_TASK, DISTANCE_TASK, SPEED_TASK):
            continue
        members = groups[(task, row["RoundNo"], row["GroupNo"], row["ReFlightNo"])]
        if task == SPEED_TASK:
            positive = [value for value in members if value > 0]
            if raw == 0 or not positive:
                expected = Decimal(0)
            else:
                expected = 1000 * min(positive) / raw
        else:
            best = max(members)
            expected = Decimal(0) if best == 0 else 1000 * raw / best
        if abs(normalised - expected) > ORACLE_ALLOWANCE:
            cell = row_cell(row, "normalised")
            flag(cell, f"oracle check 2: {cell_label(*cell)} stored normalised {normalised} "
                       f"but its raw and group give {expected:.3f}")
    return flags


def check_oracle_self_consistency(competition, scores_raw, expected_scores, divergences, errors):
    excused = a1_excused_cells(divergences)
    flags = oracle_flags(competition, scores_raw, expected_scores, errors)
    for cell in sorted(flags, key=str):
        if cell in excused:
            continue
        for message in flags[cell]:
            fail(errors, f"{message}; no matching A1 line in divergences.json")


TRIAGE_OFF = {"UseTeams": False, "CompSeriesNo": "0", "PrelimCompNo": -1, "MergedComps": ""}
SOUND_SERIES = {"series": {"deadLinkCount": 0, "evidence": "CompSeries table is empty; every series link is dead"}}


# ---------------------------------------------------------------------------
# Corpus-registry checks. The registry
# (tests/GliderscoreFixtures/corpus-registry.json, schema v3) is the one
# fixture list; index.md and parallel-run-mapping.md are generated from it.
# These checks are stdlib-only like the rest of this tool: the schema is
# validated structurally here, mirroring corpus-registry.schema.json field for
# field (no jsonschema dependency, no network). Every failure names the
# fixture slug and the field.
# ---------------------------------------------------------------------------

REGISTRY_FILE = "corpus-registry.json"
REGISTRY_SCHEMA_VERSION = 3
REGISTRY_STATUSES = {"active", "skipped"}
REGISTRY_MODES = {"parity", "parallel-run"}
# Seeds whose group minimums warn instead of refuse; their parallel runs must pin the warning count.
WARNING_PINNED_SEEDS = frozenset({"20-f3b"})

SEED_PAIRING_CHARACTERS = {"near-twin", "witness", "not-expressible"}
SEED_PAIRING_STATUSES = {"done", "stubbed", "planned", "refused"}
COMPARISON_GRAINS = {"raw", "normalised", "ranking", "teams", "teamLadder"}
CORE_GRAINS = ("raw", "normalised", "ranking")
EXPECT_GRAINS = {"raw": {"exact", "split"}, "normalised": {"exact", "split"},
                 "ranking": {"exact", "split"}, "teams": {"triaged"}}


def _is_int(value):
    return isinstance(value, int) and not isinstance(value, bool)


def _is_number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def check_registry_schema(document, errors):
    """Structural validation mirroring corpus-registry.schema.json (v3).

    Returns the entries list on success-shaped documents, None otherwise.
    Per-entry shape problems are recorded but do not stop the scan, so one
    run names every malformed entry.
    """
    if not isinstance(document, dict):
        fail(errors, "registry: corpus-registry.json must hold a JSON object (schema v3)")
        return None
    extra = sorted(set(document) - {"schemaVersion", "entries", "seeds"})
    if extra:
        fail(
            errors,
            f"registry: unknown top-level field(s) {extra} "
            f"(schema v3 allows schemaVersion, entries, seeds)",
        )
    if document.get("schemaVersion") != REGISTRY_SCHEMA_VERSION:
        fail(
            errors,
            f"registry: field schemaVersion is {document.get('schemaVersion')!r}, "
            f"this validator reads {REGISTRY_SCHEMA_VERSION}",
        )
    entries = document.get("entries")
    if not isinstance(entries, list):
        fail(errors, "registry: field entries must hold a JSON array")
        return None
    for position, entry in enumerate(entries):
        check_registry_entry(entry, position, errors)
    check_registry_seeds_shape(document.get("seeds"), errors)
    return entries


def check_registry_seeds_shape(seeds, errors):
    if not isinstance(seeds, list):
        fail(errors, "registry: field seeds must hold a JSON array (one entry per seed file)")
        return
    seen = set()
    for position, item in enumerate(seeds):
        label = f"registry: seeds[{position}]"
        if not isinstance(item, dict):
            fail(errors, f"{label} must hold a JSON object")
            continue
        extra = sorted(set(item) - {"seed", "uncoveredReason", "notes"})
        if extra:
            fail(errors, f"{label} has unknown field(s) {extra}")
        seed = item.get("seed")
        if not isinstance(seed, str) or not seed.endswith(".json"):
            fail(errors, f"{label} field seed must name a seed file ending in .json")
            continue
        if seed in seen:
            fail(errors, f"registry: duplicate seeds entry {seed!r} (field seeds.seed)")
        seen.add(seed)
        for field in ("uncoveredReason", "notes"):
            if field in item and (not isinstance(item[field], str) or not item[field]):
                fail(errors, f"{label} ({seed}) field {field} must be a non-empty string")


def check_registry_seeds_cover_files(seeds, seed_dir, errors):
    declared = {
        item.get("seed") for item in seeds if isinstance(item, dict)
    } if isinstance(seeds, list) else set()
    files = {path.name for path in seed_dir.glob("*.json") if path.is_file()}
    for name in sorted(files - declared):
        fail(
            errors,
            f"registry: seed file {name!r} has no seeds entry (field seeds.seed)",
        )
    for name in sorted(declared - files - {None}):
        fail(
            errors,
            f"registry: seeds entry {name!r} names no file under {seed_dir.name} "
            f"(field seeds.seed)",
        )


def check_registry_entry(entry, position, errors):
    label = f"registry: entries[{position}]"
    if not isinstance(entry, dict):
        fail(errors, f"{label} must hold a JSON object")
        return
    slug = entry.get("slug")
    if isinstance(slug, str) and slug:
        label = f"registry: fixture {slug!r}"
    else:
        fail(errors, f"{label} is missing its slug (field slug)")
    extra = sorted(set(entry) - {
        "slug", "status", "notes", "seedPairing", "modes", "sourceRef", "oracleRef",
        "comparison", "evidenceLinks", "replay",
    })
    if extra:
        fail(errors, f"{label} carries unknown field(s) {extra}")
    for field in ("slug", "status", "notes", "modes", "sourceRef", "oracleRef",
                  "comparison", "evidenceLinks", "replay"):
        if field not in entry:
            fail(errors, f"{label} is missing its declaration (field {field})")
    if "status" in entry and entry["status"] not in REGISTRY_STATUSES:
        fail(
            errors,
            f"{label} declares status {entry['status']!r} "
            f"(field status; expected 'active' or 'skipped')",
        )
    for field in ("sourceRef", "oracleRef", "notes"):
        if field in entry and (
            not isinstance(entry[field], str) or not entry[field].strip()
        ):
            fail(errors, f"{label} declares an empty reference (field {field})")
    check_registry_seed_pairing_shape(entry.get("seedPairing"), label, errors)
    check_registry_modes_shape(entry.get("modes"), label, entry.get("status"), errors)
    check_registry_comparison_shape(entry.get("comparison"), label, entry.get("status"), errors)
    if "evidenceLinks" in entry and (
        not isinstance(entry["evidenceLinks"], list)
        or any(not isinstance(link, str) for link in entry["evidenceLinks"])
    ):
        fail(errors, f"{label} must list string evidence pointers (field evidenceLinks)")
    check_registry_replay_shape(entry.get("replay"), label, errors)


def check_registry_seed_pairing_shape(pairing, label, errors):
    if pairing is None:
        return
    if not isinstance(pairing, dict) or sorted(pairing) != ["character", "seed", "status", "why"]:
        fail(errors, f"{label} field seedPairing must declare seed, character, status and why")
        return
    if pairing["character"] not in SEED_PAIRING_CHARACTERS:
        fail(errors, f"{label} field seedPairing.character {pairing['character']!r} is not a known character")
    if pairing["status"] not in SEED_PAIRING_STATUSES:
        fail(errors, f"{label} field seedPairing.status {pairing['status']!r} is not a known status")
    for field in ("seed", "why"):
        if not isinstance(pairing[field], str) or not pairing[field].strip():
            fail(errors, f"{label} field seedPairing.{field} must be a non-empty string")


def check_registry_expect_shape(expect, field, errors):
    if not isinstance(expect, dict):
        fail(errors, f"{field}.expect must hold a JSON object")
        return
    for grain, value in expect.items():
        if grain not in EXPECT_GRAINS or value not in EXPECT_GRAINS[grain]:
            fail(
                errors,
                f"{field}.expect declares {grain!r}: {value!r} "
                f"(allowed: {sorted(EXPECT_GRAINS)} with per-grain values {EXPECT_GRAINS})",
            )


def check_registry_modes_shape(modes, label, status, errors):
    if not isinstance(modes, list) or not modes:
        fail(errors, f"{label} must declare at least one executable mode (field modes)")
        return
    seen = set()
    for position, mode in enumerate(modes):
        field = f"{label} field modes[{position}]"
        if not isinstance(mode, dict):
            fail(errors, f"{field} must hold a JSON object")
            continue
        extra = sorted(set(mode) - {"mode", "seed", "ledgerSize", "expect", "warningCount"})
        if extra:
            fail(errors, f"{field} carries unknown field(s) {extra}")
        ledger_size = mode.get("ledgerSize")
        if "ledgerSize" in mode and (not _is_int(ledger_size) or ledger_size < 0):
            fail(errors, f"{field} declares ledgerSize {ledger_size!r} (field ledgerSize; expected an integer >= 0)")
        if status == "active" and "ledgerSize" not in mode:
            fail(errors, f"{field} is missing its pinned ledger size (field ledgerSize)")
        warning_count = mode.get("warningCount")
        if "warningCount" in mode and (not _is_int(warning_count) or warning_count < 0):
            fail(
                errors,
                f"{field} declares warningCount {warning_count!r} (field warningCount; expected an integer >= 0)",
            )
        if (
            status == "active"
            and mode.get("mode") == "parallel-run"
            and mode.get("seed") in WARNING_PINNED_SEEDS
            and "warningCount" not in mode
        ):
            fail(
                errors,
                f"{field} is a parallel-run mode against seed {mode.get('seed')!r} with no pinned "
                "warning count (field warningCount; its undersized groups warn and the count must be pinned)",
            )
        if "expect" in mode:
            check_registry_expect_shape(mode["expect"], field, errors)
        elif status == "active" and mode.get("mode") == "parallel-run":
            fail(errors, f"{field} is a parallel-run mode of an active entry with no expectation (field expect)")
        name = mode.get("mode")
        if name not in REGISTRY_MODES:
            fail(
                errors,
                f"{field} names mode {name!r} (field mode; expected 'parity' or 'parallel-run')",
            )
            continue
        seed = mode.get("seed")
        if name == "parallel-run" and (
            not isinstance(seed, str) or not seed.strip()
        ):
            fail(errors, f"{field} is a parallel-run mode with no seed (field seed)")
        key = (name, seed if isinstance(seed, str) else None)
        if key in seen:
            fail(errors, f"{label} declares the same mode twice (field modes: {name!r})")
        seen.add(key)


def check_registry_comparison_shape(comparison, label, status, errors):
    if not isinstance(comparison, dict):
        fail(errors, f"{label} must declare its comparison grains (field comparison)")
        return
    extra = sorted(set(comparison) - {"grains"})
    if extra:
        fail(errors, f"{label} field comparison carries unknown field(s) {extra}")
    grains = comparison.get("grains")
    if not isinstance(grains, list) or any(not isinstance(g, str) for g in grains):
        fail(errors, f"{label} must list string comparison grains (field comparison.grains)")
        return
    unknown = sorted(set(grains) - COMPARISON_GRAINS)
    if unknown:
        fail(errors, f"{label} declares unknown comparison grain(s) {unknown} "
                     f"(field comparison.grains; allowed {sorted(COMPARISON_GRAINS)})")
    if status == "active":
        missing = [g for g in CORE_GRAINS if g not in grains]
        if missing:
            fail(errors, f"{label} is active but lacks core grain(s) {missing} (field comparison.grains)")


def check_registry_penalty_infractions(mapping, label, errors):
    """replay.parallelRun.penaltyInfractions: GS penalty rows to seed infractions by task."""
    if mapping is None:
        return
    field = f"{label} field replay.parallelRun.penaltyInfractions"
    if not isinstance(mapping, list) or not mapping:
        fail(errors, f"{field} must hold a non-empty array")
        return
    seen = set()
    for position, item in enumerate(mapping):
        where = f"{field}[{position}]"
        if (
            not isinstance(item, dict)
            or sorted(item) != ["basisRef", "infractionType", "taskNo"]
            or not _is_int(item["taskNo"])
            or item["taskNo"] < 1
            or not isinstance(item["infractionType"], str)
            or not item["infractionType"].strip()
            or not isinstance(item["basisRef"], str)
            or not item["basisRef"].strip()
        ):
            fail(errors, f"{where} must declare taskNo (>= 1), infractionType and basisRef")
            continue
        if item["taskNo"] in seen:
            fail(errors, f"{where} maps task {item['taskNo']} twice")
        seen.add(item["taskNo"])


def check_registry_replay_shape(replay, label, errors):
    if not isinstance(replay, dict):
        fail(errors, f"{label} must declare its replay scope (field replay)")
        return
    extra = sorted(set(replay) - {
        "roundParameterBinds", "syntheticSlots", "sameRoundReflights", "parallelRun",
    })
    if extra:
        fail(errors, f"{label} field replay carries unknown field(s) {extra}")
    for position, bind in enumerate(replay.get("roundParameterBinds") or []):
        field = f"{label} field replay.roundParameterBinds[{position}]"
        if not isinstance(bind, dict):
            fail(errors, f"{field} must hold a JSON object")
            continue
        if sorted(bind) != ["basisRef", "parameter", "roundNo", "value"]:
            fail(errors, f"{field} must declare parameter, roundNo, value, basisRef")
            continue
        if not isinstance(bind["parameter"], str) or not bind["parameter"].strip():
            fail(errors, f"{field} names no parameter (field parameter)")
        if not _is_int(bind["roundNo"]) or bind["roundNo"] < 1:
            fail(errors, f"{field} declares roundNo {bind['roundNo']!r} (field roundNo)")
        if not _is_number(bind["value"]):
            fail(errors, f"{field} declares value {bind['value']!r} (field value)")
        if not isinstance(bind["basisRef"], str) or not bind["basisRef"].strip():
            fail(errors, f"{field} cites no basis (field basisRef)")
    slots = replay.get("syntheticSlots")
    if slots is not None:
        if not isinstance(slots, dict):
            fail(errors, f"{label} field replay.syntheticSlots must hold a JSON object")
        else:
            extra_slots = sorted(set(slots) - {"prescriptionOnly", "flightLess"})
            if extra_slots:
                fail(
                    errors,
                    f"{label} field replay.syntheticSlots carries unknown kind(s) {extra_slots}",
                )
            for kind in ("prescriptionOnly", "flightLess"):
                for position, slot in enumerate(slots.get(kind) or []):
                    field = f"{label} field replay.syntheticSlots.{kind}[{position}]"
                    if not isinstance(slot, dict):
                        fail(errors, f"{field} must hold a JSON object")
                        continue
                    if sorted(set(slot) - {"taskNo"}) != ["basisRef", "groupNo", "pilotNo", "roundNo"]:
                        fail(errors, f"{field} must declare roundNo, groupNo, pilotNo, basisRef (and optionally taskNo)")
                        continue
                    if "taskNo" in slot and (not _is_int(slot["taskNo"]) or slot["taskNo"] < 1):
                        fail(errors, f"{field} declares taskNo {slot['taskNo']!r}")
                    if not _is_int(slot["roundNo"]) or slot["roundNo"] < 1:
                        fail(errors, f"{field} declares roundNo {slot['roundNo']!r}")
                    if not _is_int(slot["groupNo"]) or slot["groupNo"] < 1:
                        fail(errors, f"{field} declares groupNo {slot['groupNo']!r}")
                    if not _is_int(slot["pilotNo"]):
                        fail(errors, f"{field} declares pilotNo {slot['pilotNo']!r}")
                    if not isinstance(slot["basisRef"], str) or not slot["basisRef"].strip():
                        fail(errors, f"{field} cites no basis (field basisRef)")
    for position, group in enumerate(replay.get("sameRoundReflights") or []):
        field = f"{label} field replay.sameRoundReflights[{position}]"
        if not isinstance(group, dict):
            fail(errors, f"{field} must hold a JSON object")
            continue
        if sorted(group) != ["basisRef", "entitledPilotNos", "groupNo", "roundNo", "taskNo"]:
            fail(errors, f"{field} must declare taskNo, roundNo, groupNo, entitledPilotNos, basisRef")
            continue
        for name in ("taskNo", "roundNo", "groupNo"):
            if not _is_int(group[name]) or group[name] < 1:
                fail(errors, f"{field} declares {name} {group[name]!r}")
        pilots = group["entitledPilotNos"]
        if not isinstance(pilots, list) or not all(_is_int(p) for p in pilots):
            fail(errors, f"{field} entitledPilotNos must be a list of pilot numbers")
        elif len(set(pilots)) != len(pilots):
            fail(errors, f"{field} entitledPilotNos names a pilot twice")
        if not isinstance(group["basisRef"], str) or not group["basisRef"].strip():
            fail(errors, f"{field} cites no basis (field basisRef)")
    parallel = replay.get("parallelRun")
    if parallel is not None:
        if not isinstance(parallel, dict):
            fail(errors, f"{label} field replay.parallelRun must hold a JSON object")
        else:
            extra_parallel = sorted(
                set(parallel)
                - {
                    "scoredWindowAssertion", "landingInstrument", "skipParityRoundBinds",
                    "penaltyInfractions",
                }
            )
            if extra_parallel:
                fail(
                    errors,
                    f"{label} field replay.parallelRun carries unknown field(s) {extra_parallel}",
                )
            window = parallel.get("scoredWindowAssertion")
            if window is not None and (
                not isinstance(window, dict)
                or sorted(window) != ["basisRef", "rounds"]
                or not _is_int(window["rounds"])
                or window["rounds"] < 1
                or not isinstance(window["basisRef"], str)
                or not window["basisRef"].strip()
            ):
                fail(
                    errors,
                    f"{label} field replay.parallelRun.scoredWindowAssertion "
                    f"must declare rounds (>= 1) and basisRef",
                )
            tape = parallel.get("landingInstrument")
            if tape is not None and (
                not isinstance(tape, dict)
                or sorted(tape) != ["basisRef", "instrument", "tapeFile"]
                or not isinstance(tape["instrument"], str)
                or not tape["instrument"].strip()
                or not isinstance(tape["tapeFile"], str)
                or not tape["tapeFile"].strip()
                or not isinstance(tape["basisRef"], str)
                or not tape["basisRef"].strip()
            ):
                fail(
                    errors,
                    f"{label} field replay.parallelRun.landingInstrument "
                    f"must declare instrument, tapeFile and basisRef",
                )
            check_registry_penalty_infractions(parallel.get("penaltyInfractions"), label, errors)
            skip = parallel.get("skipParityRoundBinds")
            if skip is not None and (
                not isinstance(skip, dict)
                or sorted(skip) != ["basisRef", "value"]
                or not isinstance(skip["value"], bool)
                or not isinstance(skip["basisRef"], str)
                or not skip["basisRef"].strip()
            ):
                fail(
                    errors,
                    f"{label} field replay.parallelRun.skipParityRoundBinds "
                    f"must declare value (boolean) and basisRef",
                )


def corpus_repo_root(corpus_dir, errors):
    if corpus_dir.name == "GliderscoreFixtures" and corpus_dir.parent.name == "tests":
        return corpus_dir.parent.parent
    fail(
        errors,
        f"registry: cannot derive the repo root from corpus dir {corpus_dir} "
        f"(expected <root>/tests/GliderscoreFixtures)",
    )
    return None


def check_registry_snapshot(corpus_dir, slug, errors):
    """The oracle's declared snapshot scope must describe the drawn rounds.

    expected-result.json declares scoredWindow + lifecycle + excludedRounds
    (the GS 02 contract); the drawn rounds come from scores-raw.json. An
    excluded-round list that contradicts the window, or a window outside the
    drawn range, fails naming the fixture and the field. Numerical
    expectations keep their one authoritative location — this check compares
    declarations, never values.
    """
    fixture = corpus_dir / slug
    try:
        oracle = json.loads((fixture / "expected-result.json").read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError, UnicodeDecodeError) as exc:
        fail(errors, f"registry: fixture {slug!r}: field expected-result.json is unreadable ({exc})")
        return
    if not isinstance(oracle, dict):
        fail(errors, f"registry: fixture {slug!r}: field expected-result.json must hold a JSON object")
        return
    window = oracle.get("scoredWindow")
    if (
        not isinstance(window, dict)
        or not _is_int(window.get("firstRound"))
        or not _is_int(window.get("lastRound"))
    ):
        fail(
            errors,
            f"registry: fixture {slug!r}: field expected-result.json.scoredWindow "
            f"must declare integer firstRound/lastRound (the snapshot scope)",
        )
        return
    lifecycle = oracle.get("lifecycle")
    if not isinstance(lifecycle, str) or not lifecycle.strip():
        fail(
            errors,
            f"registry: fixture {slug!r}: field expected-result.json.lifecycle "
            f"must be a non-empty string (how the comparison reads the oracle)",
        )
    excluded = oracle.get("excludedRounds")
    if not isinstance(excluded, list) or any(not _is_int(round_no) for round_no in excluded):
        fail(
            errors,
            f"registry: fixture {slug!r}: field expected-result.json.excludedRounds "
            f"must list integer round numbers",
        )
        return
    try:
        scores_raw = json.loads((fixture / "scores-raw.json").read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError, UnicodeDecodeError) as exc:
        fail(errors, f"registry: fixture {slug!r}: field scores-raw.json is unreadable ({exc})")
        return
    drawn = sorted({
        row.get("RoundNo")
        for row in (scores_raw.get("rows") or [])
        if isinstance(row, dict) and _is_int(row.get("RoundNo"))
    })
    if not drawn:
        return
    first, last = window["firstRound"], window["lastRound"]
    if first > last or first not in drawn or last not in drawn:
        fail(
            errors,
            f"registry: fixture {slug!r}: field expected-result.json.scoredWindow "
            f"[{first},{last}] is incompatible with the drawn rounds "
            f"{drawn[0]}-{drawn[-1]} (bounds must be drawn rounds)",
        )
    want_excluded = sorted(round_no for round_no in drawn if round_no < first or round_no > last)
    if sorted(excluded) != want_excluded:
        fail(
            errors,
            f"registry: fixture {slug!r}: field expected-result.json.excludedRounds "
            f"{sorted(excluded)} contradicts the drawn rounds outside the declared "
            f"window (expected {want_excluded})",
        )


def check_registry_entry_refs(corpus_dir, seed_dir, slug, entry, errors):
    """Cross-file references an entry declares must resolve.

    Parallel-run seeds resolve to a seed class AND the fixture's own
    parallel-run ledger; parallelRun replay declarations require a
    parallel-run mode to own them; the teamLadder grain requires its team
    oracle. Every failure names the fixture and the field.
    """
    modes = entry.get("modes") if isinstance(entry, dict) else None
    has_parallel = False
    if isinstance(modes, list):
        for position, mode in enumerate(modes):
            if not isinstance(mode, dict) or mode.get("mode") != "parallel-run":
                continue
            has_parallel = True
            seed = mode.get("seed")
            if not isinstance(seed, str) or not seed.strip():
                continue
            if not (seed_dir / f"{seed}.json").is_file():
                fail(
                    errors,
                    f"registry: fixture {slug!r}: field modes[{position}].seed {seed!r} "
                    f"names no seed class (missing {seed}.json under tools/Soarscore.SeedData/json)",
                )
            if not (corpus_dir / slug / "parallel-run" / f"{seed}.json").is_file():
                fail(
                    errors,
                    f"registry: fixture {slug!r}: field modes[{position}].seed {seed!r} "
                    f"has no parallel-run ledger ({slug}/parallel-run/{seed}.json)",
                )
    replay = entry.get("replay") if isinstance(entry, dict) else None
    parallel = replay.get("parallelRun") if isinstance(replay, dict) else None
    if isinstance(parallel, dict) and parallel and not has_parallel:
        fail(
            errors,
            f"registry: fixture {slug!r}: field replay.parallelRun declares "
            f"{sorted(parallel)} but no parallel-run mode owns them (orphaned replay declaration)",
        )
    mapped = parallel.get("penaltyInfractions") if isinstance(parallel, dict) else None
    if isinstance(mapped, list) and isinstance(modes, list):
        for mode in modes:
            seed = mode.get("seed") if isinstance(mode, dict) and mode.get("mode") == "parallel-run" else None
            seed_file = seed_dir / f"{seed}.json" if isinstance(seed, str) else None
            if seed_file is None or not seed_file.is_file():
                continue
            try:
                declared = {
                    p.get("infractionType")
                    for p in json.loads(seed_file.read_text(encoding="utf-8")).get("penalties", [])
                }
            except (OSError, ValueError, AttributeError):
                continue
            for item in mapped:
                if isinstance(item, dict) and item.get("infractionType") not in declared:
                    fail(
                        errors,
                        f"registry: fixture {slug!r}: field replay.parallelRun.penaltyInfractions "
                        f"maps task {item.get('taskNo')!r} to {item.get('infractionType')!r}, "
                        f"which seed class {seed!r} does not declare",
                    )
    comparison = entry.get("comparison") if isinstance(entry, dict) else None
    grains = comparison.get("grains") if isinstance(comparison, dict) else None
    # gs_10 — the parallel "teams" grain reads the same GS team-ladder oracle
    # as the parity "teamLadder" grain, so both tokens require it.
    team_grains = (
        {g for g in grains if g in ("teamLadder", "teams")}
        if isinstance(grains, list)
        else set()
    )
    if team_grains and not (corpus_dir / slug / "expected-teams.json").is_file():
        fail(
            errors,
            f"registry: fixture {slug!r}: field comparison.grains claims "
            f"{sorted(team_grains)} but {slug}/expected-teams.json is absent (the team grains' oracle)",
        )


def validate_corpus(corpus_dir, errors, warnings):
    """Corpus gate: registry schema, duplicates, completeness against the
    fixture folders, and per-active entry references + snapshot scope. Returns
    (active_count, skipped_count) for the PASS summary.
    """
    registry_path = corpus_dir / REGISTRY_FILE
    if not registry_path.is_file():
        fail(errors, f"registry: missing file: {REGISTRY_FILE} under {corpus_dir}")
        return 0, 0
    try:
        document = json.loads(registry_path.read_text(encoding="utf-8"))
    except (json.JSONDecodeError, UnicodeDecodeError) as exc:
        fail(errors, f"registry: {REGISTRY_FILE} is not valid JSON: {exc}")
        return 0, 0
    entries = check_registry_schema(document, errors)
    if entries is None:
        return 0, 0
    by_slug = {}
    for entry in entries:
        if not isinstance(entry, dict):
            continue
        slug = entry.get("slug")
        if not isinstance(slug, str) or not slug:
            continue
        if slug in by_slug:
            fail(errors, f"registry: duplicate slug {slug!r} (field entries.slug)")
        else:
            by_slug[slug] = entry
    for folder in sorted(corpus_dir.iterdir()):
        if (
            folder.is_dir()
            and (folder / "scores-raw.json").is_file()
            and folder.name not in by_slug
        ):
            fail(
                errors,
                f"registry: fixture folder {folder.name!r} holds fixture files but has no "
                f"{REGISTRY_FILE} entry (field entries)",
            )
    repo_root = corpus_repo_root(corpus_dir, errors)
    seed_dir = repo_root / "tools" / "Soarscore.SeedData" / "json" if repo_root else None
    if seed_dir is not None and not seed_dir.is_dir():
        fail(errors, f"registry: seed class directory missing: {seed_dir}")
        seed_dir = None
    if seed_dir is not None:
        check_registry_seeds_cover_files(document.get("seeds"), seed_dir, errors)
    active = sorted(
        slug for slug, entry in by_slug.items() if entry.get("status") == "active"
    )
    for slug in active:
        fixture = corpus_dir / slug
        if not fixture.is_dir():
            fail(
                errors,
                f"registry: active fixture {slug!r} has no directory under {corpus_dir.name} "
                f"(field slug)",
            )
            continue
        if not (fixture / "class-definition.json").is_file():
            fail(
                errors,
                f"registry: active fixture {slug!r} carries no class-definition.json "
                f"(nothing executable to replay)",
            )
        check_registry_snapshot(corpus_dir, slug, errors)
        if seed_dir is not None:
            check_registry_entry_refs(corpus_dir, seed_dir, slug, by_slug[slug], errors)
    skipped = sorted(
        slug for slug, entry in by_slug.items() if entry.get("status") == "skipped"
    )
    return len(active), len(skipped)


def base_competition(triage):
    return {
        "identity": {"CompNo": 1, "CompName": "self-test comp"},
        "scoring": {"GroupScoreDecimals": 0, "RoundOrTruncate": 0},
        "familyRows": {"Dur": {"CompNo": 1, "durLndg": 1}},
        "lookups": {"landingSchemes": [{"LndgNo": 1, "points": []}]},
        "triage": triage,
    }


def write_fixture(root, slug, triage, justification=None, extra_score_columns=None,
                  omit_oracle=False, provenance_extra=None, pilot_teams=(),
                  divergences=None, with_expected_teams=False, comps_rows=None):
    fixture = root / slug
    fixture.mkdir(parents=True)
    if justification is not None:
        triage = {**triage, "triageJustification": justification}
    schema = {"CompNo": "Long", "TaskNo": "Integer", "RoundNo": "Long"}
    schema.update(extra_score_columns or {})
    documents = {
        "provenance.json": {**(provenance_extra or {})},
        "competition.json": base_competition(triage),
        "entries.json": {
            "compPilots": {
                "rows": [
                    {"CompNo": 1, "PilotNo": pilot_no, "Team": team}
                    for pilot_no, team in enumerate(pilot_teams, start=1)
                ]
            }
        },
        "scores-raw.json": {"schema": schema, "rows": []},
        "expected-scores.json": {"keyFormat": CANONICAL_KEY_FORMAT, "scores": {}},
    }
    if not omit_oracle:
        documents["expected-result.json"] = {}
    if with_expected_teams:
        documents["expected-teams.json"] = {"source": "reconstructed-gs-team-ladder", "standings": []}
    if divergences is not None:
        documents["divergences.json"] = divergences
    for name, document in documents.items():
        (fixture / name).write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
    if comps_rows is not None:
        (fixture / "extract").mkdir()
        (fixture / "extract" / "Comps.json").write_text(
            json.dumps({"rows": comps_rows}, indent=2) + "\n", encoding="utf-8")
    return fixture


def build_mini_corpus(root):
    """A complete miniature corpus: registry + one active fixture (parity and
    parallel-run modes) + one skipped slug without a directory + the seed
    files the cross-references resolve against."""
    corpus = root / "tests" / "GliderscoreFixtures"
    seeds = root / "tools" / "Soarscore.SeedData" / "json"
    seeds.mkdir(parents=True)

    write_fixture(corpus, "mini-active", TRIAGE_OFF, pilot_teams=(0, 0))
    active = corpus / "mini-active"
    rows = [
        {
            "CompNo": 1, "TaskNo": 1, "RoundNo": round_no, "GroupNo": 1,
            "ReFlightNo": 0, "PilotNo": pilot_no, "SeqNo": pilot_no, "Landing": 0,
        }
        for round_no in (1, 2)
        for pilot_no in (1, 2)
    ]
    scores_doc = json.loads((active / "scores-raw.json").read_text(encoding="utf-8"))
    scores_doc["rows"] = rows
    (active / "scores-raw.json").write_text(json.dumps(scores_doc, indent=2) + "\n", encoding="utf-8")
    expected_doc = json.loads((active / "expected-scores.json").read_text(encoding="utf-8"))
    expected_doc["scores"] = {
        f"1/{row['RoundNo']}/1/0/{row['PilotNo']}": {"RawScore": 0.0, "NormalisedScore": 0.0}
        for row in rows
    }
    (active / "expected-scores.json").write_text(
        json.dumps(expected_doc, indent=2) + "\n", encoding="utf-8"
    )
    (active / "expected-result.json").write_text(json.dumps({
        "scoredWindow": {"firstRound": 1, "lastRound": 2},
        "lifecycle": "finalised-full",
        "excludedRounds": [],
    }, indent=2) + "\n", encoding="utf-8")
    (active / "class-definition.json").write_text("{}\n", encoding="utf-8")
    (active / "parallel-run").mkdir()
    (active / "parallel-run" / "mini-seed.json").write_text("{}\n", encoding="utf-8")

    (seeds / "mini-seed.json").write_text(
        json.dumps({"name": "mini-seed"}, indent=2) + "\n", encoding="utf-8"
    )
    write_mini_registry(corpus, [
        {
            "slug": "mini-active",
            "status": "active",
            "notes": "self-test",
            "modes": [
                {"mode": "parity", "ledgerSize": 0},
                {"mode": "parallel-run", "seed": "mini-seed", "ledgerSize": 0,
                 "expect": {"raw": "exact"}},
            ],
            "sourceRef": "self-test",
            "oracleRef": "self-test",
            "comparison": {"grains": ["raw", "normalised", "ranking"]},
            "evidenceLinks": [],
            "replay": {},
        },
        {
            "slug": "mini-skipped",
            "status": "skipped",
            "notes": "self-test concept gap",
            "modes": [{"mode": "parity"}],
            "sourceRef": "self-test",
            "oracleRef": "none (self-test skip)",
            "comparison": {"grains": []},
            "evidenceLinks": [],
            "replay": {},
        },
    ])
    return corpus


def write_mini_registry(corpus, entries):
    document = {"schemaVersion": 3, "entries": entries, "seeds": [{"seed": "mini-seed.json"}]}
    (corpus / REGISTRY_FILE).write_text(
        json.dumps(document, indent=2) + "\n",
        encoding="utf-8",
    )


def rewrite_json(path, mutate):
    document = json.loads(path.read_text(encoding="utf-8"))
    mutate(document)
    path.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


def flight(task, pilot, raw, norm, time=0, landing=0, round_no=1, group=1, re_flight=0):
    return {"TaskNo": task, "PilotNo": pilot, "RoundNo": round_no, "GroupNo": group,
            "ReFlightNo": re_flight, "Time1Mins": float(time), "Landing": float(landing),
            "raw": raw, "norm": norm}


def a1_line(task, pilot, grain="raw", round_no=1, group=1, re_flight=0, reason="A1: self-test"):
    line = {"grain": grain, "task": task, "round": round_no, "group": group,
            "pilotNo": pilot, "reason": reason}
    if re_flight:
        line["reFlight"] = re_flight
    return line


def write_oracle_fixture(root, slug, flights, f3b=True, rate=1.0, divergences=None,
                         no_dur=False, no_target=False):
    fixture = write_fixture(
        root, slug, TRIAGE_OFF, pilot_teams=("",) * 6, divergences=divergences,
    )

    def competition(document):
        if f3b:
            document["identity"]["GSCompClass"] = "F3B"
        document["familyRows"]["Dur"].update({"durTargetTime": 600, "DurPointsPerSecond": rate})
        document["lookups"]["landingSchemes"][0]["points"] = [
            {"LndgNo": 1, "Distance": 1.0, "Points": 100}]
        document["scheduleTables"] = {"DurTargetTimeByRound": {"rows": [
            {"CompNo": 1, "RoundNo": 2, "TargetTime": 300}]}}

    def adjust(document):
        competition(document)
        if no_dur:
            document["familyRows"].pop("Dur")
        if no_target:
            document["familyRows"]["Dur"].pop("durTargetTime")
            document["scheduleTables"] = {}

    rewrite_json(fixture / "competition.json", adjust)
    rewrite_json(fixture / "scores-raw.json", lambda d: d["rows"].extend(
        {"CompNo": 1, "SeqNo": 1, **{k: v for k, v in f.items() if k not in ("raw", "norm")}}
        for f in flights))
    rewrite_json(fixture / "expected-scores.json", lambda d: d["scores"].update({
        f"{f['TaskNo']}/{f['RoundNo']}/{f['GroupNo']}/{f['ReFlightNo']}/{f['PilotNo']}":
            {"RawScore": f["raw"], "NormalisedScore": f["norm"]} for f in flights}))
    return fixture


def self_test_oracle(run, root, registry_path):
    def case(name, flights, want_code, want_parts=(), forbid_parts=(), **options):
        slug = f"oracle-{len(list(root.iterdir()))}"
        fixture = write_oracle_fixture(root, slug, flights, **options)
        run(name, [str(fixture), "--registry", str(registry_path)], want_code, want_parts, forbid_parts)

    sixty = [flight(1, 1, 228, 1000, time=360)]
    cell = ("check 1", "task 1 round 1 group 1 re-flight 0 pilot 1")
    case("oracle: a 3:60 packed time fails without its A1 line", sixty, 1, cell)
    case("oracle: a 3:60 packed time passes with its raw A1 line", sixty, 0, ("PASS",),
         divergences=[a1_line(1, 1)])
    case("oracle: a 3:59 packed time is valid", [flight(1, 1, 239, 1000, time=359)], 0, ("PASS",))
    case("oracle: a normalised A1 line does not excuse a raw flag", sixty, 1, cell,
         divergences=[a1_line(1, 1, grain="normalised")])
    case("oracle: a non-A1 line does not excuse", sixty, 1, cell,
         divergences=[a1_line(1, 1, reason="D1: other")])
    case("oracle: a pilotNo * line excuses nothing", sixty, 1, cell,
         divergences=[a1_line(1, "*")])
    case("oracle: a raw that disagrees with its time fails",
         [flight(1, 1, 500, 1000, time=957)], 1, ("check 2", "stored raw"))
    case("oracle: seconds over the target time are subtracted (612 s, landing 1)",
         [flight(1, 1, 688, 1000, time=1012, landing=1)], 0, ("PASS",))
    case("oracle: landing points are added",
         [flight(1, 1, 700, 1000, time=1000, landing=1)], 0, ("PASS",))
    case("oracle: the round's target time replaces the family target",
         [flight(1, 1, 240, 1000, time=600, round_no=2)], 0, ("PASS",))
    case("oracle: a flight over 630 s is skipped by the raw check",
         [flight(1, 1, 5, 1000, time=1031)], 0, ("PASS",))
    case("oracle: a zero-time flight with zero raw passes",
         [flight(1, 1, 0, 0, time=0)], 0, ("PASS",))
    case("oracle: an F3B fixture with DurPointsPerSecond 2.0 fails",
         [flight(1, 1, 357, 1000, time=357)], 1, ("DurPointsPerSecond",), rate=2.0)
    case("oracle: an un-normalised cell fails",
         [flight(2, 1, 600, 1000), flight(2, 2, 300, 300)], 1,
         ("check 2", "normalised", "task 2 round 1 group 1 re-flight 0 pilot 2"))
    case("oracle: an un-normalised cell passes with its normalised A1 line",
         [flight(2, 1, 600, 1000), flight(2, 2, 300, 300)], 0, ("PASS",),
         divergences=[a1_line(2, 2, grain="normalised")])
    case("oracle: a 1 dp-grid cell passes (17/32 stored as 531.3)",
         [flight(2, 1, 32, 1000), flight(2, 2, 17, 531.3)], 0, ("PASS",))
    case("oracle: an exact 1.25 stored as 1.3 passes (miss equals the allowance)",
         [flight(2, 1, 800, 1000), flight(2, 2, 1, 1.3)], 0, ("PASS",))
    case("oracle: a miss just over the allowance fails",
         [flight(2, 1, 32, 1000), flight(2, 2, 17, 531.1)], 1, ("normalised",))
    case("oracle: Speed normalises from the smallest positive raw",
         [flight(3, 1, 15.2, 1000), flight(3, 2, 16.0, 950.0), flight(3, 3, 0, 0)], 0, ("PASS",))
    case("oracle: a Speed cell with zero raw stored non-zero fails",
         [flight(3, 1, 15.2, 1000), flight(3, 3, 0, 5)], 1, ("pilot 3",))
    case("oracle: a Duration or Distance group with best raw 0 and zero cells passes",
         [flight(2, 1, 0, 0), flight(2, 2, 0, 0)], 0, ("PASS",))
    case("oracle: a re-flight's A1 line does not excuse the first flight",
         [flight(2, 1, 600, 1000, group=2), flight(2, 2, 300, 300, group=2),
          flight(2, 2, 300, 300, group=2, re_flight=1), flight(2, 1, 600, 1000, group=2, re_flight=1),
          flight(2, 3, 900, 1000, group=2, re_flight=1)],
         1, ("re-flight 0 pilot 2",), ("re-flight 1 pilot 2",),
         divergences=[a1_line(2, 2, grain="normalised", group=2, re_flight=1)])
    case("oracle: a fixture with no Dur family row skips check 1 (F3K-shaped)",
         [flight(1, 1, 360, 1000, time=360)], 0, ("PASS",), f3b=False, no_dur=True)
    case("oracle: an F3B fixture with no target time fails naming the field",
         [flight(1, 1, 300, 1000, time=500)], 1, ("durTargetTime",), no_target=True)
    case("oracle: a re-flight group normalises against its own best",
         [flight(2, 1, 600, 1000, group=2), flight(2, 2, 300, 500, group=2),
          flight(2, 3, 900, 1000, group=2, re_flight=1)], 0, ("PASS",))
    anomalies = [flight(1, 1, 500, 1000, time=360), flight(2, 1, 600, 1000), flight(2, 2, 300, 300)]
    case("oracle: a non-F3B fixture is left alone by check 2 but a 3:60 time is flagged",
         anomalies, 1, ("check 1",), ("check 2",), f3b=False)
    case("oracle: a non-F3B fixture with only check 2 anomalies passes",
         anomalies[1:] + [flight(1, 1, 500, 1000, time=957)], 0, ("PASS",), f3b=False)


def self_test_corpus(run, root):
    """Deliberate incomplete/contradictory registries: each
    must fail naming the fixture and the field."""
    base = root / "mini-base"
    corpus = build_mini_corpus(base)
    run(
        "miniature corpus passes the registry gate",
        ["--registry", str(corpus / REGISTRY_FILE)], 0, ("corpus: PASS",), ("FAIL",),
    )

    def fork(name):
        case = root / name
        if case.exists():
            shutil.rmtree(case)
        shutil.copytree(base, case)
        return case / "tests" / "GliderscoreFixtures"

    forked = fork("case-incomplete")
    rewrite_json(forked / REGISTRY_FILE, lambda doc: doc["entries"][0].pop("modes"))
    run(
        "registry entry missing its modes fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "modes"),
    )

    forked = fork("case-unlisted-seed")
    (forked.parents[1] / "tools" / "Soarscore.SeedData" / "json" / "extra-seed.json").write_text(
        "{}\n", encoding="utf-8")
    run(
        "seed file with no seeds entry fails naming the file",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("extra-seed.json", "seeds entry"),
    )

    forked = fork("case-ghost-seeds-entry")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["seeds"].append({"seed": "ghost-seed.json"}),
    )
    run(
        "seeds entry naming no seed file fails naming the entry",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("ghost-seed.json", "names no file"),
    )

    forked = fork("case-duplicate")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"].append(dict(doc["entries"][0])),
    )
    run(
        "duplicate registry slug fails naming the slug",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("duplicate", "mini-active"),
    )

    forked = fork("case-orphan-seed")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][1].update(seed="ghost-seed"),
    )
    run(
        "parallel-run mode with no seed class or ledger fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "ghost-seed", "seed"),
    )

    forked = fork("case-orphan-replay")
    def strip_mode_add_replay(doc):
        doc["entries"][0]["modes"] = [{"mode": "parity"}]
        doc["entries"][0]["replay"] = {
            "parallelRun": {
                "skipParityRoundBinds": {"value": True, "basisRef": "self-test"}
            }
        }
    rewrite_json(forked / REGISTRY_FILE, strip_mode_add_replay)
    run(
        "parallelRun replay without a parallel-run mode fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "replay.parallelRun"),
    )

    forked = fork("case-snapshot")
    rewrite_json(
        forked / "mini-active" / "expected-result.json",
        lambda doc: doc.update(excludedRounds=[2]),
    )
    run(
        "snapshot scope contradicting the drawn rounds fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "excludedRounds"),
    )

    forked = fork("case-unregistered-folder")
    write_fixture(forked, "stray-fixture", TRIAGE_OFF)
    run(
        "fixture folder without a registry entry fails naming the folder",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("stray-fixture", "no corpus-registry.json entry"),
    )

    forked = fork("case-unpinned-ledger")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][0].pop("ledgerSize"),
    )
    run(
        "active mode without a pinned ledger size fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "ledgerSize"),
    )

    forked = fork("case-bad-expect")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][1].update(expect={"ranking": "triaged"}),
    )
    run(
        "parallel-run expectation outside the closed vocabulary fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "expect"),
    )

    forked = fork("case-bad-warning-count")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][1].update(warningCount=-1),
    )
    run(
        "negative warningCount fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "warningCount"),
    )

    forked = fork("case-unpinned-warning-count")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][1].update(seed="20-f3b"),
    )
    run(
        "parallel-run mode of a warn-minimum seed without a warningCount fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "20-f3b", "no pinned warning count"),
    )

    forked = fork("case-penalty-map-undeclared")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["replay"].update(parallelRun={"penaltyInfractions": [
            {"taskNo": 1, "infractionType": "ghostInfraction", "basisRef": "self-test"}]}),
    )
    run(
        "penalty map naming an infraction the seed does not declare fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "penaltyInfractions", "ghostInfraction"),
    )

    forked = fork("case-penalty-map-duplicate-task")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["replay"].update(parallelRun={"penaltyInfractions": [
            {"taskNo": 1, "infractionType": "a", "basisRef": "self-test"},
            {"taskNo": 1, "infractionType": "b", "basisRef": "self-test"}]}),
    )
    run(
        "penalty map naming a task twice fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "penaltyInfractions", "twice"),
    )

    forked = fork("case-misspelled-grain")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["comparison"]["grains"].__setitem__(0, "rawe"),
    )
    run(
        "misspelled comparison grain fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "comparison.grains", "rawe"),
    )

    forked = fork("case-missing-core-grain")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["comparison"]["grains"].remove("ranking"),
    )
    run(
        "active entry without a core grain fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "comparison.grains", "ranking"),
    )

    forked = fork("case-missing-expect")
    rewrite_json(
        forked / REGISTRY_FILE,
        lambda doc: doc["entries"][0]["modes"][1].pop("expect"),
    )
    run(
        "active parallel-run mode without expect fails naming fixture and field",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("mini-active", "expect"),
    )

    forked = fork("case-missing-dir")
    def add_ghost(doc):
        doc["entries"].append({
            "slug": "ghost-fixture",
            "status": "active",
            "notes": "self-test",
            "modes": [{"mode": "parity", "ledgerSize": 0}],
            "sourceRef": "self-test",
            "oracleRef": "self-test",
            "comparison": {"grains": []},
            "evidenceLinks": [],
            "replay": {},
        })
    rewrite_json(forked / REGISTRY_FILE, add_ghost)
    run(
        "active registry entry without a fixture directory fails naming the slug",
        ["--registry", str(forked / REGISTRY_FILE)], 1,
        ("ghost-fixture",),
    )


def self_test():
    corpus_dir = Path(__file__).resolve().parent.parent
    registry_path = corpus_dir / REGISTRY_FILE
    cases = []

    def run(name, argv, want_code, want_parts=(), forbid_parts=()):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = main(argv)
        produced = out.getvalue() + err.getvalue()
        ok = (
            code == want_code
            and all(part in produced for part in want_parts)
            and all(part not in produced for part in forbid_parts)
        )
        detail = "" if ok else f"exit={code} (wanted {want_code}); output:\n{produced.strip()}"
        cases.append((name, ok, detail))

    with tempfile.TemporaryDirectory(prefix="validate-selftest-") as tmp:
        root = Path(tmp)

        unflagged = write_fixture(root, "unflagged", TRIAGE_OFF)
        run("unflagged fixture passes untouched", [str(unflagged)], 0, ("PASS",), ("rule 5",))

        master_row = {"UseTeams": False, "UseTeamProtection": False, "NbrForTeamScore": 3}
        triage_matching = {**TRIAGE_OFF, **master_row}
        matching = write_fixture(root, "triage-matches-master", triage_matching, comps_rows=[master_row])
        run("triage equal to the master Comps row passes", [str(matching)], 0, ("PASS",), ("triage:",))
        for field, wrong in (("UseTeams", True), ("UseTeamProtection", True), ("NbrForTeamScore", 2)):
            drifted = write_fixture(
                root, f"triage-drift-{field}", {**triage_matching, field: wrong}, comps_rows=[master_row])
            run(f"triage {field} differing from the master Comps row fails",
                [str(drifted)], 1, (f"triage: {field}=", "differs from the master Comps row"))
        no_rows = write_fixture(root, "triage-no-rows", triage_matching, comps_rows=[])
        run("an extract/Comps.json with no rows fails", [str(no_rows)], 1, ("has no rows",))

        teamless_knobs = write_fixture(root, "teamless-knobs", {**TRIAGE_OFF, "UseTeams": True})
        run(
            "team knobs without populated teams need no expectation and no skip-listing",
            [str(teamless_knobs), "--registry", str(registry_path)], 0, ("PASS",), ("rule 5",),
        )

        series_no_count = write_fixture(
            root, "series-no-count", {**TRIAGE_OFF, "CompSeriesNo": "1"},
            justification={"series": {"evidence": "empty CompSeries table"}},
        )
        run(
            "series justification missing deadLinkCount fails",
            [str(series_no_count), "--registry", str(registry_path)], 1,
            ("deadLinkCount",),
        )

        series_live = write_fixture(
            root, "series-live", {**TRIAGE_OFF, "CompSeriesNo": "1"},
            justification={"series": {"deadLinkCount": 3, "evidence": "three live links"}},
        )
        run(
            "series justification non-zero deadLinkCount fails",
            [str(series_live), "--registry", str(registry_path)], 1,
            ("non-zero",),
        )

        fully_sound = write_fixture(
            root, "fully-sound", {**TRIAGE_OFF, "CompSeriesNo": "1"},
            justification=dict(SOUND_SERIES),
        )
        run(
            "sound series justification activates without skip-listing",
            [str(fully_sound), "--registry", str(registry_path)], 0, ("PASS",), ("rule 5",),
        )

        stale_teams_excuse = write_fixture(
            root, "stale-teams-excuse", {**TRIAGE_OFF, "CompSeriesNo": "1"},
            justification={"teams": {"evidence": "legacy no-effect excuse, no longer a flag"}},
        )
        run(
            "a stale teams justification does not excuse flagged series",
            [str(stale_teams_excuse), "--registry", str(registry_path)], 1,
            ("triageJustification.series",),
        )

        series_warn = write_fixture(root, "series-warn", {**TRIAGE_OFF, "CompSeriesNo": "1"})
        run(
            "flagged series without --registry warns instead of failing",
            [str(series_warn)], 0, ("rule 5 WARNING",), ("FAIL",),
        )

        overlap = {**TRIAGE_OFF, "UseTeams": True, "NbrForTeamScore": 3}
        overlap_ok = write_fixture(
            root, "team-overlap-ok", overlap, pilot_teams=(4, 4, 4), with_expected_teams=True,
        )
        run(
            "team-bearing overlap fixture with the ladder oracle activates",
            [str(overlap_ok), "--registry", str(registry_path)], 0, ("PASS",), ("rule 5",),
        )

        overlap_bare = write_fixture(root, "team-overlap-bare", overlap, pilot_teams=(4, 4, 4))
        run(
            "team-bearing overlap fixture without expected-teams.json fails",
            [str(overlap_bare), "--registry", str(registry_path)], 1,
            ("expected-teams.json",),
        )

        nbr_two = {**TRIAGE_OFF, "UseTeams": True, "NbrForTeamScore": 2}
        t1_ledger = [{
            "grain": "team", "round": None, "group": None, "pilotNo": None,
            "reason": "T1: NbrForTeamScore=2 declares a method the MVP never emulates",
        }]
        t1_ok = write_fixture(
            root, "team-t1-ok", nbr_two, pilot_teams=(4, 4, 4), divergences=t1_ledger,
        )
        run(
            "Nbr\u22603 team-bearing fixture with a T1 ledger entry activates",
            [str(t1_ok), "--registry", str(registry_path)], 0, ("PASS",), ("rule 5",),
        )

        t1_missing = write_fixture(root, "team-t1-missing", nbr_two, pilot_teams=(4, 4, 4))
        run(
            "Nbr\u22603 team-bearing fixture without a T1 ledger entry fails",
            [str(t1_missing), "--registry", str(registry_path)], 1,
            ("T1",),
        )

        inert_by_knob = write_fixture(
            root, "team-inert-by-knob", {**TRIAGE_OFF, "NbrForTeamScore": 3},
            pilot_teams=(4, 4, 4),
        )
        run(
            "UseTeams=false with populated teams stays inert (no expectation demanded)",
            [str(inert_by_knob), "--registry", str(registry_path)], 0, ("PASS",), ("rule 5",),
        )

        dur_less_landing = write_fixture(root, "dur-less-landing", TRIAGE_OFF)
        competition_doc = json.loads((dur_less_landing / "competition.json").read_text(encoding="utf-8"))
        competition_doc["familyRows"] = {}
        competition_doc["lookups"]["landingSchemes"] = []
        (dur_less_landing / "competition.json").write_text(
            json.dumps(competition_doc, indent=2) + "\n", encoding="utf-8"
        )
        entries_doc = json.loads((dur_less_landing / "entries.json").read_text(encoding="utf-8"))
        entries_doc["compPilots"]["rows"] = [{"CompNo": 1, "PilotNo": 13}]
        (dur_less_landing / "entries.json").write_text(
            json.dumps(entries_doc, indent=2) + "\n", encoding="utf-8"
        )
        scores_doc = json.loads((dur_less_landing / "scores-raw.json").read_text(encoding="utf-8"))
        scores_doc["schema"]["Landing"] = "Double"
        scores_doc["rows"] = [{
            "CompNo": 1, "TaskNo": 5, "RoundNo": 4, "GroupNo": 1,
            "ReFlightNo": 0, "PilotNo": 13, "SeqNo": 2, "Landing": 145.0,
        }]
        (dur_less_landing / "scores-raw.json").write_text(
            json.dumps(scores_doc, indent=2) + "\n", encoding="utf-8"
        )
        expected_doc = json.loads((dur_less_landing / "expected-scores.json").read_text(encoding="utf-8"))
        expected_doc["scores"]["5/4/1/0/13"] = {"RawScore": 0.0, "NormalisedScore": 0.0}
        (dur_less_landing / "expected-scores.json").write_text(
            json.dumps(expected_doc, indent=2) + "\n", encoding="utf-8"
        )
        run(
            "Dur-less fixture passes rule 2 despite non-zero Landing values",
            [str(dur_less_landing)], 0, ("PASS",), ("rule 2",),
        )

        prelim = write_fixture(root, "prelim-flagged", {**TRIAGE_OFF, "PrelimCompNo": 2})
        run(
            "prelim flag stays an unconditional skip",
            [str(prelim), "--registry", str(registry_path)], 1, ("PrelimCompNo",),
        )

        staged = write_fixture(
            root, "wi2-staged", TRIAGE_OFF,
            omit_oracle=True, provenance_extra={DEFERRAL_FLAG: True},
        )
        run(
            "declared oracle deferral passes without expected-result.json",
            [str(staged)], 0, ("PASS", DEFERRAL_FLAG), ("missing file",),
        )

        undeclared = write_fixture(root, "oracle-undeclared", TRIAGE_OFF)
        (undeclared / ORACLE_FILE).unlink()
        run(
            "undeclared missing oracle stays a hard failure",
            [str(undeclared)], 1, ("missing file",),
        )

        contradicted = write_fixture(
            root, "oracle-contradiction", TRIAGE_OFF,
            provenance_extra={DEFERRAL_FLAG: True},
        )
        run(
            "deferral declared while oracle present fails",
            [str(contradicted)], 1, ("contradict",),
        )

        def null_knobs(root_slug, **overrides):
            fixture = write_fixture(root, root_slug, TRIAGE_OFF)
            competition_doc = json.loads((fixture / "competition.json").read_text(encoding="utf-8"))
            competition_doc["scoring"].update(overrides)
            (fixture / "competition.json").write_text(
                json.dumps(competition_doc, indent=2) + "\n", encoding="utf-8"
            )
            return fixture

        run(
            "unset (null) scoring knobs warn but pass",
            [str(null_knobs("null-knobs", GroupScoreDecimals=None, RoundOrTruncate=None))],
            0, ("rule 3 note",), ("FAIL",),
        )
        run(
            "out-of-range decimals keep failing under faithful-null rule 3",
            [str(null_knobs("decimals-nine", GroupScoreDecimals=9))], 1,
            ("outside",),
        )

        self_test_corpus(run, root)
        self_test_oracle(run, root, registry_path)

    run(
        "ales-sample-comp regression",
        [str(corpus_dir / "ales-sample-comp"), "--registry", str(registry_path)],
        0, ("PASS",), ("FAIL", "WARNING"),
    )

    failed = 0
    for name, ok, detail in cases:
        if not ok:
            failed += 1
        print(f"{'OK  ' if ok else 'FAIL'} {name}")
        if detail:
            print(detail.replace("\n", "\n     "))
    print(f"self-test: {len(cases) - failed}/{len(cases)} cases passed")
    return 1 if failed else 0


def validate_fixture(fixture_dir, registry_path):
    errors = []
    warnings = []

    provenance = load_json(fixture_dir, "provenance.json", errors)
    deferred = isinstance(provenance, dict) and provenance.get(DEFERRAL_FLAG) is True
    oracle_path = fixture_dir / ORACLE_FILE
    if not deferred:
        load_json(fixture_dir, ORACLE_FILE, errors)
    elif oracle_path.is_file():
        fail(
            errors,
            f"{ORACLE_FILE} present but provenance declares {DEFERRAL_FLAG}=true "
            f"(clear the flag or the file \u2014 they contradict)",
        )
    else:
        warnings.append(
            f"deferral WARNING: {fixture_dir.name} declares {DEFERRAL_FLAG}=true with no {ORACLE_FILE}; "
            f"the ranking oracle must land before corpus activation"
        )

    documents = {
        "provenance.json": provenance,
        **{
            name: load_json(fixture_dir, name, errors)
            for name in REQUIRED_FILES
            if name != "provenance.json"
        },
    }
    if any(document is None for document in documents.values()):
        for message in errors:
            print(f"FAIL {message}", file=sys.stderr)
        print(f"validate.py: {len(errors)} error(s); aborting before rule checks", file=sys.stderr)
        return 1

    competition = documents["competition.json"]
    entries = documents["entries.json"]
    scores_raw = documents["scores-raw.json"]
    expected_scores = documents["expected-scores.json"]

    slug = fixture_dir.name

    check_rule_1(scores_raw, entries, errors)
    check_rule_2(competition, scores_raw, errors)
    check_rule_3(competition, errors, warnings)
    check_rule_4(competition, entries, scores_raw, errors)
    check_rule_5(competition, slug, registry_path, warnings, errors)
    check_team_expectations(competition, entries, fixture_dir, errors)
    check_triage_matches_comps_row(competition, fixture_dir, errors)
    check_integrity(expected_scores, scores_raw, entries, errors)
    if not any(message.startswith("integrity:") for message in errors):
        check_oracle_self_consistency(
            competition, scores_raw, expected_scores,
            load_optional_json(fixture_dir, "divergences.json", errors), errors,
        )

    for warning in warnings:
        print(warning, file=sys.stderr)
    if errors:
        for message in errors:
            print(f"FAIL {message}", file=sys.stderr)
        print(f"validate.py: {slug}: {len(errors)} error(s)", file=sys.stderr)
        return 1

    row_count = len(scores_raw.get("rows") or [])
    key_count = len((expected_scores.get("scores") or {}))
    print(
        f"validate.py: {slug}: PASS "
        f"(rules 1-5, integrity, oracle self-consistency; scores-raw rows={row_count}, expected-score keys={key_count})"
    )
    return 0


def run_corpus(registry_path):
    """Corpus gate (GS 04 Step 3): the registry checks plus rules 1-6 for
    every registry-listed fixture that carries a directory, in registry
    order. Deterministic: registry order throughout, sorted sets elsewhere.
    """
    corpus_dir = registry_path.resolve().parent
    errors: list = []
    warnings: list = []
    active_count, skipped_count = validate_corpus(corpus_dir, errors, warnings)
    fixture_code = 0
    try:
        registry = json.loads((corpus_dir / REGISTRY_FILE).read_text(encoding="utf-8"))
        slugs = [
            entry.get("slug")
            for entry in (registry.get("entries") or [])
            if isinstance(entry, dict) and isinstance(entry.get("slug"), str)
        ]
    except (OSError, json.JSONDecodeError, UnicodeDecodeError):
        slugs = []
    for slug in slugs:
        if not (corpus_dir / slug).is_dir():
            continue
        if validate_fixture(corpus_dir / slug, registry_path) != 0:
            fixture_code = 1
    for warning in warnings:
        print(warning, file=sys.stderr)
    if errors:
        for message in errors:
            print(f"FAIL {message}", file=sys.stderr)
        print(f"validate.py: corpus: {len(errors)} error(s)", file=sys.stderr)
        return 1
    if fixture_code != 0:
        print("validate.py: corpus: fixture rule checks failed (see above)", file=sys.stderr)
        return 1
    print(
        f"validate.py: corpus: PASS "
        f"(registry schema v3; {active_count} active, {skipped_count} skipped; "
        f"folders, snapshot scopes and references agree)"
    )
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(
        description="Validate a curated GliderScore fixture directory (schema v1)."
    )
    parser.add_argument(
        "fixture_dir", nargs="?", default=None,
        help="fixture directory containing the curated JSON files; "
        "omit with --registry to validate the whole corpus via the registry",
    )
    parser.add_argument(
        "--registry", default=None,
        help="path to tests/GliderscoreFixtures/corpus-registry.json; required to prove rule-5 skip-listing, "
        "or alone to run the whole-corpus registry gate",
    )
    parser.add_argument(
        "--self-test", action="store_true",
        help="build throwaway fixtures in a temp directory and prove rule 5 both directions",
    )
    args = parser.parse_args(argv)

    if args.self_test:
        return self_test()
    if not args.fixture_dir:
        if not args.registry:
            parser.error("a fixture directory is required (or pass --registry for the corpus gate, --self-test)")
        return run_corpus(Path(args.registry))

    fixture_dir = Path(args.fixture_dir)
    if not fixture_dir.is_dir():
        raise SystemExit(f"validate.py: no such fixture directory: {fixture_dir}")

    registry_path = Path(args.registry) if args.registry else None
    return validate_fixture(fixture_dir, registry_path)


if __name__ == "__main__":
    sys.exit(main())
