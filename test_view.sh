#!/bin/bash
# What is seen from the street, from the air and from far off: how every building and thing is drawn by distance, where
# anything pops in, frame time, and the picture's colour as numbers; first a count of everything the world holds.
# Silent (volume 0, no window), nothing saved. The first run is kept as the baseline; later runs are compared with it.
# usage: test_view.sh [game folder] [name of this run]
cd "$(dirname "$0")"
GAME="${1:-Build}"; RUN="${2:-$(date +%m%d_%H%M)}"; OUT=viewtest; mkdir -p $OUT
W="$(cygpath -w "$PWD")"
"$GAME/Together.exe" -batchmode -tg-autotest -tg-nojacket -tg-name Val -tg-avatar none -tg-viewtest -logFile "$W\\$OUT\\$RUN.log" > /dev/null 2>&1 & G=$!
for i in $(seq 1 420); do grep -aq "^\[View\] done" $OUT/$RUN.log 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'tg-viewtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1; sleep 1
grep -a "^\[View\]\|^\[Town\] the island stands" $OUT/$RUN.log > $OUT/$RUN.txt
[ -f $OUT/baseline.txt ] || { cp $OUT/$RUN.txt $OUT/baseline.txt; echo "(kept as the baseline)"; }
cat $OUT/$RUN.txt | cut -c1-400
echo "--- holds, against the baseline:"
diff <(grep -a "holds" $OUT/baseline.txt) <(grep -a "holds" $OUT/$RUN.txt) > /dev/null && echo "the same: nothing missing" || diff <(grep -a "holds" $OUT/baseline.txt) <(grep -a "holds" $OUT/$RUN.txt) | cut -c1-400
