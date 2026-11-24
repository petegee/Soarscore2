#!/usr/bin/env python3
"""Helpers for the duplication gate.

    cpd-result.py files REPO_ROOT                     list the .cs files CPD reads
    cpd-result.py result REPORT.xml REPO_ROOT LOG     PMD report -> ratchet result file
    cpd-result.py --self-test

`files` selects the same files as tools/Soarscore.CodeMetrics: no tests, bin, obj or
graphify-out folder and no dot-folder, at any depth. `result` fails if the PMD log
shows a skipped file, because a skipped file is silently unmeasured.

The per-file number is "duplicates": how many duplicated-block occurrences the
file holds (one per <file> element inside a <duplication>). Every file that CPD
read is listed, with 0 when it holds none, so a fixed file lowers its baseline.
"""
import json
import os
import sys
import tempfile
import xml.etree.ElementTree as ET

NS = "{https://pmd-code.org/schema/cpd-report}"


SKIPPED_FOLDERS = {"tests", "bin", "obj", "graphify-out"}


def source_files(root):
    found = []
    for folder, dirs, names in os.walk(root):
        dirs[:] = [d for d in dirs if d not in SKIPPED_FOLDERS and not d.startswith(".")]
        found += [os.path.relpath(os.path.join(folder, n), root) for n in names if n.endswith(".cs")]
    return sorted(found)


def skipped_files(log_path):
    with open(log_path) as log:
        return [line.strip() for line in log if "skipping file" in line.lower()]


def counts(report_path, root):
    tree = ET.parse(report_path).getroot()
    files = {}
    for element in tree.findall(f"{NS}file"):
        files[os.path.relpath(element.get("path"), root)] = {"duplicates": 0}
    for duplication in tree.findall(f"{NS}duplication"):
        for element in duplication.findall(f"{NS}file"):
            files[os.path.relpath(element.get("path"), root)]["duplicates"] += 1
    return {"files": dict(sorted(files.items()))}


def self_test():
    report = f"""<?xml version="1.0"?>
<pmd-cpd xmlns="{NS[1:-1]}">
  <file path="/r/src/A.cs" totalNumberOfTokens="9"/>
  <file path="/r/src/B.cs" totalNumberOfTokens="9"/>
  <file path="/r/src/C.cs" totalNumberOfTokens="9"/>
  <duplication lines="3" tokens="100">
    <file path="/r/src/B.cs" line="1"/><file path="/r/src/A.cs" line="5"/>
    <codefragment><![CDATA[x]]></codefragment>
  </duplication>
  <duplication lines="3" tokens="100">
    <file path="/r/src/A.cs" line="20"/><file path="/r/src/A.cs" line="40"/>
  </duplication>
</pmd-cpd>"""
    with tempfile.TemporaryDirectory() as tmp:
        path = f"{tmp}/report.xml"
        with open(path, "w") as handle:
            handle.write(report)
        got = counts(path, "/r")
        quiet, noisy = f"{tmp}/quiet.log", f"{tmp}/noisy.log"
        open(quiet, "w").write("[WARN] something else\n")
        open(noisy, "w").write("[ERROR] Skipping file: Lexical error in file 'src/A.cs'\n")
        assert skipped_files(quiet) == []
        assert len(skipped_files(noisy)) == 1
        for name in ["src/a.cs", "src/tests/b.cs", "tests/c.cs", "src/obj/d.cs", "bin/e.cs",
                     "graphify-out/f.cs", ".claude/g.cs", "src/.hidden/h.cs", "tools/t/i.cs", "src/x.txt"]:
            os.makedirs(os.path.dirname(f"{tmp}/tree/{name}"), exist_ok=True)
            open(f"{tmp}/tree/{name}", "w").close()
        assert source_files(f"{tmp}/tree") == ["src/a.cs", "tools/t/i.cs"], source_files(f"{tmp}/tree")
    want = {"files": {"src/A.cs": {"duplicates": 3}, "src/B.cs": {"duplicates": 1}, "src/C.cs": {"duplicates": 0}}}
    assert got == want, got
    print("cpd-result self-test passed")
    return 0


def main(argv):
    if argv == ["--self-test"]:
        return self_test()
    if len(argv) == 2 and argv[0] == "files":
        print("\n".join(source_files(argv[1])))
        return 0
    if len(argv) == 4 and argv[0] == "result":
        skipped = skipped_files(argv[3])
        if skipped:
            print("\n".join(skipped))
            print("CPD skipped files it could not read; they are unmeasured. Fix the source text it cannot lex.")
            return 1
        json.dump(counts(argv[1], argv[2]), sys.stdout, indent=2)
        print()
        return 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
