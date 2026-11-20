#!/usr/bin/env python3
"""Unit tests for gs_report.py, the proxy for GliderScore's Overall Results report.

Table cases state each rule once; the generative cases use a seeded random
generator and check the report-level invariants. The fixture cases prove the
proxy reproduces every real GliderScore report held in the corpus and that the
committed oracles are exactly what the proxy writes.

Run: python3 -m unittest discover tests/GliderscoreFixtures/extract
"""

import json
import random
import subprocess
import sys
import unittest
from pathlib import Path

import gs_report as g

CORPUS = Path(__file__).resolve().parent.parent
FIXTURES_WITH_TRANSCRIPT = (
    "f3j-international", "f3j-international-flyoff", "f3k-sample-comp", "f3k-june-2020",
)


def make_inputs(rows, *, drops=(99, 99, 99, 99, 99), option=0, decimals=1, comp_class="F3K",
                pilots=None, last_round=None, f3k_tasks=None, restart_option=0, shape=None):
    """Plain-dict inputs. rows: (pilot, round, normalised) or a dict with any score field."""
    scores = []
    for row in rows:
        if not isinstance(row, dict):
            pilot, rnd, norm = row
            row = {"PilotNo": pilot, "RoundNo": rnd, "NormalisedScore": norm}
        cell = {
            "TaskNo": 5, "OriginalRoundNo": row.get("OriginalRoundNo", row["RoundNo"]),
            "Penalty": 0, "Updated": True, "F5JMotorReStarted": False,
            "RawScore": row["NormalisedScore"],
        }
        cell.update(row)
        scores.append(cell)
    pilot_nos = sorted({s["PilotNo"] for s in scores}) if pilots is None else pilots
    return {
        "identity": {"CompName": "T", "CompDate": "2020-01-02 00:00:00", "GSCompClass": comp_class},
        "decimals": decimals,
        "drop_score_option": option,
        "drops": list(drops),
        "shape": shape or {},
        "first_round": 1,
        "last_round": last_round or max(s["OriginalRoundNo"] for s in scores),
        "oracle_window": {"firstRound": 1, "lastRound": None},
        "restart_option": restart_option,
        "f3k_task_by_round": f3k_tasks or {},
        "pilots": {p: {"FirstName": "P", "LastName": f"n{p}", "Country": None, "Club": None,
                       "Team": 0, "StartNo": 0, "PilotClass": None} for p in pilot_nos},
        "scores": scores,
        "oracle": {"lifecycle": "finalised-full"},
        "nbr_for_team_score": None,
    }


def by_pilot(report):
    return {r["pilot"]: r for r in report["rows"]}


class FormattingTests(unittest.TestCase):
    def test_round_number_table(self):
        cases = [
            (0, 2.5, 3.0), (0, 2.49, 2.0), (1, 12913.04, 12913.0), (1, 12913.06, 12913.1),
            (1, 11962.85, 11962.9), (2, 1.006, 1.01), (3, 0.0004, 0.0), (3, 0.0006, 0.001),
        ]
        for decs, value, expected in cases:
            with self.subTest(decs=decs, value=value):
                self.assertEqual(g.round_number(value, decs), expected)

    def test_a_decimals_value_outside_0_to_3_rounds_to_zero(self):
        self.assertEqual(g.round_number(123.4, 4), 0.0)

    def test_double_text_uses_fifteen_significant_digits(self):
        self.assertEqual(g.vb_double_str(12913.0), "12913")
        self.assertEqual(g.vb_double_str(11962.9), "11962.9")
        self.assertEqual(g.vb_double_str(281.70000000000005), "281.7")
        self.assertEqual(g.vb_double_str(0), "0")

    def test_percent_rounds_half_away_from_zero(self):
        self.assertEqual(g.percent_str(99.375), "99.38")
        self.assertEqual(g.percent_str(100), "100.00")


