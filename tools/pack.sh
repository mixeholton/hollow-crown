#!/usr/bin/env bash
# The game as one file to give to somebody (docs/HOSTING.md): unity/Builds/HollowCrown-DATE.zip with the game, its
# licences, a page to read first and, when a server is named, where friends meet. On a Windows computer with the editor.
#   tools/pack.sh [HOST[:PORT]]
# Whoever gets it unpacks it and starts HollowCrown.exe: nothing else is needed. The game is built first when anything in
# it has changed since.
set -euo pipefail
root=$(cd "$(dirname "$0")/.." && pwd)
cd "$root"
server=${1:-}
[ $# -le 1 ] || { sed -n '2,4p' "$0"; exit 2; }
case "$server" in -*|*[\ /]*) echo "'$server' is no address: HOST or HOST:PORT"; exit 2 ;; esac
zipper=/c/Windows/System32/tar.exe # Windows' own writes zip files; Git's does not
[ -x "$zipper" ] || { echo "no $zipper: this is for Windows"; exit 2; }
builds=unity/Builds built=unity/Builds/il2cpp/built
if [ ! -x "$builds/il2cpp/HollowCrown.exe" ] || [ ! -f "$built" ] || [ -n "$(find unity/Assets unity/Packages unity/ProjectSettings sim/HollowCrown.Sim sim/HollowCrown.Net sim/HollowCrown.Server sim/HollowCrown.Client content licences -type f -newer "$built" -print -quit)" ]; then
  echo "building the game (about four minutes; close Unity first if this project is open in it)..."
  bash tools/unity.sh player
fi
name=HollowCrown-$(date +%Y-%m-%d)
rm -rf "$builds/pack" "$builds/$name.zip"
mkdir -p "$builds/pack/$name"
# All but what is only for whoever builds it: Unity says itself that its symbols are not to be given away.
for part in "$builds"/il2cpp/*; do
  case "$part" in *DontShipItWithYourGame|*DoNotShip|*/built|*.pdb) ;; *) cp -r "$part" "$builds/pack/$name/" ;; esac
done
rm -rf "$builds/pack/$name/HollowCrown_Data/StreamingAssets/replays" # for the check of a build
{
  echo "HOLLOW CROWN"
  echo
  echo "Unpack the whole folder first, then start HollowCrown.exe in it."
  echo "Windows may say it does not know the game: More info, then Run anyway. It says so of"
  echo "every program that is not signed."
  echo
  echo "New to this kind of game? The tutorial is the button at the foot of the first page."
  if [ -n "$server" ]; then
    echo "With friends: one of you opens a match and tells the others its five letters."
  else
    echo "Everything runs on this computer: matches with bots, practice, the tutorial."
  fi
  echo "Everybody who plays together needs the same version of the game: this one is of $(date +%Y-%m-%d)."
  echo
  echo "Escape opens the settings and the way out. Nothing is installed; to be rid of the game, delete the folder."
  echo "What others made for it is in the folder licences."
} | sed 's/$/\r/' > "$builds/pack/$name/READ ME FIRST.txt"
if [ -n "$server" ]; then
  printf '# Where friends meet: the address of the server, and after a colon its port if it is not 7770.\r\n%s\r\n' "$server" > "$builds/pack/$name/server.txt"
fi
(cd "$builds/pack" && "$zipper" -a -cf "../$name.zip" "$name")
rm -rf "$builds/pack"
echo "$builds/$name.zip, $(($(stat -c %s "$builds/$name.zip") / 1048576 + 1)) MB${server:+, friends meet at $server}"
