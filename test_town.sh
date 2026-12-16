#!/bin/bash
# The island: up, walkable, drawn, its sea and quays (silent, no window; saving off).
# usage: test_town.sh <avatar.vrm> [game folder] [ai: a companion does the swimming]
cd "$(dirname "$0")"
OUT=towntest
PORT=47985
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key towntest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -tg-relay 127.0.0.1 -tg-port $PORT -tg-key towntest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-towntest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 400); do grep -aq "\[TownTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'towntest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[TownTest\]\|\[Ride\] .*no wheels\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[TownTest\] done: everything" $OUT/game.log