class DropTests(unittest.TestCase):
    def pilot_rows(self, rounds, base=1000):
        return [(1, r, base - 10 * r) for r in range(1, rounds + 1)] + [(2, r, 500) for r in range(1, rounds + 1)]

    def test_a_threshold_not_yet_reached_drops_nothing(self):
        report = g.run_report(make_inputs(self.pilot_rows(4), drops=(5, 99, 99, 99, 99)))
        self.assertEqual(by_pilot(report)[1]["discards"], [])

    def test_a_threshold_reached_drops_the_lowest_cell(self):
        report = g.run_report(make_inputs(self.pilot_rows(5), drops=(5, 99, 99, 99, 99)))
        row = by_pilot(report)[1]
        self.assertEqual(row["discards"], [(5, 5, 950)])
        self.assertEqual(row["score"], 990 + 980 + 970 + 960)

    def test_ninety_nine_never_fires(self):
        report = g.run_report(make_inputs(self.pilot_rows(13), drops=(99, 99, 99, 99, 99)))
        self.assertTrue(all(r["discards"] == [] for r in report["rows"]))

    def test_each_threshold_fires_on_its_own(self):
        # Drop2 at 3 reached with four rounds flown while Drop1 at 5 is not: one drop, the second lowest.
        report = g.run_report(make_inputs(self.pilot_rows(4), drops=(5, 3, 99, 99, 99)))
        row = by_pilot(report)[1]
        self.assertEqual(row["discards"], [(3, 5, 970)])
        self.assertEqual(row["score"], 990 + 980 + 960)

    def test_rounds_flown_count_rounds_with_a_positive_raw_score(self):
        rows = self.pilot_rows(5) + [(1, 6, 0.0), (2, 6, 0.0)]
        report = g.run_report(make_inputs(rows, drops=(6, 99, 99, 99, 99)))
        self.assertEqual(by_pilot(report)[1]["discards"], [], "five rounds flown, the zero round does not count")

    def test_equally_low_cells_drop_the_latest_round_first(self):
        rows = [(1, 1, 0.0), (1, 2, 0.0), (1, 3, 800.0), (2, 1, 500.0), (2, 2, 500.0), (2, 3, 500.0)]
        raw = [{"PilotNo": p, "RoundNo": r, "NormalisedScore": n, "RawScore": 1.0 if p == 2 else n}
               for p, r, n in rows]
        report = g.run_report(make_inputs(raw, drops=(2, 99, 99, 99, 99)))
        self.assertEqual(by_pilot(report)[1]["discards"], [(2, 5, 0.0)])

    def test_dropping_by_round_removes_the_whole_round_of_every_task(self):
        rows = []
        for p in (1, 2):
            for r in (1, 2, 3):
                rows.append({"PilotNo": p, "RoundNo": r, "TaskNo": 1, "NormalisedScore": 100 * r + p})
                rows.append({"PilotNo": p, "RoundNo": r, "TaskNo": 2, "NormalisedScore": 50 * r})
        report = g.run_report(make_inputs(rows, drops=(3, 99, 99, 99, 99), option=1, comp_class="F3B"))
        row = by_pilot(report)[1]
        self.assertEqual({(rnd, task) for rnd, task, _ in row["discards"]}, {(1, 1), (1, 2)})
        self.assertEqual(row["score"], (201 + 100) + (301 + 150))

    def test_unset_thresholds_are_refused_not_read_as_a_value(self):
        with self.assertRaises(g.ProxyError):
            g._required({"Drop1AtRound": None}, "Drop1AtRound", "scoring")

    def test_a_motor_restart_zero_cannot_be_dropped_when_the_option_is_one(self):
        rows = [
            {"PilotNo": 1, "RoundNo": 1, "NormalisedScore": 0.0, "F5JMotorReStarted": True},
            {"PilotNo": 1, "RoundNo": 2, "NormalisedScore": 600.0},
            {"PilotNo": 1, "RoundNo": 3, "NormalisedScore": 700.0},
            {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 900.0},
            {"PilotNo": 2, "RoundNo": 2, "NormalisedScore": 900.0},
            {"PilotNo": 2, "RoundNo": 3, "NormalisedScore": 900.0},
        ]
        inputs = make_inputs(rows, drops=(3, 99, 99, 99, 99), comp_class="F5J", restart_option=1)
        row = by_pilot(g.run_report(inputs))[1]
        self.assertEqual(row["discards"], [(2, 5, 600.0)])
        self.assertEqual(g._cell_text(row["cells"][(1, 5)]), "Motor 0")
        inputs["restart_option"] = 0
        self.assertEqual(by_pilot(g.run_report(inputs))[1]["discards"], [(1, 5, 0.0)])


