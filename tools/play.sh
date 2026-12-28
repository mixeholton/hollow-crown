#!/usr/bin/env bash
# A match on this computer, played by hand (docs/PLAYTEST.md): a server with bots in every seat but yours, and the game
# in your seat. On Windows play.cmd runs it.
#   tools/play.sh [CLAIMANT [CLAIMANT]] [--two] [--bots easy|medium|hard]
# Without a name you choose your Claimant in the game, on the whole screen, and the others are drawn from all of them;
# with --two there are two windows, one on each side, and both choose. One name: straight into the match as them. Two
# names: a window for each. Bots are easy unless told otherwise. Whoever is not in the standard line-ups takes the seat of their role. The game is built first when anything in it has changed since (about two minutes).
#   tools/play.sh --lobby [--two] [--check]   the game's start page and a server of private matches: open one against
#                           bots or for friends, or join one by its code; two windows to try both. Bots are chosen there
#   tools/play.sh --alone [--check]   the game as a player starts it who has nothing but the game: no server is started, for
#                           it brings its own; with a server.txt beside it friends meet on that one (docs/HOSTING.md)
#   tools/play.sh --practice [CLAIMANT] [--check]   alone against dummies, to try somebody: levels, gold and no cooldowns
#                           for the asking. Nothing of it is kept
#   tools/play.sh --learn [--check]   the tutorial, which is also a button on the start page
#   tools/play.sh --film [FILE] [--check]   no match but one that was played, to look at again: the newest in playtests/, or
#                           this file. Those the game keeps itself are in the game: --lobby, Your matches
#   tools/play.sh ... --bad   the same over a bad connection: 60 to 110 ms each way, and 5 of 100 messages lost
#   tools/play.sh ... --set NAME=CHOICE   with this setting in place of your own, by its name in settings.txt; again for more
#   tools/play.sh --check   plays nothing: starts the same, without a window, and saves a picture 20 s into the match
#   tools/play.sh --reports   plays nothing: lets the game make a mistake, break off and end well, and looks at what it
#                           writes down of that (docs/PLAYTEST.md)
#   tools/play.sh --measure [WIDTHxHEIGHT]   plays nothing: a staged team fight without a window, and what its frames cost;
#                           fails when a budget of docs/BLUEPRINT.md §4 is broken (docs/PERFORMANCE.md); 2560x1440
#                           unless told otherwise
# Each match leaves its replay and its logs in playtests/ (ignored by git).
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
seats=() bots=easy check=0 port=7770 choose=0 two=0 measure= lobby=0 bad=() film= sets=() practice=0 learn=0 reports=0 alone=0
usage() { sed -n '4,25p' "$root/tools/play.sh" | sed 's/^# \{0,1\}//'; exit 2; }
while [ $# -gt 0 ]; do
  case "$1" in
    --bots) [ $# -ge 2 ] || usage; bots=$2; shift 2 ;;
    --check) check=1; port=7771; shift ;;
    --two) two=1; shift ;;
    --lobby) lobby=1; shift ;;
    --alone) alone=1; shift ;;
    --practice) practice=1; shift ;;
    --learn) learn=1 lobby=1; shift ;;
    --reports) reports=1; shift ;;
    --film) film=newest; shift
      case "${1:-}" in *.hcr) film=$1; shift ;; esac ;;
    --set) [ $# -ge 2 ] || usage; sets+=("$2"); shift 2 ;;
    --bad) bad=(--latency 60-110 --loss 5); shift ;;
    --measure) check=1 port=7771 bots=hard measure=2560x1440; shift
      case "${1:-}" in [0-9]*x[0-9]*) measure=$1; shift ;; esac ;;
    -*) usage ;;
    *) seats+=("$1"); shift ;;
  esac
