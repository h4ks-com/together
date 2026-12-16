#!/bin/bash
# A companion out in the city: walks there and back, rides a tram, swims in a canal and the sea, rows (silent, nothing saved).
# Twelve minutes or so.
# usage: test_town_ai.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}"; LOG="$(mktemp)"; P=47987
dotnet Relay/bin/Release/net8.0/together-relay.dll --key townaitest --port $P > /dev/null 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-autotest -tg-nojacket -tg-avatar none -tg-relay 127.0.0.1 -tg-port $P -tg-key townaitest -tg-host -tg-name Probe -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-townprobe -logFile "$(cygpath -w "$LOG")" > /dev/null 2>&1 &
for i in $(seq 1 1200); do grep -aq "\[TownAi\] done" "$LOG" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'townaitest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
echo "log: $LOG"
grep -a "^\[TownAi\]" "$LOG"
grep -aq "^\[TownAi\] done: everything" "$LOG"
