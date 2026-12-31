#!/usr/bin/env bash
# Unity in batch mode, on a computer with the editor (docs/BLUEPRINT.md §12; the owner's, M6):
#   tools/unity.sh setup   makes or refreshes the URP and HUD panel settings (HollowCrown.Editor.ProjectSetup)
#   tools/unity.sh test    compiles the project (the sim and the wire as local packages) and runs the EditMode tests,
#                          then the PlayMode tests: the client in its scene on a real server (needs a GPU)
#                          tools/unity.sh test EditMode, or PlayMode, runs only those
#   tools/unity.sh shot    draws the greybox scene into unity/Logs: greybox.png whole, greybox-fountain.png and
#                          greybox-middle.png as a player sees them, hud.png and shop.png with the player's panel and
#                          the shop, pictures.png every ability's and piece's picture, bars.png a fight with the bars
#                          and the minimap,
#                          score.png the scoreboard and the kill feed, model-NAME.png and model-NAME-play.png each
#                          model in all its clips, close by and as a player sees it,
#                          aim.png abilities being aimed (needs a GPU)
#                          tools/unity.sh shot choose draws choose-NAME.png alone, the page to choose a Claimant on
#   tools/unity.sh players builds Windows players (IL2CPP, Mono) into unity/Builds and plays the golden replays in
#                          each: PASS when the IL2CPP player plays them to the server's hashes (needs the VS C++ tools)
#   tools/unity.sh player  builds the IL2CPP player alone, for playing (tools/play.sh does it when needed)
# The editor is the one unity/ProjectSettings/ProjectVersion.txt names, under Unity Hub's default folder, or UNITY_PATH.
# Logs and test results go to unity/Logs (ignored by git).
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
version=$(sed -n 's/^m_EditorVersion: //p' "$root/unity/ProjectSettings/ProjectVersion.txt" | tr -d '\r')
unity=${UNITY_PATH:-"/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe"}
[ -x "$unity" ] || { echo "no Unity $version at $unity (set UNITY_PATH)"; exit 2; }
logs="$root/unity/Logs"
mkdir -p "$logs"

# A player build rewrites these (URP defaults filled in, the backend written out): they are put back afterwards, so
# they must hold no edits of the owner's before.
rewritten="unity/Assets/DefaultVolumeProfile.asset unity/Assets/HollowCrown/Settings/HollowCrownURP.asset unity/Assets/UniversalRenderPipelineGlobalSettings.asset unity/ProjectSettings/MultiplayerManager.asset unity/ProjectSettings/ProjectSettings.asset"
extra="$root/unity/ProjectSettings/Packages"
guard_settings() {
  # shellcheck disable=SC2086
  if ! git -C "$root" diff --quiet HEAD -- $rewritten; then echo "commit or stash your changes to these first (a player build rewrites them): $rewritten"; exit 2; fi
  had_extra=$([ -e "$extra" ] && echo 1 || echo 0)
  trap put_back EXIT
}
put_back() {
  # shellcheck disable=SC2086
  git -C "$root" checkout -q -- $rewritten
  [ "$had_extra" = 1 ] || rm -rf "$extra"
}
# build_player il2cpp|mono: into unity/Builds, or an exit. One that Unity calls built but that has not all it draws with
# (tools/build-whole.sh) is built once more, and is no game if that does not help.
build_player() {
  build_once "$1"
  if ! bash "$root/tools/build-whole.sh" "$logs/build-$1.log"; then
    echo "that build is not whole; once more"
    build_once "$1"
    if ! bash "$root/tools/build-whole.sh" "$logs/build-$1.log"; then
      echo "UNITY PLAYERS: FAIL (the $1 build is not whole; is another program holding files in unity/Assets?)"
      exit 1
    fi
  fi
}
build_once() {
  local method
  method=$([ "$1" = il2cpp ] && echo Il2Cpp || echo Mono)
  if ! "$unity" -batchmode -nographics -projectPath "$root/unity" -executeMethod "HollowCrown.Editor.PlayerBuilds.$method" -logFile "$logs/build-$1.log"; then
    grep -hE "Hollow Crown:|error |another Unity instance" "$logs/build-$1.log" | head -20 || true
    echo "UNITY PLAYERS: FAIL ($1 build; see unity/Logs/build-$1.log)"
    exit 1
  fi
  grep -h "Hollow Crown: built" "$logs/build-$1.log"
}

