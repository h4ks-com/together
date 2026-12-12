#!/bin/bash
# The kitchen's appliances (silent: no window, no graphics, no sound; saving is off, so her real house and kitchen are
# read but never written): the toaster and microwave on her worktop, toast popped, served, burnt; rice in the rice
# cooker to keep warm and into the rice bowls; cake batter in the mixer, tipped in a dish and baked; whipped cream;
# paçoca in the pilão; milk in the microwave, its door, a fork sparking; the cutlery meals are given. About a minute.
cd "$(dirname "$0")"
OUT=appliancetest
PORT=47977
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key appliancetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
Build/Together.exe -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key appliancetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none -tg-appliancetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 ${1:-240}); do grep -aq "\[ApplianceTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'appliancetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[ApplianceTest\]\|\[Cook\] a toaster\|Exception\|NullRef" $OUT/game.log | cut -c1-300
grep -aq "\[ApplianceTest\] done: everything" $OUT/game.log
