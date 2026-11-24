#!/usr/bin/env bash
# Per-file complexity ratchet: for every .cs file outside tests/, the cyclomatic
# complexity of its worst member and its non-blank line count (measured by
# tools/Soarscore.CodeMetrics) must not exceed build/complexity-baseline.json.
#   build/check-complexity.sh                              # check
#   build/check-complexity.sh --update-baseline            # lower values, add new files
#   build/check-complexity.sh --accept-regression <file>   # raise one file's values
#   build/check-complexity.sh --self-test                  # ratchet logic and tool checks
# Needs only the .NET SDK; it parses source and needs no prior build.
set -euo pipefail
cd "$(dirname "$0")/.."

tool=(dotnet run --project tools/Soarscore.CodeMetrics --configuration Release --)
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

if [ "${1:-}" = "--self-test" ]; then
  python3 build/ratchet.py --self-test
  mkdir -p "$work/tree/src" "$work/tree/tests"
  printf 'class A\n{\n    int M(bool a, bool b, int[] xs)\n    {\n\n        if (a && b)\n        {\n            foreach (var x in xs) { return x; }\n        }\n        return 0;\n    }\n}\n' > "$work/tree/src/A.cs"
  printf 'class B { void M(bool a) { if (a) { } } }\n' > "$work/tree/tests/B.cs"
  for skipped in src/tests src/obj bin graphify-out .claude src/.hidden; do
    mkdir -p "$work/tree/$skipped"
    printf 'class Z { }\n' > "$work/tree/$skipped/Z.cs"
  done
  "${tool[@]}" "$work/tree" > "$work/one.json"
  "${tool[@]}" "$work/tree" > "$work/two.json"
  cmp "$work/one.json" "$work/two.json"
  python3 build/cpd-result.py files "$work/tree" > "$work/cpd-files.txt"
  python3 - "$work/one.json" "$work/cpd-files.txt" <<'PY'
import json, sys
files = json.load(open(sys.argv[1]))["files"]
# The duplication gate reads exactly the files the metrics tool measures.
assert sorted(files) == open(sys.argv[2]).read().split(), (sorted(files), open(sys.argv[2]).read())
# if, &&, foreach: 1 + 3; the blank line is not counted.
assert files == {"src/A.cs": {"cyclomatic": 4, "lines": 11}}, files
print("metrics tool self-test passed (tests/ excluded, counts right, two runs identical)")
PY
  exit 0
fi

"${tool[@]}" . > "$work/result.json"
python3 build/ratchet.py "$work/result.json" build/complexity-baseline.json "$@"