case "${1:-test}" in
  setup)
    "$unity" -batchmode -nographics -projectPath "$root/unity" -executeMethod HollowCrown.Editor.ProjectSetup.Run -quit -logFile "$logs/setup.log"
    grep -h "Hollow Crown:" "$logs/setup.log"
    echo "UNITY SETUP: PASS"
    ;;
  shot)
    # everything (ten minutes), or with "choose" the page to choose a Claimant on alone, with "walls" the raised walls,
    # with "practice" a practice match, with "saw" the two Sawyers, with "journey" recalls and passages, with "likeness" the Court Painter
    case "${2:-}" in choose) method=ShotChoosing ;; walls) method=ShotWalls ;; practice) method=ShotPractice ;; saw) method=ShotSaw ;; likeness) method=ShotLikeness ;; journey) method=ShotJourney ;; *) method=Shot ;; esac
    "$unity" -batchmode -projectPath "$root/unity" -executeMethod "HollowCrown.Editor.GreyboxScene.$method" -quit -logFile "$logs/shot.log"
    grep -h "Hollow Crown:" "$logs/shot.log"
    echo "UNITY SHOT: PASS"
    ;;
  test)
    # The client tests join the real server, run as its own process: build it first.
    dotnet build "$root/sim/HollowCrown.Server" -c Release -v q --nologo > "$logs/server-build.log" 2>&1 || { tail -20 "$logs/server-build.log"; echo "UNITY: FAIL (server build)"; exit 1; }
    attr() { echo "$run" | sed -n "s/.* $1=\"\([^\"]*\)\".*/\1/p"; }
    ok=1
    for platform in ${2:-EditMode PlayMode}; do
      name=$(echo "$platform" | tr '[:upper:]' '[:lower:]')
      results="$logs/$name-results.xml"
      rm -f "$results"
      graphics=$([ "$platform" = EditMode ] && echo -nographics || true)
      set +e
      # Only the project's own: play mode finds the Input System package's tests too.
      # shellcheck disable=SC2086
      "$unity" -batchmode $graphics -projectPath "$root/unity" -runTests -testPlatform "$platform" -assemblyNames "HollowCrown.Tests.$platform" -testResults "$results" -logFile "$logs/$name.log"
      code=$?
      set -e
      if [ ! -f "$results" ]; then
        grep -hE "error CS|error UAL|Scripts have compiler errors" "$logs/$name.log" | sort -u | head -20 || true
        echo "$name: no test results (Unity exit $code; see unity/Logs/$name.log)"
        echo "UNITY: FAIL"
        exit 1
      fi
      run=$(grep -o '<test-run [^>]*>' "$results" | head -1)
      echo "$name: $(attr passed) passed, $(attr failed) failed, $(attr skipped) skipped of $(attr total) in $(attr duration) s"
      grep -o '<test-case [^>]*result="Failed"[^>]*>' "$results" | sed -n 's/.* fullname="\([^"]*\)".*/  failed: \1/p' || true
      # No test found is no pass.
      if [ "$code" -ne 0 ] || [ "$(attr failed)" != "0" ] || [ "$(attr passed)" = "0" ]; then ok=0; fi
    done
    if [ "$ok" -eq 1 ]; then echo "UNITY: PASS"; else echo "UNITY: FAIL"; exit 1; fi
    ;;
  players)
    # The IL2CPP player is the one that must match; the Mono player's report is shown beside it.
    guard_settings
    il2cpp=1
    for backend in il2cpp mono; do
      build_player "$backend"
      report="$logs/replay-check-$backend.txt"
      rm -f "$report"
      set +e
      "$root/unity/Builds/$backend/HollowCrown.exe" -batchmode -nographics -hc-replay-check "$(cygpath -w "$report" 2>/dev/null || echo "$report")" -logFile "$logs/player-$backend.log"
      code=$?
      set -e
      [ -f "$report" ] && sed 's/^/  /' "$report" || echo "  no report (player exit $code; see unity/Logs/player-$backend.log)"
      if [ "$backend" = il2cpp ] && { [ "$code" -ne 0 ] || [ ! -f "$report" ]; }; then il2cpp=0; fi
    done
    if [ "$il2cpp" -eq 1 ]; then echo "UNITY PLAYERS: PASS (the IL2CPP player matches the server)"; else echo "UNITY PLAYERS: FAIL (the IL2CPP player does not match)"; exit 1; fi
    ;;
  player)
    guard_settings
    build_player il2cpp
    put_back
    trap - EXIT
    touch "$root/unity/Builds/il2cpp/built" # after putting back: what is newer than this is not in the build
    echo "UNITY PLAYER: PASS"
    ;;
  *)
    echo "usage: tools/unity.sh [setup|test [EditMode|PlayMode]|shot|player|players]"
    exit 2
    ;;
esac
