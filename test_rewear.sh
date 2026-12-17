#!/bin/bash
# What you have on stays on when you leave (Player/WornSave.cs): a guest wears, leaves, comes back, quits and starts again (silent, the house is not saved).
# usage: test_rewear.sh <avatar.vrm|none> [game folder]
cd "$(dirname "$0")"
GAME="${2:-Build}"; AV="${1:-none}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47997
dotnet Relay/bin/Release/net8.0/together-relay.dll --key reweartest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key reweartest -tg-avatar"
"$GAME/Together.exe" $A "$AV" -tg-host -tg-name Ann -tg-reweartest host -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A "$AV" -tg-name Bee -tg-idfile "$W\\bee.key" -tg-join $CODE -tg-reweartest guest -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 200); do grep -aq "\[Rewear\] guest finished" "$D/guest.log" 2>/dev/null && break; sleep 1; done
for i in $(seq 1 30); do powershell.exe -NoProfile -Command "@(Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'reweartest guest' }).Count" | grep -q "^0" && break; sleep 1; done
"$GAME/Together.exe" $A "$AV" -tg-name Bee -tg-idfile "$W\\bee.key" -tg-join $CODE -tg-reweartest guest2 -logFile "$W\\guest2.log" > /dev/null 2>&1 &
for i in $(seq 1 200); do grep -aq "\[Rewear\] host finished" "$D/host.log" 2>/dev/null && break; sleep 1; done
sleep 3
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'reweartest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
grep -ah "^\[Rewear\]\|^\[Worn\]\|Exception" -A2 "$D/host.log" "$D/guest.log" "$D/guest2.log" | grep -a "Rewear\|Worn\|Exception\|  at " | cut -c1-520
echo "logs: $D"
