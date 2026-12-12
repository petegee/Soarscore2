#!/usr/bin/env python3
"""Turns Stryker JSON reports into the ratchet's result shape, and explains failures.

    mutation-result.py result  PROJECTDIR=REPORT...   {"files": {path: {"unkilled": n}}}
    mutation-result.py detail  FILE... -- PROJECTDIR=REPORT...   the unkilled mutants of FILE
    mutation-result.py files   PROJECTDIR=REPORT...   one mutated path per line
    mutation-result.py --self-test

PROJECTDIR is a repository-relative project directory; only report files
under it count (a project also compiles linked files from elsewhere). Report
paths are absolute. The metric is surviving plus uncovered mutants per file;
every file with at least one testable mutant is listed, at 0 when all are killed.
"""
import json
import sys
import tempfile
from pathlib import Path

UNKILLED = ("Survived", "NoCoverage")
COUNTED = UNKILLED + ("Killed", "Timeout")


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


def result(files):
    counted = {n: f["mutants"] for n, f in files.items() if any(m["status"] in COUNTED for m in f["mutants"])}
    return {"files": {n: {"unkilled": sum(m["status"] in UNKILLED for m in ms)} for n, ms in sorted(counted.items())}}


def original_text(lines, location):
    start, end = location["start"], location["end"]
    if start["line"] == end["line"]:
        return lines[start["line"] - 1][start["column"] - 1:end["column"] - 1]
    first = lines[start["line"] - 1][start["column"] - 1:]
    last = lines[end["line"] - 1][:end["column"] - 1]
    return " ".join([first, *lines[start["line"]:end["line"] - 1], last])


def squash(text):
    return " ".join(text.split())


def detail(files, names):
    out = []
    for name in names:
        unkilled = sorted(
            (m for m in files.get(name, {"mutants": []})["mutants"] if m["status"] in UNKILLED),
            key=lambda m: (m["location"]["start"]["line"], m["location"]["start"]["column"]),
        )
        out.append(f"{name}: {len(unkilled)} surviving or uncovered mutants")
        lines = files[name]["source"].split("\n") if unkilled else []
        for m in unkilled:
            at = m["location"]["start"]
            was = squash(original_text(lines, m["location"]))
            out.append(f"  {name}:{at['line']}  {m['status']}  {m['mutatorName']}  {was!r} -> {squash(m['replacement'])!r}")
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
        # mutant is not listed; the count is surviving plus uncovered.
        assert result(one) == {"files": {"src/P/B.cs": {"unkilled": 1}, "src/P/Sub/A.cs": {"unkilled": 2}}}, result(one)
        assert load_reports([f"src/Q={report}"], tmp) == {}
        shown = detail(one, ["src/P/Sub/A.cs"])
        assert shown[0] == "src/P/Sub/A.cs: 2 surviving or uncovered mutants", shown
        assert shown[1] == "  src/P/Sub/A.cs:2  Survived  Equality  'a >= b' -> 'x'", shown
        assert shown[2] == "  src/P/Sub/A.cs:3  NoCoverage  Equality  'tail' -> 'x'", shown
        spanning = {"start": {"line": 2, "column": 3}, "end": {"line": 3, "column": 3}}
        assert squash(original_text(source, spanning)) == "if (a >= b) ta"
    print("mutation-result self-test passed (statuses counted, paths joined, original text read)")
    return 0


def main(argv):
    if argv == ["--self-test"]:
        return self_test()
    if len(argv) >= 2 and argv[0] == "result":
        print(json.dumps(result(load_reports(argv[1:], ".")), indent=2))
        return 0
    if len(argv) >= 2 and argv[0] == "files":
        print("\n".join(sorted(result(load_reports(argv[1:], "."))["files"])))
        return 0
    if len(argv) >= 4 and argv[0] == "detail" and "--" in argv:
        split = argv.index("--")
        print("\n".join(detail(load_reports(argv[split + 1:], "."), argv[1:split])))
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
