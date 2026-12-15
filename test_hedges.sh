#!/bin/bash
# Hedges and hedge mazes (silent: no window, graphics or sound; saving off, so never your own street). A few minutes.
# usage: test_hedges.sh [game folder]
cd "$(dirname "$0")"
OUT=hedgetest
PORT=47983
GAME="${1:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key hedgetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key hedgetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none -tg-hedgetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 ${2:-300}); do grep -aq "\[HedgeTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'hedgetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[HedgeTest\]\|\[Hedges\]\|Exception\|NullRef\|error CS" $OUT/game.log | cut -c1-320
grep -aq "\[HedgeTest\] done: everything" $OUT/game.log
