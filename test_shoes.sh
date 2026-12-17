#!/bin/bash
# Shoes to wear: one game flies and runs in them, a second one watches (silent, nothing saved).
# usage: test_shoes.sh <avatar.vrm|none> [game folder]
cd "$(dirname "$0")"
GAME="${2:-Build}"; AV="${1:-none}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47995
dotnet Relay/bin/Release/net8.0/together-relay.dll --key shoetest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key shoetest -tg-avatar"
"$GAME/Together.exe" $A "$AV" -tg-host -tg-name Ann -tg-shoetest host -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A "$AV" -tg-name Bee -tg-join $CODE -tg-shoetest guest -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 280); do grep -aq "\[Shoes\] done" "$D/host.log" 2>/dev/null && break; sleep 1; done
sleep 9
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'shoetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
grep -ah "^\[Shoes\]\|Exception" -A2 "$D/host.log" "$D/guest.log" | grep -a "Shoes\|Exception\|  at " | cut -c1-520
echo "logs: $D"
