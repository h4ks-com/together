#!/bin/bash
# Trams, boats, cable cars, rowing boats, the big wheel (silent, no window; saving off).
# usage: test_lines.sh <avatar.vrm> [game folder] [ai: a companion does the swimming]
cd "$(dirname "$0")"
OUT=linetest
PORT=47986
GAME="${2:-Build}"
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key linetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key linetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar "${1:-none}" -tg-linetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 400); do grep -aq "\[LineTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'linetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[LineTest\]\|\[Ride\] .*no wheels\|Exception\|NullRef" $OUT/game.log | cut -c1-320
grep -aq "\[LineTest\] done: everything" $OUT/game.log
