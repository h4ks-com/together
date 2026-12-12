#!/bin/bash
# Drinks made properly (silent: no window, no graphics, no sound; saving is off, so her real house and kitchen are
# read but never written): packets that only brew, a mug of tea with milk and sugar, a teapot of loose tea, the coffee
# machine, gritty coffee, juice and tap water in glasses, chimarrão, the cloth filter and the thermos, hot chocolate
# from a pan. Takes about a minute and a half.
cd "$(dirname "$0")"
OUT=drinktest
PORT=47975
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key drinktest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
Build/Together.exe -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key drinktest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none -tg-drinktest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 ${1:-240}); do grep -aq "\[DrinkTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'drinktest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[DrinkTest\]\|\[Cook\] mugs\|Exception\|NullRef" $OUT/game.log | cut -c1-300
grep -aq "\[DrinkTest\] done: everything" $OUT/game.log
