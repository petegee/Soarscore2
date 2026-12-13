#!/usr/bin/env bash
# Whole-solution static analysis gate: ReSharper/Rider inspections (the Rider-only
# rules the compiler build never sees) plus every Roslyn analyser, at HINT level.
# Fails if any (rule, file) pair has MORE findings than build/inspection-baseline.json.
#   build/check-inspections.sh                  # check
#   build/check-inspections.sh --update-baseline  # accept the current findings
# Needs a prior `dotnet build`; no IDE required. Settings come from .editorconfig.
# Limit: Rider's solution-wide analysis warnings (e.g. TypeWithSuspiciousEqualityIsUsedInRecord)
# are not reported by inspectcode; those only show in Rider's Problems tab.
set -euo pipefail
cd "$(dirname "$0")/.."

mode="${1:-check}"
out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT

dotnet tool restore >/dev/null

# One inspectcode process per project, a few at a time: each process loads the whole
# solution but analyses only its own project, which is far faster than one
# solution-wide run. Without solution-wide analysis a finding depends only on its
# own project, so the shards together find what a single run finds.
mkdir "$out/shards"
grep '^Project(' Soarscore.sln | sed 's/^[^=]*= "\([^"]*\)", "[^"]*\.csproj".*/\1/' | grep -v '^Project(' |
  xargs -P "${SOARSCORE_INSPECTION_SHARDS:-6}" -I{} \
    dotnet jb inspectcode Soarscore.sln --output="$out/shards/{}.sarif" --format=Sarif \
      --severity=HINT --no-build --no-swea --verbosity=WARN --project={} > /dev/null

python3 - "$out/shards" build/inspection-baseline.json "$mode" <<'PY'
import collections, glob, json, os, sys

shards, baseline_path, mode = sys.argv[1:4]
counts = collections.Counter()
files = sorted(glob.glob(os.path.join(shards, "*.sarif")))
if not files:
    sys.exit("no inspection output was produced")
for sarif in files:
    for r in json.load(open(sarif))["runs"][0]["results"]:
        uri = r["locations"][0]["physicalLocation"]["artifactLocation"]["uri"]
        counts[f'{r["ruleId"]}|{uri}'] += 1

if mode == "--update-baseline":
    json.dump(dict(sorted(counts.items())), open(baseline_path, "w"), indent=2)
    open(baseline_path, "a").write("\n")
    print(f"baseline updated: {sum(counts.values())} findings in {len(counts)} rule/file pairs")
    sys.exit(0)

baseline = json.load(open(baseline_path))
worse = {k: (v, baseline.get(k, 0)) for k, v in counts.items() if v > baseline.get(k, 0)}
for k, (now, was) in sorted(worse.items()):
    rule, uri = k.split("|", 1)
    print(f"NEW  {rule}  {uri}  ({now} found, {was} baselined)")
better = [k for k, v in baseline.items() if counts.get(k, 0) < v]
if better:
    print(f"note: {len(better)} baselined entries have improved; run with --update-baseline to ratchet down")
if worse:
    print("Inspection gate FAILED. Fix the findings, or decide per .editorconfig (record a reason).")
    sys.exit(1)
print(f"Inspection gate passed ({sum(counts.values())} findings, all baselined).")
PY
