#!/bin/bash
# What a companion's copy of the game spends each frame on, with the whole city standing (silent, nothing saved).
# usage: test_cost.sh [game folder] [avatar.vrm|none]
cd "$(dirname "$0")"
GAME="${1:-Build_apps}"; AV="${2:-none}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47993
dotnet Relay/bin/Release/net8.0/together-relay.dll --key costtest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key costtest"
"$GAME/Together.exe" $A -tg-avatar none -tg-host -tg-name Ann -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 90); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A -tg-avatar "$AV" -tg-name Bee -tg-join $CODE -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-cost -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 480); do grep -aq "\[Cost\] done" "$D/guest.log" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'costtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
grep -a "^\[Cost\]\|her game ran at\|Exception" "$D/guest.log" | cut -c1-200
echo "logs: $D"