done
case "$bots" in easy|medium|hard) ;; *) usage ;; esac
[ ${#seats[@]} -le 2 ] || usage
[ "$two" -eq 0 ] || [ ${#seats[@]} -eq 0 ] || usage # with names there are as many windows as names
[ "$lobby" -eq 0 ] || { [ ${#seats[@]} -eq 0 ] && [ -z "$measure" ]; } || usage # who they are is chosen in the game
[ "$learn" -eq 0 ] || [ "$two$practice" = 00 ] || usage # one learns alone
[ "$practice" -eq 0 ] || { [ "$lobby" -eq 0 ] && [ -z "$measure$film" ]; } || usage # the start page has a button for it
[ "$alone" -eq 0 ] || { [ ${#seats[@]} -eq 0 ] && [ "$two$lobby$practice$reports" = 0000 ] && [ -z "$measure$film" ]; } || usage # all that is in the game
[ -z "$measure" ] || [ ${#seats[@]} -gt 0 ] || seats=(vesper)
if [ ${#seats[@]} -eq 0 ]; then
  # who they are is chosen in the game; a check chooses these by itself
  choose=1 seats=(nell)
  [ "$two" -eq 0 ] || seats=(nell quill)
fi
if [ "$film" = newest ]; then
  film=$(ls -t playtests/*.hcr 2>/dev/null | head -1 || true)
  [ -n "$film" ] || { echo "no match has been played here yet"; exit 2; }
fi
[ -z "$film" ] || [ -f "$film" ] || { echo "there is no $film"; exit 2; }
known=$(sed -n 's/.*"id": "claimant\.\([a-z]*\)".*/\1/p' content/claimants/claimants.json | tr '\n' ' ')
for seat in "${seats[@]}"; do
  case " $known" in *" ${seat,,} "*) ;; *) echo "no Claimant is called '$seat': $known"; exit 2 ;; esac
done
if [ ${#seats[@]} -eq 2 ] && [ "${seats[0],,}" = "${seats[1],,}" ]; then echo "two windows need two Claimants"; exit 2; fi

command -v dotnet >/dev/null || { echo "the .NET 10 SDK is needed: https://dotnet.microsoft.com/download"; exit 1; }
export DOTNET_ROLL_FORWARD=Major # a newer runtime will do
mkdir -p playtests
echo "building the server..."
dotnet build sim/HollowCrown.Server -c Release -v q --nologo > playtests/server-build.log 2>&1 || { tail -20 playtests/server-build.log; exit 1; }
server="$root/sim/artifacts/bin/HollowCrown.Server/release/HollowCrown.Server.dll"
game=${HC_GAME:-"$root/unity/Builds/il2cpp/HollowCrown.exe"} # another program in its place tries out this script alone
built="$root/unity/Builds/il2cpp/built"
if [ -n "${HC_GAME:-}" ]; then :
elif [ ! -x "$game" ] || [ ! -f "$built" ] || [ -n "$(find unity/Assets unity/Packages unity/ProjectSettings sim/HollowCrown.Sim sim/HollowCrown.Net sim/HollowCrown.Server sim/HollowCrown.Client content licences -type f -newer "$built" -print -quit)" ]; then
  echo "building the game (about two minutes; close Unity first if this project is open in it)..."
  bash tools/unity.sh player
fi

windows() { command -v cygpath >/dev/null && cygpath -w "$1" || echo "$1"; } # a path as the game and .NET read it
name="playtests/$(date +%Y-%m-%d_%H%M%S)"
if [ "$reports" -eq 1 ]; then # the game four times, one after another, with a folder of its own for its reports
  kept="$name.reports" code=0
  for fail in error stop quit quit; do
    round=$((${round:-0} + 1))
    timeout 60 "$game" -batchmode -logFile "$(windows "$root/$name.$round-$fail.log")" -hc-lobby "127.0.0.1:$port" -hc-reports "$(windows "$root/$kept")" -hc-fail "$fail" > /dev/null 2>&1 || true
    grep -q "^Hollow Crown: trying the reports" "$name.$round-$fail.log" || { echo "the game did not come to trying to $fail"; code=1; }
    echo "after $fail: $(cd "$kept" && ls | tr '\n' ' ')"
  done
  count() { find "$kept" -name "$1" | wc -l; }
  [ "$(count '*_error.txt') $(count '*_broke-off.txt') $(count 'running-*')" = "1 1 0" ] || { echo "there should be one of an error, one of breaking off, and no game running"; code=1; }
  grep -q "an error on purpose" "$kept"/*_error.txt || code=1
  grep -q "trying the reports: Stop" "$kept"/*_broke-off.txt || code=1
  ! grep -q "there is a report" "$name.1-error.log" || code=1
  for told in 2-stop 3-quit 4-quit; do grep -q "^Hollow Crown: there is a report to look at" "$name.$told.log" || code=1; done
  ! grep -rqi "users.${USERNAME:-$(id -un)}" "$kept" || { echo "a report has the name of whoever plays in it"; code=1; }
  if [ "$code" -eq 0 ]; then echo "REPORTS CHECK: PASS ($kept)"; else echo "REPORTS CHECK: FAIL"; exit 1; fi
  exit 0
fi
set_to=()
if [ ${#sets[@]} -gt 0 ]; then
  mkdir -p "$name.set"
  printf '%s\n' "${sets[@]}" > "$name.set/settings.txt"
  set_to=(-hc-settings "$(windows "$root/$name.set")")
fi
if [ "$alone" -eq 1 ]; then # no server: the game has one in it
  options=(-logFile "$(windows "$root/$name.alone.log")" "${set_to[@]}")
  [ "$check" -eq 0 ] || options+=(-batchmode -hc-code new -hc-choose nell -hc-picture "$(windows "$root/$name.alone.png")")
  echo "the game, as whoever has nothing but the game starts it. Alt+F4 leaves it."
  code=0
  "$game" "${options[@]}" > /dev/null || code=$?
  [ "$check" -eq 1 ] || exit "$code"
  grep -hE "Exception|^Hollow Crown: " "$name.alone.log" || code=1
  ! grep -q "Exception" "$name.alone.log" || code=1
  grep -q "^Hollow Crown: own server, .*begun with 1 in" "$name.alone.log" || code=1
  [ -f "$name.alone.png" ] && [ -f "$name.alone.home.png" ] && [ -f "$name.alone.page.png" ] || code=1
  if [ "$code" -eq 0 ]; then echo "PLAY CHECK: PASS (pictures in playtests/)"; else echo "PLAY CHECK: FAIL"; exit 1; fi
  exit 0
fi
if [ -n "$film" ]; then # no server: the game plays it again by itself
  options=(-logFile "$(windows "$root/$name.film.log")" -hc-film "$(windows "$(realpath "$film")")" "${set_to[@]}")
  [ "$check" -eq 0 ] || options+=(-batchmode -hc-picture "$(windows "$root/$name.film.png")" -hc-picture-after 60)
  echo "looking at $film. Escape: the list of your matches. Alt+F4 leaves the game."
  code=0
  "$game" "${options[@]}" > /dev/null || code=$?
  [ "$check" -eq 1 ] || exit "$code"
  grep -hE "Exception|^Hollow Crown: " "$name.film.log" || code=1
  ! grep -q "Exception" "$name.film.log" || code=1
  [ -f "$name.film.png" ] && grep -q "went another way at -1;" "$name.film.log" || code=1
  if [ "$code" -eq 0 ]; then echo "PLAY CHECK: PASS (pictures in playtests/)"; else echo "PLAY CHECK: FAIL"; exit 1; fi
  exit 0
fi
seed=$(( $(date +%s) % 100000 ))
if [ "$choose" -eq 1 ]; then who=(--choose 0) up='^choosing: '; else who=(--pick "$(IFS=,; echo "${seats[*],,}")") up='^seats: '; fi
if [ -n "$measure" ]; then kept=(--fight); elif [ "$practice" -eq 1 ]; then kept=(--practice); else kept=(--replay "$(windows "$root/$name.hcr")"); fi
serve=(--bots "$bots" --wait "${#seats[@]}" "${who[@]}" --seed "$seed" "${kept[@]}")
[ "$lobby" -eq 0 ] || serve=(--lobby 4) up='^server: private'
serve+=("${bad[@]}")
coproc SERVER { exec dotnet "$(windows "$server")" --port "$port" "${serve[@]}" --stats-every 0 --stop-on-input \
  --reports "$(windows "$root/playtests/failed")" --content "$(windows "$root/content")" > "$name.server.txt" 2>&1; }
server_pid=$SERVER_PID
exec {to_server}>&"${SERVER[1]}"
stop_server() { echo stop 2>/dev/null >&"$to_server" || true; wait "$server_pid" 2>/dev/null || true; }
trap stop_server EXIT
trap '' PIPE
for _ in $(seq 100); do grep -q "$up" "$name.server.txt" 2>/dev/null && break; kill -0 "$server_pid" 2>/dev/null || break; sleep 0.1; done
grep -q "$up" "$name.server.txt" || { cat "$name.server.txt"; echo "the server did not start: is another match running?"; exit 1; }

# where each of them sits, as the server says: "seats: brakka 1-1, mordaunt 1-2, ..."; who chooses, first on each side
places=()
[ "$choose" -eq 0 ] || places=(1-1 2-1)
for seat in "${seats[@]}"; do
  [ "$choose" -eq 0 ] || break
  place=$(tr -d '\r' < "$name.server.txt" | sed -n "s/^seats: \(.*, \)\{0,1\}${seat,,} \([12]-[1-5]\).*/\2/p")
  [ -n "$place" ] || { cat "$name.server.txt"; echo "$seat has no seat"; exit 1; }
  places+=("$place")
done

# play: the game in every seat, until all windows are closed
round=0
# a check opens a match with the first game and joins it with the second, by the code the server tells
code_for() {
  [ "$1" -gt 0 ] || { echo new; return; }
  local text=
  for _ in $(seq 300); do
    text=$(tr -d '\r' < "$name.server.txt" | sed -n 's/^room \([A-Z]*\): opened.*/\1/p')
    [ -z "$text" ] || break
    sleep 0.1
  done
  echo "${text:-none}"
}
play() {
  local pids=() i options
  round=$((round + 1))
  code=0
  for i in "${!seats[@]}"; do
    options=(-logFile "$(windows "$root/$name.${seats[$i]}-$round.log")" "${set_to[@]}")
    if [ "$lobby" -eq 0 ]; then options+=(-hc-join "127.0.0.1:$port" -hc-seat "${places[$i]}"); else options+=(-hc-lobby "127.0.0.1:$port"); fi
    if [ "$learn" -eq 1 ]; then options+=(-hc-code learn); elif [ "$check$lobby" = 11 ]; then options+=(-hc-code "$(code_for "$i")"); fi
    [ ${#seats[@]} -eq 1 ] || options+=(-hc-window 1280x720)
    [ -z "$measure" ] || options+=(-hc-window "$measure" -hc-measure "$(windows "$root/$name.costs.txt")")
    [ "$check$choose" != 11 ] || options+=(-hc-choose "${seats[$i]}")
    [ "$check" -eq 0 ] || options+=(-batchmode -hc-picture "$(windows "$root/$name.${seats[$i]}.png")")
    "$game" "${options[@]}" > /dev/null & # it writes its own log
    pids+=($!)
  done
  for i in "${pids[@]}"; do wait "$i" || code=$?; done
}
if [ "$learn" -eq 1 ]; then echo "the tutorial. Alt+F4 leaves the game."
elif [ "$lobby" -eq 1 ]; then echo "private matches: open one in the game, or join one by its code. Alt+F4 leaves the game."
elif [ "$practice" -eq 1 ]; then echo "practice, alone against dummies. Alt+F4 leaves the game."
elif [ "$choose" -eq 1 ]; then echo "a 5v5 with $bots bots: choose your Claimant in the game. Alt+F4 leaves it."
else echo "a 5v5 with $bots bots, you as ${seats[*]}. Alt+F4 leaves the game."; fi
play
if [ "$check" -eq 1 ]; then
  stop_server
  trap - EXIT
  cat "$name.server.txt"
  # the first may begin before the second is in: then that one takes a bot's place
  if [ "$lobby" -eq 1 ]; then grep -q ": begun with" "$name.server.txt" || code=1
  else grep -q "begun with ${#seats[@]} in" "$name.server.txt" || code=1; fi
  for seat in "${seats[@]}"; do
    grep -hE "Exception|^Hollow Crown: " "$name.$seat-1.log" || code=1
    ! grep -q "Exception" "$name.$seat-1.log" || code=1
    [ -f "$name.$seat.png" ] || code=1
    [ "$lobby" -eq 0 ] || [ -f "$name.$seat.home.png" ] || code=1
    [ "$lobby" -eq 0 ] || grep -q "^Hollow Crown: in match" "$name.$seat-1.log" || code=1
    [ "$choose$lobby$seat" != 11nell ] && [ "$choose$lobby" != 10 ] || [ -f "$name.$seat.page.png" ] || code=1
    [ "$choose$lobby" != 10 ] || grep -q "^seats: .*$seat" "$name.server.txt" || code=1
  done
  if [ -n "$measure" ]; then # what it may cost (docs/BLUEPRINT.md §4)
    sed -n '/^== docs.BLUEPRINT/,$p' "$name.costs.txt" || true
    grep -q '^BUDGETS: PASS' "$name.costs.txt" || code=1
    tick=$(sed -n 's/.*tick p50 .*, p99 \([0-9.]*\),.*/\1/p' "$name.server.txt")
    if awk -v t="${tick:-999}" 'BEGIN { exit !(t <= 5) }'; then echo "  held  server tick: $tick of 5 ms"; else echo "  OVER  server tick: ${tick:-not told} of 5 ms"; code=1; fi
  fi
  if [ "$code" -eq 0 ]; then echo "PLAY CHECK: PASS (pictures in playtests/)"; else echo "PLAY CHECK: FAIL"; exit 1; fi
  exit 0
fi
if [ "$lobby" -eq 1 ]; then
  while read -r -p "Enter: the game again (a match goes on for three minutes without you). q, Enter: end. " answer && [ "$answer" != q ]; do play; done
  stop_server
  trap - EXIT
  exit 0
fi
while ! grep -q '^match: .* at tick' "$name.server.txt"; do
  read -r -p "The match goes on without you. Enter: back to your seat. q, Enter: end it. " answer || answer=q
  [ "$answer" != q ] || break
  grep -q '^match: .* at tick' "$name.server.txt" || play
done
stop_server
trap - EXIT
grep '^match: .* at tick' "$name.server.txt" || true
echo "Kept for looking at: $name.*"
