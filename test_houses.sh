#!/bin/bash
# The canal houses: up, no two neighbours alike, shops filled, stoops to stand on (silent, no window; saving off).
# usage: test_houses.sh <avatar.vrm> [game folder] [-tg-gentle while somebody plays]
cd "$(dirname "$0")"
OUT=housetest
PORT=47991
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key housetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -tg-relay 127.0.0.1 -tg-port $PORT -tg-key housetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-housetest $3 -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 330); do grep -aq "\[HouseTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'housetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[HouseTest\]\|\[Ride\] .*no wheels\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[HouseTest\] done: everything" $OUT/game.log
