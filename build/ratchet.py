#!/usr/bin/env python3
"""Per-file ratchet shared by the complexity and duplication gates.

A result file and a baseline file share one shape:
    {"files": {"<repo-relative path>": {"<metric>": <int>, ...}, ...}}

    ratchet.py RESULT BASELINE                          check
    ratchet.py RESULT BASELINE --update-baseline        lower values, add new files
    ratchet.py RESULT BASELINE --accept-regression FILE raise FILE to its current values
    ratchet.py --self-test

Exit 0 passes, 1 fails (a value above its baseline, or a baselined file on disk
with no result), 2 is a usage error.
"""
import json
import sys
import tempfile
from pathlib import Path


def load(path):
    return json.loads(Path(path).read_text())["files"]


def save(path, files):
    text = json.dumps({"files": dict(sorted(files.items()))}, indent=2)
    Path(path).write_text(text + "\n")


def regressions(result, baseline):
    """(file, metric, current, baselined) for every value above its baseline.
    A file or metric absent from the baseline passes."""
    found = []
    for name, metrics in sorted(result.items()):
        for metric, value in sorted(metrics.items()):
            was = baseline.get(name, {}).get(metric)
            if was is not None and value > was:
                found.append((name, metric, value, was))
    return found


def missing(result, baseline, exists):
    """Baselined files that exist on disk but have no result: a gate that stopped
    measuring a file must not pass. A baselined file that is gone is ignored."""
    return sorted(name for name in baseline if name not in result and exists(name))


def updated(result, baseline):
    """Each value becomes the lower of baseline and current; files with no
    result are dropped; new files are added at their current values."""
    out = {}
    for name, metrics in result.items():
        was = baseline.get(name, {})
        out[name] = {m: min(v, was.get(m, v)) for m, v in metrics.items()}
    return out


def accepted(result, baseline, name):
    out = {k: dict(v) for k, v in baseline.items()}
    out[name] = dict(result[name])
    return out


def run(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    result, baseline = load(argv[0]), None
    path, flags = argv[1], argv[2:]
    baseline = load(path) if Path(path).exists() else {}
    if flags == ["--update-baseline"]:
        save(path, updated(result, baseline))
        print(f"baseline updated: {len(result)} files")
        return 0
    if len(flags) == 2 and flags[0] == "--accept-regression":
        if flags[1] not in result:
            print(f"no such file in the result: {flags[1]}")
            return 2
        save(path, accepted(result, baseline, flags[1]))
        print(f"accepted current values for {flags[1]}")
        return 0
    if flags:
        print(__doc__)
        return 2
    worse = regressions(result, baseline)
    for name, metric, now, was in worse:
        print(f"WORSE  {name}  {metric}: {now} (baseline {was})")
    unmeasured = missing(result, baseline, lambda name: Path(name).exists())
    for name in unmeasured:
        print(f"UNMEASURED  {name}: baselined and on disk, but absent from the result")
    if worse or unmeasured:
        print("Ratchet FAILED. Fix the file, or record the decision with --accept-regression <file>.")
        return 1
    print(f"Ratchet passed ({len(result)} files).")
    return 0


def self_test():
    base = {"a.cs": {"x": 5, "y": 10}, "gone.cs": {"x": 1, "y": 1}}

    assert regressions({"a.cs": {"x": 5, "y": 10}}, base) == []
    assert regressions({"a.cs": {"x": 4, "y": 9}}, base) == []
    assert regressions({"a.cs": {"x": 6, "y": 10}}, base) == [("a.cs", "x", 6, 5)]
    assert regressions({"a.cs": {"x": 5, "y": 11}}, base) == [("a.cs", "y", 11, 10)]
    # A file not in the baseline passes; so does a baseline entry with no file.
    assert regressions({"new.cs": {"x": 999, "y": 999}}, base) == []

    # A baselined file still on disk but absent from the result fails; a deleted one does not.
    assert missing({"a.cs": {"x": 1}}, base, lambda name: name == "gone.cs") == ["gone.cs"]
    assert missing({"a.cs": {"x": 1}}, base, lambda name: False) == []
    assert missing({"a.cs": {"x": 1}, "gone.cs": {"x": 1}}, base, lambda name: True) == []

    # Update lowers, never raises, adds new files and drops files with no result.
    after = updated({"a.cs": {"x": 3, "y": 12}, "new.cs": {"x": 7, "y": 8}}, base)
    assert after == {"a.cs": {"x": 3, "y": 10}, "new.cs": {"x": 7, "y": 8}}
    assert regressions({"a.cs": {"x": 3, "y": 12}}, after) == [("a.cs", "y", 12, 10)]

    # Accepting a regression sets one file to its current values and touches no other.
    raised = accepted({"a.cs": {"x": 9, "y": 20}}, base, "a.cs")
    assert raised["a.cs"] == {"x": 9, "y": 20} and raised["gone.cs"] == {"x": 1, "y": 1}

    with tempfile.TemporaryDirectory() as tmp:
        result_path, baseline_path = f"{tmp}/result.json", f"{tmp}/baseline.json"
        save(baseline_path, base)
        save(result_path, {"a.cs": {"x": 6, "y": 10}})
        assert run([result_path, baseline_path]) == 1
        assert run([result_path, baseline_path, "--update-baseline"]) == 0
        assert run([result_path, baseline_path]) == 1
        assert run([result_path, baseline_path, "--accept-regression", "nope.cs"]) == 2
        assert run([result_path, baseline_path, "--accept-regression", "a.cs"]) == 0
        assert run([result_path, baseline_path]) == 0
        assert load(baseline_path) == {"a.cs": {"x": 6, "y": 10}}
    print("ratchet self-test passed")
    return 0


if __name__ == "__main__":
    sys.exit(self_test() if sys.argv[1:] == ["--self-test"] else run(sys.argv[1:]))
