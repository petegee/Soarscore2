#!/usr/bin/env python3
"""Per-file ratchet shared by the complexity and duplication gates.

A result file and a baseline file share one shape:
    {"files": {"<repo-relative path>": {"<metric>": <int>, ...}, ...}}

    ratchet.py RESULT BASELINE                          check
    ratchet.py RESULT BASELINE --update-baseline        lower values, add new files
    ratchet.py RESULT BASELINE --accept-regression FILE raise FILE to its current values
    ratchet.py --self-test

Options, combinable with any action:
    --fail-unlisted     a file absent from the baseline fails on any value above 0
    --scope LISTFILE    only the files named in LISTFILE (one per line) are checked;
                        --update-baseline and --accept-regression leave every
                        other baseline entry as it is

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


def regressions(result, baseline, fail_unlisted=False):
    """(file, metric, current, baselined) for every value above its baseline.
    A file or metric absent from the baseline passes, unless fail_unlisted
    holds it to a baseline of 0."""
    found = []
    for name, metrics in sorted(result.items()):
        for metric, value in sorted(metrics.items()):
            was = baseline.get(name, {}).get(metric)
            if was is None and fail_unlisted:
                was = 0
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


def split_options(flags):
    """(fail_unlisted, scope_path, remaining flags); scope_path is None if absent."""
    fail_unlisted = "--fail-unlisted" in flags
    rest = [f for f in flags if f != "--fail-unlisted"]
    if "--scope" not in rest:
        return fail_unlisted, None, rest
    at = rest.index("--scope")
    if at + 1 >= len(rest):
        return fail_unlisted, "", rest
    return fail_unlisted, rest[at + 1], rest[:at] + rest[at + 2:]


def run(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    result = load(argv[0])
    path = argv[1]
    fail_unlisted, scope_path, flags = split_options(argv[2:])
    if scope_path == "":
        print(__doc__)
        return 2
    full = load(path) if Path(path).exists() else {}
    baseline = full
    if scope_path is not None:
        scope = set(Path(scope_path).read_text().split())
        baseline = {name: v for name, v in full.items() if name in scope}
    if flags == ["--update-baseline"]:
        save(path, updated(result, baseline) if scope_path is None else {**full, **updated(result, baseline)})
        print(f"baseline updated: {len(result)} files")
        return 0
    if len(flags) == 2 and flags[0] == "--accept-regression":
        if flags[1] not in result:
            print(f"no such file in the result: {flags[1]}")
            return 2
        save(path, accepted(result, full, flags[1]))
        print(f"accepted current values for {flags[1]}")
        return 0
    if flags:
        print(__doc__)
        return 2
    worse = regressions(result, baseline, fail_unlisted)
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
    # Opt-in: an unlisted file with any value fails; a listed one is unchanged.
    assert regressions({"new.cs": {"x": 1}}, base, fail_unlisted=True) == [("new.cs", "x", 1, 0)]
    assert regressions({"new.cs": {"x": 0}}, base, fail_unlisted=True) == []
    assert regressions({"a.cs": {"x": 5, "y": 10}}, base, fail_unlisted=True) == []

    with tempfile.TemporaryDirectory() as tmp:
        result_path, baseline_path, scope_path = f"{tmp}/result.json", f"{tmp}/baseline.json", f"{tmp}/scope.txt"
        save(baseline_path, base)
        save(result_path, {"new.cs": {"x": 1, "y": 0}})
        assert run([result_path, baseline_path]) == 0
        assert run([result_path, baseline_path, "--fail-unlisted"]) == 1
        assert run([result_path, baseline_path, "--fail-unlisted", "--scope"]) == 2
        # A scoped check ignores baselined files outside the scope, even ones that
        # are on disk with no result (this script's own file stands in for one).
        save(baseline_path, {"build/ratchet.py": {"x": 1}, "new.cs": {"x": 0, "y": 0}})
        Path(scope_path).write_text("new.cs\n")
        assert run([result_path, baseline_path, "--fail-unlisted"]) == 1
        assert run([result_path, baseline_path, "--fail-unlisted", "--scope", scope_path]) == 1
        # A scoped update merges: out-of-scope entries survive untouched.
        save(result_path, {"new.cs": {"x": 0, "y": 0}})
        assert run([result_path, baseline_path, "--update-baseline", "--scope", scope_path]) == 0
        assert load(baseline_path) == {"build/ratchet.py": {"x": 1}, "new.cs": {"x": 0, "y": 0}}
        # Without the scope, the same result leaves the out-of-scope file unmeasured.
        assert run([result_path, baseline_path]) == 1
        assert run([result_path, baseline_path, "--scope", scope_path]) == 0
        save(result_path, {"new.cs": {"x": 3, "y": 0}})
        assert run([result_path, baseline_path, "--accept-regression", "new.cs", "--scope", scope_path]) == 0
        assert load(baseline_path) == {"build/ratchet.py": {"x": 1}, "new.cs": {"x": 3, "y": 0}}
    print("ratchet self-test passed")
    return 0


if __name__ == "__main__":
    sys.exit(self_test() if sys.argv[1:] == ["--self-test"] else run(sys.argv[1:]))
