#!/usr/bin/env bash
# Unity in batch mode, on a computer with the editor (docs/BLUEPRINT.md §12; the owner's, M6):
#   tools/unity.sh setup   makes or refreshes the URP settings (HollowCrown.Editor.ProjectSetup)
#   tools/unity.sh test    compiles the project (the sim and the wire as local packages) and runs the EditMode tests
#   tools/unity.sh shot    draws the greybox scene through its camera into unity/Logs/greybox.png (needs a GPU)
# The editor is the one unity/ProjectSettings/ProjectVersion.txt names, under Unity Hub's default folder, or UNITY_PATH.
# Logs and test results go to unity/Logs (ignored by git).
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
version=$(sed -n 's/^m_EditorVersion: //p' "$root/unity/ProjectSettings/ProjectVersion.txt" | tr -d '\r')
unity=${UNITY_PATH:-"/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe"}
[ -x "$unity" ] || { echo "no Unity $version at $unity (set UNITY_PATH)"; exit 2; }
logs="$root/unity/Logs"
mkdir -p "$logs"

case "${1:-test}" in
  setup)
    "$unity" -batchmode -nographics -projectPath "$root/unity" -executeMethod HollowCrown.Editor.ProjectSetup.Run -quit -logFile "$logs/setup.log"
    grep -h "Hollow Crown:" "$logs/setup.log"
    echo "UNITY SETUP: PASS"
    ;;
  shot)
    "$unity" -batchmode -projectPath "$root/unity" -executeMethod HollowCrown.Editor.GreyboxScene.Shot -quit -logFile "$logs/shot.log"
    grep -h "Hollow Crown:" "$logs/shot.log"
    echo "UNITY SHOT: PASS"
    ;;
  test)
    # The client tests join the real server, run as its own process: build it first.
    dotnet build "$root/sim/HollowCrown.Server" -c Release -v q --nologo > "$logs/server-build.log" 2>&1 || { tail -20 "$logs/server-build.log"; echo "UNITY: FAIL (server build)"; exit 1; }
    results="$logs/editmode-results.xml"
    rm -f "$results"
    set +e
    "$unity" -batchmode -nographics -projectPath "$root/unity" -runTests -testPlatform EditMode -testResults "$results" -logFile "$logs/editmode.log"
    code=$?
    set -e
    if [ ! -f "$results" ]; then
      grep -hE "error CS|error UAL|Scripts have compiler errors" "$logs/editmode.log" | sort -u | head -20 || true
      echo "no test results (Unity exit $code; see unity/Logs/editmode.log)"
      echo "UNITY: FAIL"
      exit 1
    fi
    run=$(grep -o '<test-run [^>]*>' "$results" | head -1)
    attr() { echo "$run" | sed -n "s/.* $1=\"\([^\"]*\)\".*/\1/p"; }
    echo "editmode: $(attr passed) passed, $(attr failed) failed, $(attr skipped) skipped of $(attr total) in $(attr duration) s"
    grep -o '<test-case [^>]*result="Failed"[^>]*>' "$results" | sed -n 's/.* fullname="\([^"]*\)".*/  failed: \1/p' || true
    if [ "$code" -eq 0 ] && [ "$(attr failed)" = "0" ]; then echo "UNITY: PASS"; else echo "UNITY: FAIL"; exit 1; fi
    ;;
  *)
    echo "usage: tools/unity.sh [setup|test|shot]"
    exit 2
    ;;
esac
