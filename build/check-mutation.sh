#!/usr/bin/env bash
# Per-file mutation ratchet: Mutato plants small faults in Domain and Application
# source; a file's number is its surviving, uncovered and timed-out mutants not
# listed in build/mutation-accepted.json, and must not exceed
# build/mutation-baseline.json. A file with no baseline entry must have none.
#   build/check-mutation.sh --all                        # every Domain and Application file (nightly)
#   build/check-mutation.sh                              # files changed since master
#   build/check-mutation.sh --files <file>...            # exactly these files
#   build/check-mutation.sh --update-baseline            # lower values, add the mutated files
#   build/check-mutation.sh --accept-regression <file>   # raise one file's value
#   build/check-mutation.sh --self-test                  # selection, ratchet and report checks
# Each project is mutated against its own test project only. The default compares
# against origin/master (or master), including uncommitted and new files. A full
# run takes 80 to 100 minutes and needs SOARSCORE_MUTATION_TIMEOUT above its 3000 s
# default. A file that comes out worse is mutated again alone and fails only if still
# worse: heavy property tests time out under a full run's load and flip verdicts.
# Needs the .NET 10 SDK; the first run restores the pinned Mutato.
set -euo pipefail
cd "$(dirname "$0")/.."

projects=(src/Soarscore.Domain src/Soarscore.Application)

# Source files under the mutated projects among those named on stdin, one per line.
select_sources() {
  grep -E '^src/Soarscore\.(Domain|Application)/.+\.cs$' | grep -Ev '(^|/)(obj|bin)/' | sort -u || true
}

changed_sources() {
  local base
  base="$(git merge-base HEAD origin/master 2>/dev/null || git merge-base HEAD master)"
  { git diff --name-only --diff-filter=ACMR "$base" --; git ls-files --others --exclude-standard; } | select_sources
}

# Content hash of the scope files, the accepted-mutants file and the two test projects,
# tying a recorded result to the code and tests it measured.
sources_hash() {
  { xargs -r sha256sum < "$1"; sha256sum build/mutation-accepted.json
    git ls-files -co --exclude-standard tests/Soarscore.Domain.Tests tests/Soarscore.Application.Tests | xargs -r sha256sum; } \
    | sha256sum | cut -d' ' -f1
}

# Fails when a result carries stale accepted entries: the ratchet must not record them.
refuse_stale() {
  if grep -q stale_accepted "$1"; then
    echo "build/mutation-accepted.json has entries that match no mutant: remove them, then run build/check-mutation.sh again."
    return 1
  fi
}

last="$PWD/MutatoOutput/last"
case " $* " in
  *" --update-baseline "*|*" --accept-regression "*)
    [ -f "$last/result.json" ] || { echo "No earlier run: run build/check-mutation.sh first."; exit 1; }
    [ "$(sources_hash "$last/scope.txt")" = "$(cat "$last/sources.sha")" ] \
      || { echo "The mutated files, tests or accepted mutants changed since the last run: run build/check-mutation.sh again."; exit 1; }
    refuse_stale "$last/result.json" || exit 1
    exec python3 build/ratchet.py "$last/result.json" build/mutation-baseline.json --fail-unlisted --scope "$last/scope.txt" "$@" ;;
esac

if [ "${1:-}" = "--self-test" ]; then
  python3 build/ratchet.py --self-test
  python3 build/mutation-result.py --self-test
  work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
  got="$(printf '%s\n' src/Soarscore.Domain/A.cs src/Soarscore.Application/Sub/B.cs src/Soarscore.Domain/obj/C.cs \
    src/Soarscore.Api/D.cs tests/Soarscore.Domain.Tests/E.cs src/Soarscore.Domain/F.txt src/Soarscore.Domain/A.cs | select_sources)"
  [ "$got" = "$(printf 'src/Soarscore.Application/Sub/B.cs\nsrc/Soarscore.Domain/A.cs')" ] \
    || { echo "source selection wrong: $got"; exit 1; }
  git init -q "$work/r" && cd "$work/r"
  mkdir -p src/Soarscore.Domain/N src/Soarscore.Api && echo a > src/Soarscore.Domain/N/Keep.cs && echo a > src/Soarscore.Domain/N/Edit.cs
  git add . && git -c user.name=t -c user.email=t@t commit -q -m base && git branch -M master
  git switch -q -c story && echo b >> src/Soarscore.Domain/N/Edit.cs && echo b > src/Soarscore.Domain/N/New.cs && echo b > src/Soarscore.Api/Ignored.cs
  got="$(changed_sources)"
  [ "$got" = "$(printf 'src/Soarscore.Domain/N/Edit.cs\nsrc/Soarscore.Domain/N/New.cs')" ] \
    || { echo "changed-file selection wrong: $got"; exit 1; }
  mkdir build && echo '{}' > build/mutation-accepted.json
  printf 'one\n' > f.cs; printf 'f.cs\n' > scope.txt; first="$(sources_hash scope.txt)"
  printf 'two\n' > f.cs
  [ "$first" != "$(sources_hash scope.txt)" ] || { echo "source hash ignores content"; exit 1; }
  printf 'one\n' > f.cs; [ "$first" = "$(sources_hash scope.txt)" ] || { echo "source hash unstable"; exit 1; }
  echo '{"files": {}}' > build/mutation-accepted.json
  [ "$first" != "$(sources_hash scope.txt)" ] || { echo "source hash ignores the accepted file"; exit 1; }
  mkdir -p tests/Soarscore.Domain.Tests && echo t > tests/Soarscore.Domain.Tests/T.cs; withtest="$(sources_hash scope.txt)"
  echo u > tests/Soarscore.Domain.Tests/T.cs
  [ "$withtest" != "$(sources_hash scope.txt)" ] || { echo "source hash ignores the tests"; exit 1; }
  echo '{"files": {"a.cs": {"unkilled": 0}}}' > ok.json; echo '{"files": {"a.cs": {"unkilled": 0, "stale_accepted": 1}}}' > stale.json
  refuse_stale ok.json || { echo "refuse_stale rejected a clean result"; exit 1; }
  ! refuse_stale stale.json > /dev/null || { echo "refuse_stale passed a stale result"; exit 1; }
  echo "mutation gate self-test passed (selection, ratchet and report parsing)"
  exit 0
