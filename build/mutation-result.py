#!/usr/bin/env python3
"""Turns mutation reports (the mutation-testing-elements JSON schema) into the ratchet's result shape, and explains failures.

    mutation-result.py result [--accepted FILE] PROJECTDIR=REPORT...   {"files": {path: {"unkilled": n}}}
    mutation-result.py detail [--accepted FILE] PATH... -- PROJECTDIR=REPORT...   the unkilled mutants of PATH
    mutation-result.py merge   FIRST.json AGAIN.json   FIRST with the files of AGAIN replacing theirs
    mutation-result.py --self-test

PROJECTDIR is a repository-relative project directory; only report files
under it count (a project also compiles linked files from elsewhere). Report
paths are absolute. The metric is surviving, uncovered and timed-out mutants per file;
every file with at least one testable mutant is listed, at 0 when all are killed.

An accepted-mutants file ({"files": {path: [{"mutator", "original", "replacement",
"reason"}]}}) takes named mutants out of the count: an entry matches one unkilled
mutant with that mutator, original text and replacement, wherever it sits in the
file. An entry that matches nothing is stale and shows as "stale_accepted", which
fails the gate until the entry is removed. A mutant killed only by a time limit
may survive on a faster run, so it keeps its entry from going stale.
"""
import json
import sys
import tempfile
from pathlib import Path

UNKILLED = ("Survived", "NoCoverage", "Timeout")
COUNTED = UNKILLED + ("Killed",)
# How a report's statusReason words a kill that no test assertion made.
TIMED_OUT = ("MutationTimeoutException", "after a timeout kill", "hard-killed")


def load_reports(pairs, root):
    """{repo-relative path: {"source": text, "mutants": [...]}} over every report."""
    out = {}
    for pair in pairs:
        project_dir, report = pair.split("=", 1)
        for path, entry in json.loads(Path(report).read_text())["files"].items():
            try:
                name = Path(path).relative_to(Path(root).resolve() / project_dir).as_posix()
            except ValueError:
                continue
            out[f"{project_dir}/{name}"] = {"source": entry["source"], "mutants": entry["mutants"]}
    return out


def load_accepted(path):
    if path is None or not Path(path).exists():
        return {}
    return json.loads(Path(path).read_text())["files"]


def unkilled_of(name, file, accepted):
    """(unaccepted unkilled mutants of one file, accepted entries that matched nothing)."""
    lines = file["source"].split("\n")
    open_entries = list(accepted.get(name, []))
    def take(m):
        key = (m["mutatorName"], squash(original_text(lines, m["location"])), squash(m["replacement"]))
        hit = next((e for e in open_entries if (e["mutator"], squash(e["original"]), squash(e["replacement"])) == key), None)
        if hit is not None:
            open_entries.remove(hit)
        return hit is not None

    unkilled = sorted((m for m in file["mutants"] if m["status"] in UNKILLED), key=lambda m: m["location"]["start"]["line"])
    left = [m for m in unkilled if not take(m)]
    for m in file["mutants"]:
        if m["status"] == "Killed" and any(mark in m.get("statusReason", "") for mark in TIMED_OUT):
            take(m)
    return left, open_entries


def result(files, accepted=None):
    accepted = accepted or {}
    counted = {n: f for n, f in files.items() if any(m["status"] in COUNTED for m in f["mutants"])}
    out = {}
    for n, f in sorted(counted.items()):
        left, stale = unkilled_of(n, f, accepted)
        out[n] = {"unkilled": len(left)}
        if stale:
            out[n]["stale_accepted"] = len(stale)
    return {"files": out}


def merge(base, again):
    """base with the files of a repeat run replacing their first-run values."""
    return {"files": {**base["files"], **again["files"]}}


def original_text(lines, location):
    start, end = location["start"], location["end"]
    if start["line"] == end["line"]:
        return lines[start["line"] - 1][start["column"] - 1:end["column"] - 1]
    first = lines[start["line"] - 1][start["column"] - 1:]
    last = lines[end["line"] - 1][:end["column"] - 1]
    return " ".join([first, *lines[start["line"]:end["line"] - 1], last])


def squash(text):
    return " ".join(text.split())


def detail(files, names, accepted=None):
    out = []
    for name in names:
        if name not in files:
            continue
        unkilled, stale = unkilled_of(name, files[name], accepted or {})
        unkilled.sort(key=lambda m: (m["location"]["start"]["line"], m["location"]["start"]["column"]))
        out.append(f"{name}: {len(unkilled)} surviving, uncovered or timed-out mutants")
        lines = files[name]["source"].split("\n")
        for m in unkilled:
            at = m["location"]["start"]
            was = squash(original_text(lines, m["location"]))
            out.append(f"  {name}:{at['line']}  {m['status']}  {m['mutatorName']}  {was!r} -> {squash(m['replacement'])!r}")
        for e in stale:
            out.append(f"  {name}: stale accepted entry (no such unkilled mutant now; remove it): {e['mutator']} {e['original']!r} -> {e['replacement']!r}")
    return out


def mutant(status, line, column, end_column, mutator="Equality", replacement="x"):
    where = {"line": line, "column": column}
    return {
        "status": status,
        "mutatorName": mutator,
        "replacement": replacement,
        "location": {"start": where, "end": {"line": line, "column": end_column}},
    }


