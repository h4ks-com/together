#!/bin/bash
# The looks (Painted, Realistic, Stylised) as numbers: each in the day and at night, in her house, in the street and from
# above (brightness, colour, contrast, how blue the distance is, frame time); Painted exactly the game as before and the
# same picture again after the others; the NEXT LOOK key, the LOOK row in Game Settings, the key in Controls; then a second
# run that the choice was remembered. Silent (volume 0, no window). Nothing saved but the test's own key, which it removes:
# the look of the game on this computer is never touched.
# usage: test_looks.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build_apps}"; OUT=looktest; mkdir -p $OUT; RUN=$(date +%m%d_%H%M)
W="$(cygpath -w "$PWD")"
run() {
  "$GAME/Together.exe" -batchmode -tg-autotest -tg-nojacket -tg-name Val -tg-avatar none -tg-looktest $1 -logFile "$W\\$OUT\\$RUN$2.log" > /dev/null 2>&1 &
  for i in $(seq 1 600); do grep -aq "^\[LookTest\] done" $OUT/$RUN$2.log 2>/dev/null && break; sleep 1; done
  powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'tg-looktest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1; sleep 2
}
run "" ""
run remember _remember
grep -ah "^\[LookTest\]\|^\[Look\]" $OUT/$RUN.log $OUT/${RUN}_remember.log | cut -c1-420
echo "--- errors:"
grep -ah "Exception\|Shader error\|error CS" $OUT/$RUN.log $OUT/${RUN}_remember.log | sort | uniq -c | head -12
echo "--- wrong: $(grep -ah '^\[LookTest\] WRONG' $OUT/$RUN.log $OUT/${RUN}_remember.log | wc -l), done lines: $(grep -ah '^\[LookTest\] done' $OUT/$RUN.log $OUT/${RUN}_remember.log | wc -l) of 2"
