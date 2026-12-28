#!/usr/bin/env bash
# tools/build-whole.sh LOG: did the player build that wrote this log keep everything it draws with?
# Unity says a build succeeded even when it could not write the pipeline's settings (another program had the file open
# for a moment). It then leaves out every pixel program of the shader the sides' colours are drawn with, and they are
# simply not there in the game. So: no file that could not be written, and no shader pass that kept its vertex programs
# and lost all its pixel programs (Unity's own Hidden/ ones aside: it leaves out those that nothing uses). Used by tools/unity.sh; exit 1 and a line per fault when it is not whole.
set -euo pipefail
log=${1:?usage: tools/build-whole.sh LOG}
tr -d '\r' < "$log" | awk '
  /^File .* couldn.t be written/ { if (!told[$2]++) { print "could not write " $2; bad = 1 } }
  /^Compiling shader "/ { split($0, part, "\""); shader = part[2]; pass = ""; seen++ }
  /^ *Pass "/ { split($0, part, "\""); pass = part[2]; stage = /\(fp\)/ ? "fp" : /\(vp\)/ ? "vp" : "" }
  /After scriptable stripping:/ && stage != "" { n = $NF; gsub(/[^0-9]/, "", n); left[shader SUBSEP pass SUBSEP stage] += n; passes[shader SUBSEP pass] = 1 }
  END {
    for (p in passes) if (p !~ /^Hidden\// && left[p SUBSEP "vp"] > 0 && left[p SUBSEP "fp"] + 0 == 0) { split(p, name, SUBSEP); print name[1] ", pass " name[2] ": no pixel program left"; bad = 1 }
    exit bad
  }'
