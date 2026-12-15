#!/bin/bash
# Jumping, flips, going down in a heap, kicks, swats and hugs (silent: no window, graphics or sound; saving off). About three minutes.
# usage: test_ride.sh <avatar.vrm> [game folder]
cd "$(dirname "$0")"
OUT=movetest
PORT=47983
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key movetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key movetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-movetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 330); do grep -aq "\[MovesTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'movetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[MovesTest\]\|\[Jump\]x\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[MovesTest\] done: everything" $OUT/game.log
