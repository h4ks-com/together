#!/bin/bash
# Three games on one flying bicycle (silent, nothing saved), then a companion flying it across the island.
# usage: test_swallow.sh <avatar.vrm|none> [game folder] [three|companion|wings]
cd "$(dirname "$0")"
GAME="${2:-Build}"; AV="${1:-none}"; WHAT="${3:-both}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47993
stop() { powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'swallowtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1; }
dotnet Relay/bin/Release/net8.0/together-relay.dll --key swallowtest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key swallowtest"
if [ "$WHAT" != companion ] && [ "$WHAT" != wings ]; then
  "$GAME/Together.exe" $A -tg-avatar "$AV" -tg-host -tg-name Ann -tg-ridethree host -logFile "$W\\host.log" > /dev/null 2>&1 &
  for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
  "$GAME/Together.exe" $A -tg-avatar "$AV" -tg-name Bee -tg-join $CODE -tg-ridethree guest1 -logFile "$W\\g1.log" > /dev/null 2>&1 &
  sleep 4
  "$GAME/Together.exe" $A -tg-avatar "$AV" -tg-name Cat -tg-join $CODE -tg-ridethree guest2 -logFile "$W\\g2.log" > /dev/null 2>&1 &
  for i in $(seq 1 200); do grep -aq "\[RideThree\] done" "$D/host.log" 2>/dev/null && break; sleep 1; done
  sleep 3; stop
  grep -ah "^\[RideThree\]\|Exception\|^\[Ride\]" "$D/host.log" "$D/g1.log" "$D/g2.log" | cut -c1-360
fi
EX=""; [ "$WHAT" = wings ] && EX="-tg-ai-wings"
if [ "$WHAT" != three ]; then
  "$GAME/Together.exe" $A -tg-avatar none -tg-host -tg-name Probe -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-townprobe -tg-ai-swallow $EX -logFile "$W\\ai.log" > /dev/null 2>&1 &
  for i in $(seq 1 900); do grep -aq "\[TownAi\] done" "$D/ai.log" 2>/dev/null && break; sleep 1; done
  stop
  grep -ah "^\[TownAi\]\|Exception\|^\[Ride\]" "$D/ai.log" | cut -c1-420
fi
kill $R 2>/dev/null; echo "logs: $D"
