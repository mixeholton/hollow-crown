#!/usr/bin/env bash
# PostToolUse (Edit|Write|MultiEdit): flag rule breaks in C# files Claude just changed.
# Exit 2 shows the findings to Claude (the edit has already happened; nothing is blocked).
set -u
input=$(cat)
f=$(printf '%s' "$input" | jq -r '.tool_input.file_path // empty' 2>/dev/null)
[ -n "$f" ] && [ -f "$f" ] || exit 0
case "$f" in *.cs) ;; *) exit 0 ;; esac
issues=""
add() { issues="${issues}\n- $1"; }
if printf '%s' "$f" | grep -q 'HollowCrown\.\(Sim\|Bots\|Net\)/'; then
  grep -nE '^\s*using\s+UnityEngine|UnityEngine\.' "$f" >/dev/null && add "Sim/Bots/Net must not reference UnityEngine (BLUEPRINT §2)."
  grep -nE 'new\s+(System\.)?Random\s*\(|UnityEngine\.Random' "$f" >/dev/null && add "Use the match PCG32 stream, not System.Random/UnityEngine.Random (determinism)."
  grep -nE 'DateTime\.(Now|UtcNow)|Stopwatch\.GetTimestamp|Environment\.TickCount|Guid\.NewGuid' "$f" | grep -v '// lint-ok' >/dev/null && add "Wall-clock time or GUIDs in the sim break determinism; use the tick counter (add '// lint-ok' only for profiling code)."
  grep -nE 'Parallel\.|Task\.Run' "$f" >/dev/null && add "Parallel/Task.Run in the sim makes ordering nondeterministic."
fi
grep -nE 'GameObject\.Find|FindObjectOfType|FindFirstObjectByType|SendMessage\(' "$f" >/dev/null && add "Avoid Find*/SendMessage; cache references (BLUEPRINT §4.1)."
grep -nE '^\s*using\s+System\.Linq' "$f" >/dev/null && printf '%s' "$f" | grep -qvE 'Tests?/|Editor/|Harness/' && add "LINQ in runtime code allocates; keep it out of per-tick/per-frame paths."
if [ -n "$issues" ]; then
  printf 'moba-lint findings in %s:%b\n' "$f" "$issues" >&2
  exit 2
fi
exit 0