class TotalTests(unittest.TestCase):
    def test_penalties_come_off_the_total_as_absolute_values(self):
        rows = [{"PilotNo": 1, "RoundNo": 1, "NormalisedScore": 800.0, "Penalty": -100},
                {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 1000.0}]
        row = by_pilot(g.run_report(make_inputs(rows)))[1]
        self.assertEqual((row["pre_drop"], row["raw"], row["score"]), (800.0, 700.0, 700.0))

    def test_the_total_is_floored_at_zero_before_any_drop(self):
        rows = [{"PilotNo": 1, "RoundNo": r, "NormalisedScore": n, "Penalty": 500 if r == 1 else 0}
                for r, n in ((1, 100.0), (2, 100.0))]
        rows += [{"PilotNo": 2, "RoundNo": r, "NormalisedScore": 1000.0} for r in (1, 2)]
        row = by_pilot(g.run_report(make_inputs(rows, drops=(2, 99, 99, 99, 99))))[1]
        self.assertEqual(row["raw"], -300.0)
        self.assertEqual(row["score"], -100.0, "the floor is applied before the drop, so the drop pushes it below zero")

    def test_a_reflight_counts_the_highest_cell_once_per_original_round(self):
        rows = [
            {"PilotNo": 1, "RoundNo": 1, "NormalisedScore": 400.0},
            {"PilotNo": 1, "RoundNo": 2, "NormalisedScore": 900.0, "OriginalRoundNo": 1},
            {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 1000.0},
        ]
        row = by_pilot(g.run_report(make_inputs(rows, last_round=1)))[1]
        self.assertEqual(row["pre_drop"], 900.0)

    def test_a_cancelled_zero_loses_to_its_replacement(self):
        rows = [
            {"PilotNo": 1, "RoundNo": 1, "GroupNo": 3, "NormalisedScore": 0.0},
            {"PilotNo": 1, "RoundNo": 1, "GroupNo": 4, "NormalisedScore": 723.7},
            {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 1000.0},
        ]
        row = by_pilot(g.run_report(make_inputs(rows)))[1]
        self.assertEqual(row["pre_drop"], 723.7)

    def test_a_pilot_missing_from_a_flown_round_scores_zero_there(self):
        rows = [(1, 1, 900.0), (1, 2, 900.0), (2, 1, 1000.0)]
        row = by_pilot(g.run_report(make_inputs(rows)))[2]
        self.assertEqual(row["cells"][(2, 5)], 0)
        self.assertEqual(row["pre_drop"], 1000.0)


