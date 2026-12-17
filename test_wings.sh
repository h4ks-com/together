#!/bin/bash
# Wings to wear: one game puts on and flies all four, a second one watches (silent, nothing saved).
# usage: test_wings.sh <avatar.vrm|none> [game folder]
cd "$(dirname "$0")"
GAME="${2:-Build}"; AV="${1:-none}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47994
dotnet Relay/bin/Release/net8.0/together-relay.dll --key wingtest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key wingtest -tg-avatar"
"$GAME/Together.exe" $A "$AV" -tg-host -tg-name Ann -tg-wingtest host -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A "$AV" -tg-name Bee -tg-join $CODE -tg-wingtest guest -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 280); do grep -aq "\[Wings\] done" "$D/host.log" 2>/dev/null && break; sleep 1; done
sleep 3
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'wingtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
grep -ah "^\[Wings\]\|Exception" -A2 "$D/host.log" "$D/guest.log" | grep -a "Wings\|Exception\|  at " | cut -c1-520
echo "logs: $D"
