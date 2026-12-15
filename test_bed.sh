#!/bin/bash
# Companions are only sleepy when nobody is at their game: a silent host (no window, sound; nothing saved) is "here" for
# 100 seconds, then away for 100, then back. The companion (no mind behind her) must stay up, take herself to bed, and
# get up again. About five minutes.
# usage: test_bed.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}/Together.exe"; OUT="$(mktemp -d)"; P=47974
dotnet Relay/bin/Release/net8.0/together-relay.dll --key bedtest --port $P > /dev/null 2>&1 & R=$!
sleep 2
C="-batchmode -nographics -tg-autotest -tg-nojacket -tg-avatar none -tg-relay 127.0.0.1 -tg-port $P -tg-key bedtest"
"$GAME" $C -tg-host -tg-name Hostess -tg-away-test 100 -logFile "$(cygpath -w "$OUT/host.log")" > /dev/null 2>&1 &
for i in $(seq 1 90); do grep -aq "room code" "$OUT/host.log" 2>/dev/null && break; sleep 1; done
CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" "$OUT/host.log" | head -1 | awk '{print $4}')
"$GAME" $C -tg-join "$CODE" -tg-name Dozy -tg-idfile "$(cygpath -w "$OUT/dozy.key")" -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-energy 0.02 -logFile "$(cygpath -w "$OUT/ai.log")" > /dev/null 2>&1 &
for i in $(seq 1 330); do grep -aq "\[AI\] woke" "$OUT/ai.log" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'bedtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
echo "logs: $OUT"
grep -a "at this game" "$OUT/host.log"
grep -a "wide awake\|may get sleepy\|going to bed\|\[AI\] sleep:\|\[AI\] asleep\|\[AI\] woke\|couldn't get" "$OUT/ai.log" | tee "$OUT/seen"
n() { grep -n "$1" "$OUT/seen" | tail -1 | cut -d: -f1; }
h=$(n "may get sleepy"); b=$(n "going to bed"); s=$(n "\[AI\] asleep"); w=$(n "woke: Hostess is about")
if [ -n "$h" ] && [ -n "$b" ] && [ -n "$s" ] && [ -n "$w" ] && [ $h -lt $b ] && [ $b -lt $s ] && [ $s -lt $w ]; then echo PASS; else echo FAIL; exit 1; fi
