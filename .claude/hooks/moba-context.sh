#!/usr/bin/env bash
# SessionStart: put the MOBA project's current state in front of Claude.
set -u
P="${CLAUDE_PROJECT_DIR:-$(pwd)}/docs/PROGRESS.md"
[ -f "$P" ] || exit 0
ms=$(grep -m1 '^Current milestone:' "$P" | sed 's/^Current milestone: *//')
gate=$(grep -m1 '^Stop gate:' "$P" | sed 's/^Stop gate: *//')
echo "MOBA project (Hollow Crown): current milestone ${ms:-?}, stop gate ${gate:-?}."
echo "Read docs/BLUEPRINT.md before technical decisions; use the moba-dev skill to continue work."
blocked=$(awk '/^## Blocked/{f=1;next} /^## /{f=0} f && /^- /' "$P")
[ -n "$blocked" ] && { echo "Open blockers:"; echo "$blocked"; }
echo "Next unchecked tasks in ${ms:-?}:"
awk -v m="## ${ms}:" 'index($0,m)==1{f=1;next} /^## /{f=0} f && /^- \[ \]/' "$P" | head -5
exit 0
