#!/usr/bin/env bash
# Stop: if the repository has uncommitted changes and the gate is ON, refuse to stop while verify.sh fails.
# Allows the stop on the second attempt in a row (stop_hook_active) so it can never loop forever.
set -u
input=$(cat)
root="${CLAUDE_PROJECT_DIR:-$(pwd)}"
P="$root/docs/PROGRESS.md"
[ -f "$P" ] || exit 0
grep -q '^Stop gate: *ON' "$P" || exit 0
[ "$(printf '%s' "$input" | jq -r '.stop_hook_active // false' 2>/dev/null)" = "true" ] && exit 0
cd "$root" || exit 0
[ -n "$(git status --porcelain 2>/dev/null)" ] || exit 0
out=$(bash tools/verify.sh 2>&1); rc=$?
[ $rc -eq 0 ] && exit 0
{ echo "tools/verify.sh failed (exit $rc). Fix it before finishing, or log a Blocked: line in docs/PROGRESS.md."; printf '%s\n' "$out" | tail -40; } >&2
exit 2