class RankingTests(unittest.TestCase):
    def test_places_follow_score_then_raw_score(self):
        rows = [{"PilotNo": 1, "RoundNo": 1, "NormalisedScore": 500.0},
                {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 700.0},
                {"PilotNo": 3, "RoundNo": 1, "NormalisedScore": 600.0}]
        report = g.run_report(make_inputs(rows))
        self.assertEqual([(r["pilot"], r["rank"]) for r in report["rows"]], [(2, "1"), (3, "2"), (1, "3")])

    def test_equal_scores_share_a_place_marked_equals(self):
        rows = [(1, 1, 800.0), (2, 1, 800.0), (3, 1, 700.0), (4, 1, 700.0), (5, 1, 100.0)]
        ranks = {r["pilot"]: r["rank"] for r in g.run_report(make_inputs(rows))["rows"]}
        self.assertEqual(ranks, {1: "=1", 2: "=1", 3: "=3", 4: "=3", 5: "5"})

    def test_a_tie_is_on_score_alone_even_when_raw_scores_differ(self):
        rows = [
            {"PilotNo": 1, "RoundNo": 1, "NormalisedScore": 800.0},
            {"PilotNo": 1, "RoundNo": 2, "NormalisedScore": 100.0},
            {"PilotNo": 2, "RoundNo": 1, "NormalisedScore": 800.0},
            {"PilotNo": 2, "RoundNo": 2, "NormalisedScore": 50.0},
        ]
        report = g.run_report(make_inputs(rows, drops=(2, 99, 99, 99, 99)))
        self.assertEqual({r["rank"] for r in report["rows"]}, {"=1"})
        self.assertEqual([r["pilot"] for r in report["rows"]], [1, 2], "the higher raw score prints first")

    def test_scores_are_re_rounded_before_they_are_compared(self):
        rows = [(1, 1, 700.04), (2, 1, 700.0)]
        ranks = {r["pilot"]: r["rank"] for r in g.run_report(make_inputs(rows, decimals=1))["rows"]}
        self.assertEqual(ranks, {1: "=1", 2: "=1"})

    def f3k_tie(self, droppers):
        rows = []
        for pilot, drop in droppers.items():
            rows += [(pilot, 1, 600.0), (pilot, 2, 600.0), (pilot, 3, float(drop))]
        rows += [(9, 1, 1000.0), (9, 2, 1000.0), (9, 3, 1000.0)]
        inputs = make_inputs(rows, drops=(3, 99, 99, 99, 99), f3k_tasks={1: "G", 2: "G", 3: "G"})
        return {r["pilot"]: r["rank"] for r in g.run_report(inputs)["rows"]}

    def test_the_best_dropped_score_breaks_an_f3k_tie(self):
        # Both pilots total 1200 after dropping; pilot 2 dropped the higher cell.
        ranks = self.f3k_tie({1: 100, 2: 300})
        self.assertEqual((ranks[2], ranks[1]), ("2", "3"))

    def test_equal_dropped_scores_leave_an_f3k_tie_shared(self):
        ranks = self.f3k_tie({1: 100, 2: 100})
        self.assertEqual((ranks[1], ranks[2]), ("=2", "=2"))


class GenerativeTests(unittest.TestCase):
    def random_inputs(self, rng):
        rounds = rng.randint(1, 14)
        pilots = rng.randint(2, 8)
        ascending = sorted(rng.choice([3, 5, 8, 99]) for _ in range(5))
        thresholds = [t if t == 99 else max(t, i + 1) for i, t in enumerate(ascending)]
        rows = []
        for p in range(1, pilots + 1):
            for r in range(1, rounds + 1):
                rows.append({"PilotNo": p, "RoundNo": r,
                             "NormalisedScore": float(rng.choice([0, 1000, rng.randint(1, 999)])),
                             "Penalty": rng.choice([0, 0, 0, 100])})
        for r in range(1, rounds + 1):
            rows[(r - 1)]["NormalisedScore"] = max(rows[(r - 1)]["NormalisedScore"], 1.0)
        return make_inputs(rows, drops=thresholds), thresholds, rounds

    def test_the_total_is_the_floored_cells_less_penalties_minus_the_dropped_cells(self):
        rng = random.Random(20201106)
        for _ in range(200):
            inputs, thresholds, rounds = self.random_inputs(rng)
            for row in g.run_report(inputs)["rows"]:
                dropped = sum(v for _, _, v in row["discards"])
                expected = max(row["pre_drop"] - abs(row["penalty"]), 0) - dropped
                self.assertAlmostEqual(row["score"], g.round_number(expected, inputs["decimals"]), places=6)
                if row["pre_drop"] >= abs(row["penalty"]):
                    self.assertLessEqual(row["score"], row["raw"] + 1e-6)

    def test_the_drop_count_is_the_number_of_thresholds_the_flown_rounds_reach(self):
        rng = random.Random(7)
        for _ in range(200):
            inputs, thresholds, rounds = self.random_inputs(rng)
            flown = g.rounds_flown_for_task(inputs["scores"], 5, 1, inputs["last_round"])
            expected = sum(1 for t in thresholds if t < 99 and flown >= t)
            for row in g.run_report(inputs)["rows"]:
                self.assertEqual(len(row["discards"]), expected)

    def test_ranks_never_increase_down_the_printed_list_and_ties_share_a_score(self):
        rng = random.Random(99)
        for _ in range(200):
            inputs, _, _ = self.random_inputs(rng)
            rows = g.run_report(inputs)["rows"]
            places = [int(r["rank"].lstrip("=")) for r in rows]
            self.assertEqual(places, sorted(places))
            for a, b in zip(rows, rows[1:]):
                if a["rank"] == b["rank"] and a["rank"].startswith("="):
                    self.assertEqual(a["score"], b["score"])

    def test_the_same_inputs_give_the_same_report_bytes(self):
        rng = random.Random(3)
        for _ in range(20):
            inputs, _, _ = self.random_inputs(rng)
            first = g.render_csv(inputs, g.run_report(inputs))
            second = g.render_csv(inputs, g.run_report(inputs))
            self.assertEqual(first, second)


