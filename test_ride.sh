#!/bin/bash
# Bicycles, boards and the scooter (silent: no window, graphics or sound; saving off). About two minutes.
# usage: test_ride.sh <avatar.vrm> [game folder]
cd "$(dirname "$0")"
OUT=ridetest
PORT=47981
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key ridetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key ridetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-ridetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 240); do grep -aq "\[RideTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'ridetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[RideTest\]\|\[Ride\] .*no wheels\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[RideTest\] done: everything" $OUT/game.log
