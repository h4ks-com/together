#!/bin/bash
# What is seen from the street, from the air and from far off: how every building and thing is drawn by distance, where
# anything pops in, frame time, and the picture's colour as numbers; first a count of everything the world holds.
# Silent (volume 0, no window), nothing saved. The first run is kept as the baseline; later runs are compared with it.
# usage: [LOOK=painted|realistic|stylised] test_view.sh [game folder] [name of this run]   (Painted unless told; the look
# chosen on this computer is never used or changed)
cd "$(dirname "$0")"
GAME="${1:-Build}"; RUN="${2:-$(date +%m%d_%H%M)}"; OUT=viewtest; mkdir -p $OUT
W="$(cygpath -w "$PWD")"
"$GAME/Together.exe" -batchmode -tg-autotest -tg-nojacket -tg-name Val -tg-avatar none -tg-look ${LOOK:-painted} -tg-viewtest -logFile "$W\\$OUT\\$RUN.log" > /dev/null 2>&1 & G=$!
for i in $(seq 1 420); do grep -aq "^\[View\] done" $OUT/$RUN.log 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'tg-viewtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1; sleep 1
grep -a "^\[View\]\|^\[Town\] the island stands" $OUT/$RUN.log > $OUT/$RUN.txt
[ -f $OUT/baseline.txt ] || { cp $OUT/$RUN.txt $OUT/baseline.txt; echo "(kept as the baseline)"; }
cat $OUT/$RUN.txt | cut -c1-400
echo "--- holds, against the baseline (every count may grow, none may shrink):"
pairs() { grep -a "holds" "$1" | tr '(),;:' '     ' | awk '{for(i=1;i<=NF;i++) if ($i ~ /^[0-9]+$/) print NR":"$(i-1)"_"$(i+1), $i}'; }
awk 'NR==FNR{b[$1]=$2; next} {n[$1]=$2} END{bad=0; for(k in b) if(!(k in n) || n[k]+0 < b[k]+0) { print "FEWER: " k " " b[k] " -> " ((k in n) ? n[k] : "none"); bad=1 } for(k in n) if(!(k in b) || n[k]+0 > b[k]+0) print "more: " k " " ((k in b) ? b[k] : 0) " -> " n[k]; if(!bad) print "nothing fewer: nothing missing" }' <(pairs $OUT/baseline.txt) <(pairs $OUT/$RUN.txt)