def self_test():
    with tempfile.TemporaryDirectory() as tmp:
        report = f"{tmp}/report.json"
        source = ["first line", "  if (a >= b)", "tail", "x"]
        text = "\n".join(source)
        Path(report).write_text(json.dumps({"files": {
            f"{tmp}/src/P/Sub/A.cs": {"source": text, "mutants": [
                mutant("Killed", 1, 1, 2), mutant("Survived", 2, 7, 13), mutant("NoCoverage", 3, 1, 5),
                mutant("Timeout", 1, 1, 2), mutant("CompileError", 1, 1, 2), mutant("Ignored", 1, 1, 2),
            ]},
            f"{tmp}/src/P/B.cs": {"source": text, "mutants": [mutant("Killed", 1, 1, 2), mutant("Survived", 1, 1, 2)]},
            f"{tmp}/src/P/OnlyIgnored.cs": {"source": text, "mutants": [mutant("Ignored", 1, 1, 2), mutant("CompileError", 1, 1, 2)]},
            f"{tmp}/build/Linked.cs": {"source": text, "mutants": [mutant("Survived", 1, 1, 2)]},
        }}))
        one = load_reports([f"src/P={report}"], tmp)
        # Files outside the project directory are dropped; a file with no testable
        # mutant is not listed; the count is surviving, uncovered and timed out.
        assert result(one) == {"files": {"src/P/B.cs": {"unkilled": 1}, "src/P/Sub/A.cs": {"unkilled": 3}}}, result(one)
        assert load_reports([f"src/Q={report}"], tmp) == {}
        shown = detail(one, ["src/P/Sub/A.cs"])
        assert shown[0] == "src/P/Sub/A.cs: 3 surviving, uncovered or timed-out mutants", shown
        assert shown[1] == "  src/P/Sub/A.cs:1  Timeout  Equality  'f' -> 'x'", shown
        assert shown[2] == "  src/P/Sub/A.cs:2  Survived  Equality  'a >= b' -> 'x'", shown
        assert shown[3] == "  src/P/Sub/A.cs:3  NoCoverage  Equality  'tail' -> 'x'", shown
        accepted = {"src/P/Sub/A.cs": [
            {"mutator": "Equality", "original": "a  >= b", "replacement": "x", "reason": "equivalent"},
            {"mutator": "Equality", "original": "gone", "replacement": "x", "reason": "stale"}]}
        # An accepted mutant leaves the count wherever it sits; an entry matching nothing is stale.
        assert result(one, accepted)["files"]["src/P/Sub/A.cs"] == {"unkilled": 2, "stale_accepted": 1}, result(one, accepted)
        assert result(one, accepted)["files"]["src/P/B.cs"] == {"unkilled": 1}
        shown = detail(one, ["src/P/Sub/A.cs"], accepted)
        assert shown[0].endswith(": 2 surviving, uncovered or timed-out mutants") and "stale accepted entry" in shown[-1], shown
        slow = mutant("Killed", 2, 7, 13) | {"statusReason": "warm lane: T — MutationTimeoutException"}
        asserted = mutant("Killed", 2, 7, 13) | {"statusReason": "warm lane: T — expected 1"}
        entry = {"a.cs": [{"mutator": "Equality", "original": "a >= b", "replacement": "x", "reason": "equivalent"}]}
        # A timed-out kill keeps its entry; a kill by a test leaves the entry stale.
        assert unkilled_of("a.cs", {"source": text, "mutants": [slow]}, entry) == ([], [])
        assert unkilled_of("a.cs", {"source": text, "mutants": [asserted]}, entry) == ([], entry["a.cs"])
        spanning = {"start": {"line": 2, "column": 3}, "end": {"line": 3, "column": 3}}
        assert squash(original_text(source, spanning)) == "if (a >= b) ta"
    first = {"files": {"a.cs": {"unkilled": 5}, "b.cs": {"unkilled": 1}}}
    again = {"files": {"a.cs": {"unkilled": 3}}}
    assert merge(first, again) == {"files": {"a.cs": {"unkilled": 3}, "b.cs": {"unkilled": 1}}}
    print("mutation-result self-test passed (statuses counted, paths joined, original text read)")
    return 0


def main(argv):
    if argv == ["--self-test"]:
        return self_test()
    accepted = {}
    if len(argv) >= 3 and argv[1] == "--accepted" and argv[0] in ("result", "detail"):
        accepted = load_accepted(argv[2])
        argv = [argv[0], *argv[3:]]
    if len(argv) >= 2 and argv[0] == "result":
        print(json.dumps(result(load_reports(argv[1:], "."), accepted), indent=2))
        return 0
    if len(argv) == 3 and argv[0] == "merge":
        loaded = [json.loads(Path(a).read_text()) for a in argv[1:]]
        print(json.dumps(merge(*loaded), indent=2))
        return 0
    if len(argv) >= 4 and argv[0] == "detail" and "--" in argv:
        split = argv.index("--")
        print("\n".join(detail(load_reports(argv[split + 1:], "."), argv[1:split], accepted)))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
