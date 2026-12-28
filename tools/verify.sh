#!/usr/bin/env bash
# Runs every check that exists and that this machine can run. Exit 0 = all ran checks passed.
set -u
here="$(cd "$(dirname "$0")/.." && pwd)"   # repository root
fail=0
step() { printf '== %s\n' "$1"; }
skip() { printf 'SKIPPED: %s\n' "$1"; }
# tests NAME SLN ARGS...: dotnet test, quiet; prints every failed test by name with the first lines of its message (a
# quiet log's tail alone lost which test failed once), then the summary, or the log's end without one. The log stays
# in sim/artifacts/verify/NAME.log.
tests() {
  local name="$1" sln="$2" out rc; shift 2
  mkdir -p "$here/sim/artifacts/verify"; out="$here/sim/artifacts/verify/$name.log"
  dotnet test "$sln" --nologo -v q --logger "console;verbosity=minimal" "$@" >"$out" 2>&1; rc=$?
  grep -A6 -E '^[[:space:]]*Failed [A-Za-z_]' "$out" | grep -v -E '^[[:space:]]*(at |--$)' | head -60
  grep -E '^(Passed|Failed)! ' "$out" || tail -n 15 "$out"
  [ "$rc" -eq 0 ] || echo "(whole log: sim/artifacts/verify/$name.log)"
  return "$rc"
}

step "progress file"
grep -q '^Current milestone:' "$here/docs/PROGRESS.md" && echo "ok" || { echo "PROGRESS.md missing 'Current milestone:'"; fail=1; }

# The tests in five parts, each its own process, as many at once as there are cores (a part is mostly one core's work).
# Each pair of filters is a condition and its opposite, so a new test always falls in exactly one part. Servers in
# tests take a free port from the system, so parts never share one. The soak runs alone after them: it times ticks.
parts=(
  "unit-client|Debug|TestCategory!=FullMatch&FullyQualifiedName~.Tests.Client."
  "unit-rest|Debug|TestCategory!=FullMatch&FullyQualifiedName!~.Tests.Client."
  "full-chaos|Release|TestCategory=FullMatch&FullyQualifiedName~.Tests.Client.ChaosTests"
  "full-client|Release|TestCategory=FullMatch&FullyQualifiedName~.Tests.Client.&FullyQualifiedName!~.Tests.Client.ChaosTests"
  "full-rest|Release|TestCategory=FullMatch&FullyQualifiedName!~.Tests.Client."
)
step "sim build (Debug, Release)"
sln=$(find "$here" -maxdepth 3 \( -name '*.sln' -o -name '*.slnx' \) 2>/dev/null | head -1)
built=0
if [ -z "$sln" ]; then skip "no .NET solution yet (M1)"
elif ! command -v dotnet >/dev/null; then skip "dotnet not installed"; fail=1
elif dotnet build "$sln" --nologo -v q 2>&1 | tail -15 && [ "${PIPESTATUS[0]}" -eq 0 ] &&
     dotnet build "$sln" -c Release --nologo -v q 2>&1 | tail -15 && [ "${PIPESTATUS[0]}" -eq 0 ]; then built=1
else fail=1
fi

if [ "$built" -eq 1 ]; then
  step "sim tests, and full bot matches in Release (1v1, 3v3, 5v5 to a winner, replay)"
  mkdir -p "$here/sim/artifacts/verify"
  cores=$(nproc 2>/dev/null || echo 1)
  for part in "${parts[@]}"; do
    IFS='|' read -r name config filter <<<"$part"
    while [ "$(jobs -rp | wc -l)" -ge "$cores" ]; do sleep 0.5; done
    rm -f "$here/sim/artifacts/verify/$name.rc"
    { tests "$name" "$sln" -c "$config" --no-build --filter "$filter" >"$here/sim/artifacts/verify/$name.out"; echo $? >"$here/sim/artifacts/verify/$name.rc"; } &
  done
  wait
  for part in "${parts[@]}"; do
    name="${part%%|*}"
    echo "-- $name"
    cat "$here/sim/artifacts/verify/$name.out"
    [ "$(cat "$here/sim/artifacts/verify/$name.rc" 2>/dev/null)" = 0 ] || fail=1
    # A filter that matches nothing exits 0: a part that ran no test is a failure, not a pass.
    grep -qE '^(Passed|Failed)! .*Total: +[1-9]' "$here/sim/artifacts/verify/$name.log" || { echo "$name ran no tests"; fail=1; }
  done
fi

step "the server as the game takes it in"
if [ "$built" -eq 1 ]; then
  if dotnet build "$here/sim/HollowCrown.Server" --nologo -v q -p:ForGame=true -p:ArtifactsPath="$here/sim/artifacts/for-game" >"$here/sim/artifacts/verify/for-game.log" 2>&1; then echo "ok"
  else grep -E "error" "$here/sim/artifacts/verify/for-game.log" | sort -u | head -10; fail=1; fi
fi

step "bot soak"
harness=$(find "$here" -maxdepth 3 -type d -name 'HollowCrown.Harness' | head -1)
if [ -z "$harness" ]; then skip "no harness yet (M4)"
elif command -v dotnet >/dev/null; then dotnet run --project "$harness" -c Release -- soak --matches "${SOAK_MATCHES:-20}" 2>&1 | tail -15; [ "${PIPESTATUS[0]}" -eq 0 ] || fail=1
  # The first ten play above; here everybody, the newer Claimants too.
  dotnet run --project "$harness" -c Release --no-build -- soak --roster all --matches "${SOAK_ALL:-12}" 2>&1 | tail -3; [ "${PIPESTATUS[0]}" -eq 0 ] || fail=1
fi

step "golden replays"
if [ -n "$harness" ] && command -v dotnet >/dev/null; then
  goldens=$(find "$here/replays/golden" -name '*.hcr' 2>/dev/null | sort)
  if [ -z "$goldens" ]; then skip "no golden replays yet"
  else dotnet run --project "$harness" -c Release --no-build -- replay check $goldens 2>&1 | tail -10; [ "${PIPESTATUS[0]}" -eq 0 ] || fail=1
  fi
fi

step "unity tests"
proj=$(find "$here" -maxdepth 3 -name ProjectVersion.txt -path '*ProjectSettings*' | head -1)
if [ -z "$proj" ]; then skip "no Unity project yet (M6)"
elif [ -z "${UNITY_PATH:-}" ] || [ ! -x "$UNITY_PATH" ]; then skip "UNITY_PATH not set; Unity tests not run"
else
  bash "$here/tools/unity.sh" test || fail=1
fi

[ $fail -eq 0 ] && echo "VERIFY: PASS" || echo "VERIFY: FAIL"
exit $fail
