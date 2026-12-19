#!/usr/bin/env bash
# PostToolUse (Edit|Write|MultiEdit): flag rule breaks in C# files Claude just changed.
# Exit 2 shows the findings to Claude (the edit has already happened; nothing is blocked).
set -u
input=$(cat)
f=$(printf '%s' "$input" | jq -r '.tool_input.file_path // empty' 2>/dev/null)
[ -n "$f" ] && [ -f "$f" ] || exit 0
case "$f" in *.cs) ;; *) exit 0 ;; esac
issues=""
# Check code only: drop whole-line comments (//, ///, /* and * lines) so doc text never triggers a finding.
code=$(grep -vE '^\s*(//|/\*|\*)' "$f" || true)
has() { printf '%s\n' "$code" | grep -E "$1" >/dev/null; }
add() { issues="${issues}\n- $1"; }
if printf '%s' "$f" | grep -q 'HollowCrown\.\(Sim\|Bots\|Net\)/'; then
  has '^\s*using\s+UnityEngine|UnityEngine\.' && add "Sim/Bots/Net must not reference UnityEngine (BLUEPRINT §2)."
  has 'new\s+(System\.)?Random\s*\(|UnityEngine\.Random' && add "Use the match PCG32 stream, not System.Random/UnityEngine.Random (determinism)."
  printf '%s\n' "$code" | grep -E 'DateTime\.(Now|UtcNow)|Stopwatch\.GetTimestamp|Environment\.TickCount|Guid\.NewGuid' | grep -v '// lint-ok' >/dev/null && add "Wall-clock time or GUIDs in the sim break determinism; use the tick counter (add '// lint-ok' only for profiling code)."
  has 'Parallel\.|Task\.Run' && add "Parallel/Task.Run in the sim makes ordering nondeterministic."
fi
has 'GameObject\.Find|FindObjectOfType|FindFirstObjectByType|SendMessage\(' && add "Avoid Find*/SendMessage; cache references (BLUEPRINT §4.1)."
has '^\s*using\s+System\.Linq' && printf '%s' "$f" | grep -qvE 'Tests?/|Editor/|Harness/' && add "LINQ in runtime code allocates; keep it out of per-tick/per-frame paths."
if [ -n "$issues" ]; then
  printf 'moba-lint findings in %s:%b\n' "$f" "$issues" >&2
  exit 2
fi
exit 0