class FixtureTests(unittest.TestCase):
    def test_the_proxy_reproduces_every_held_report_byte_for_byte(self):
        for slug in FIXTURES_WITH_TRANSCRIPT:
            with self.subTest(slug=slug):
                directory = CORPUS / slug
                inputs = g.load_inputs(directory)
                csv_text = g.render_csv(inputs, g.run_report(inputs))
                held = (directory / "overall-results-transcript.csv").read_bytes()
                self.assertEqual(csv_text.encode("utf-8"), held)

    def test_june_2020_prints_wurts_at_the_real_reports_total(self):
        inputs = g.load_inputs(CORPUS / "f3k-june-2020")
        report = g.run_report(inputs)
        wurts = by_pilot(report)[77]
        self.assertEqual((wurts["raw"], wurts["score"]), (12913.0, 11962.9))

    def test_every_fixture_with_oracle_settings_regenerates_its_committed_oracle(self):
        regenerated = 0
        for directory in sorted(CORPUS.iterdir()):
            competition = directory / "competition.json"
            if not competition.is_file() or "oracle" not in json.loads(competition.read_text(encoding="utf-8")):
                continue
            committed = json.loads((directory / "expected-result.json").read_text(encoding="utf-8"))
            if committed["source"] not in ("proxy-gs-report", "gs-report-transcript"):
                continue
            with self.subTest(slug=directory.name):
                inputs = g.load_inputs(directory)
                rebuilt = g.build_oracle(inputs, g.run_report(inputs), directory) \
                    if committed["source"] == "proxy-gs-report" else None
                if rebuilt is not None:
                    self.assertEqual(rebuilt, committed)
                    regenerated += 1
        self.assertGreaterEqual(regenerated, 10)

    def test_only_a_proxy_oracle_says_no_real_report_is_held(self):
        sentence = "No real GliderScore Overall Results report is held for this comp."
        for slug, expected in (("f3k-southern-fling", True), ("f3k-june-2020", False)):
            with self.subTest(slug=slug):
                directory = CORPUS / slug
                inputs = g.load_inputs(directory)
                notes = g.build_oracle(inputs, g.run_report(inputs), directory)["notes"]
                self.assertEqual(sentence in notes[0], expected)

    def test_the_team_ladder_step_regenerates_the_committed_f3b_teams(self):
        directory = CORPUS / "f3b-international"
        inputs = g.load_inputs(directory)
        previous = json.loads((directory / "expected-teams.json").read_text(encoding="utf-8"))
        rebuilt = g.build_teams_document(inputs, g.run_report(inputs), previous)
        self.assertEqual(rebuilt, previous)

    def test_every_oracle_the_proxy_writes_passes_the_corpus_validator(self):
        result = subprocess.run(
            [sys.executable, str(Path(__file__).resolve().parent / "validate.py"), "--registry",
             str(CORPUS / "corpus-registry.json")],
            capture_output=True, text=True, check=False)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