fi

files=()
if [ "${1:-}" = "--all" ]; then
  shift
  mapfile -t files < <(git ls-files 'src/Soarscore.Domain/*.cs' 'src/Soarscore.Application/*.cs' | select_sources)
elif [ "${1:-}" = "--files" ]; then
  shift
  while [ $# -gt 0 ] && [[ "$1" != --* ]]; do files+=("$1"); shift; done
  mapfile -t files < <(printf '%s\n' "${files[@]}" | select_sources)
else
  mapfile -t files < <(changed_sources)
fi
if [ $# -gt 0 ]; then echo "unknown argument: $1 (see the header of this script)" >&2; exit 2; fi
if [ ${#files[@]} -eq 0 ]; then
  echo "No Domain or Application source changed: nothing to mutate."
  exit 0
fi

dotnet tool restore > /dev/null
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
printf '%s\n' "${files[@]}" > "$work/scope.txt"
echo "Mutating ${#files[@]} file(s):"; sed 's/^/  /' "$work/scope.txt"

# One fixed seed and one thread: a random seed lets a failing property kill any mutant.
# Left out: test classes that stall the coverage pass or assert timing.
excluded=PhaseDrawTimingTests,F3BSeedMinimumAndPenaltyTests,F3KSeedMinimumTimingTests
limit="${SOARSCORE_MUTATION_TIMEOUT:-3000}" # seconds, per project

# mutate <output dir> <file>...: mutates the files per project into <output dir>/<project>
# and sets reports to the PROJECTDIR=REPORT pairs.
mutate() {
  local root="$1"; shift
  local project f name out files_arg
  local -a globs
  reports=()
  for project in "${projects[@]}"; do
    globs=()
    for f in "$@"; do
      case "$f" in "$project"/*) globs+=("**/${f#"$project"/}");; esac
    done
    [ ${#globs[@]} -gt 0 ] || continue
    name="$(basename "$project")"
    out="$root/$name"
    rm -rf "$out"; mkdir -p "$out"
    files_arg="$(IFS=,; echo "${globs[*]}")"
    CsCheck_Threads=1 CsCheck_Seed=0N0XIzNsQ0O2 timeout "$limit" dotnet tool run mutato -- \
      --project "$project/$name.csproj" --test-project "tests/$name.Tests/$name.Tests.csproj" \
      --files "$files_arg" --exclude-test-class "$excluded" --no-history --plain \
      --json "$out/mutation-report.json" --html "$out/mutation-report.html" \
      || { echo "Mutato failed or ran over ${limit}s for $project"; exit 1; }
    [ -f "$out/mutation-report.json" ] || { echo "No report from $project"; exit 1; }
    reports+=("$project=$out/mutation-report.json")
    echo "HTML report: $out/mutation-report.html"
  done
}

mutate "$PWD/MutatoOutput" "${files[@]}"

python3 build/mutation-result.py result --accepted build/mutation-accepted.json "${reports[@]}" > "$work/result.json"
mkdir -p "$last"
cp "$work/result.json" "$last/result.json"; cp "$work/scope.txt" "$last/scope.txt"
sources_hash "$work/scope.txt" > "$last/sources.sha"
set +e
python3 build/ratchet.py "$work/result.json" build/mutation-baseline.json --fail-unlisted --scope "$work/scope.txt" | tee "$work/ratchet.txt"
status=${PIPESTATUS[0]}
set -e

if [ $status -eq 1 ]; then
  mapfile -t worse < <(awk '$1 == "WORSE" {print $2}' "$work/ratchet.txt" | sort -u)
  if [ ${#worse[@]} -gt 0 ]; then
    echo "Mutating ${#worse[@]} worse file(s) again, alone:"; printf '  %s\n' "${worse[@]}"
    mutate "$PWD/MutatoOutput/confirm" "${worse[@]}"
    python3 build/mutation-result.py result --accepted build/mutation-accepted.json "${reports[@]}" > "$work/confirm.json"
    python3 build/mutation-result.py merge "$work/result.json" "$work/confirm.json" > "$work/merged.json"
    mv "$work/merged.json" "$work/result.json"; cp "$work/result.json" "$last/result.json"
    echo "--- result after the repeat run ---"
    set +e
    python3 build/ratchet.py "$work/result.json" build/mutation-baseline.json --fail-unlisted --scope "$work/scope.txt"
    status=$?
    set -e
  fi
fi
if [ $status -eq 1 ]; then
  # shellcheck disable=SC2046
  python3 build/mutation-result.py detail --accepted build/mutation-accepted.json $(cat "$work/scope.txt") -- "${reports[@]}"
fi
exit $status
