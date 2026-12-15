#!/bin/bash
# Companions can't reach through walls: a silent copy (no window, sound or thinking; nothing saved) shows the player's own
# house and tries the locked room's chair, radio and guns from outside, then with the door unlocked. A minute or two.
# usage: test_walls.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}"; LOG="$(mktemp)"; P=47973
dotnet Relay/bin/Release/net8.0/together-relay.dll --key walltest --port $P > /dev/null 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-autotest -tg-nojacket -tg-avatar none -tg-relay 127.0.0.1 -tg-port $P -tg-key walltest -tg-host -tg-name Probe -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-wallprobe -logFile "$(cygpath -w "$LOG")" > /dev/null 2>&1 &
for i in $(seq 1 300); do grep -aq "\[Walls\] done" "$LOG" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'walltest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
echo "log: $LOG"
grep -a "^\[Walls\]" "$LOG"
grep -aq "^\[Walls\] done: 0 wrong" "$LOG"
