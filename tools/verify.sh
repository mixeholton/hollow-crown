#!/usr/bin/env bash
# Runs every check that exists and that this machine can run. Exit 0 = all ran checks passed.
set -u
here="$(cd "$(dirname "$0")/.." && pwd)"   # repository root
fail=0
step() { printf '== %s\n' "$1"; }
skip() { printf 'SKIPPED: %s\n' "$1"; }
# tests NAME LINES SLN ARGS...: dotnet test, quiet; prints the last LINES lines and, above them, every failed test by
# name with the first lines of its message (a quiet log's tail alone lost which test failed once). The whole log stays
# in sim/artifacts/verify/NAME.log.
tests() {
  local name="$1" lines="$2" sln="$3" out rc; shift 3
  mkdir -p "$here/sim/artifacts/verify"; out="$here/sim/artifacts/verify/$name.log"
  dotnet test "$sln" --nologo -v q --logger "console;verbosity=minimal" "$@" >"$out" 2>&1; rc=$?
  grep -A6 -E '^[[:space:]]*Failed [A-Za-z_]' "$out" | grep -v -E '^[[:space:]]*(at |--$)' | head -60
  tail -n "$lines" "$out"
  [ "$rc" -eq 0 ] || echo "(whole log: sim/artifacts/verify/$name.log)"
  return "$rc"
}

step "progress file"
grep -q '^Current milestone:' "$here/docs/PROGRESS.md" && echo "ok" || { echo "PROGRESS.md missing 'Current milestone:'"; fail=1; }

step "sim build + tests"
sln=$(find "$here" -maxdepth 3 \( -name '*.sln' -o -name '*.slnx' \) 2>/dev/null | head -1)
if [ -z "$sln" ]; then skip "no .NET solution yet (M1)"
elif ! command -v dotnet >/dev/null; then skip "dotnet not installed"; fail=1
else tests tests 15 "$sln" --filter "TestCategory!=FullMatch" || fail=1
fi

step "full bot matches (Release: 1v1, 3v3, 5v5 to a winner, replay)"
if [ -n "$sln" ] && command -v dotnet >/dev/null; then
  tests full-matches 5 "$sln" -c Release --filter "TestCategory=FullMatch" || fail=1
fi

step "bot soak"
harness=$(find "$here" -maxdepth 3 -type d -name 'HollowCrown.Harness' | head -1)
if [ -z "$harness" ]; then skip "no harness yet (M4)"
elif command -v dotnet >/dev/null; then dotnet run --project "$harness" -c Release -- soak --matches "${SOAK_MATCHES:-20}" 2>&1 | tail -15; [ "${PIPESTATUS[0]}" -eq 0 ] || fail=1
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
  up="$(dirname "$(dirname "$proj")")"
  for p in EditMode PlayMode; do
    "$UNITY_PATH" -batchmode -nographics -projectPath "$up" -runTests -testPlatform $p -testResults "/tmp/unity-$p.xml" -logFile - >/dev/null 2>&1 || { echo "Unity $p tests failed"; fail=1; }
  done
fi

[ $fail -eq 0 ] && echo "VERIFY: PASS" || echo "VERIFY: FAIL"
exit $fail
