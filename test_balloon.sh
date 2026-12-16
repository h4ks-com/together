#!/bin/bash
# The balloon: in, up, along, through the clouds, down by itself, out (silent, no window; saving off).
# usage: test_balloon.sh <avatar.vrm> [game folder]
cd "$(dirname "$0")"
OUT=balloontest
PORT=47984
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key balloontest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key balloontest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-balloontest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 400); do grep -aq "\[BalloonTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'balloontest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[BalloonTest\]\|\[Ride\] .*no wheels\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[BalloonTest\] done: everything" $OUT/game.log
