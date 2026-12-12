#!/bin/bash
# The phone's Home store and property (silent: no window, graphics or sound; saving off). About a minute.
cd "$(dirname "$0")"
OUT=storetest
PORT=47979
rm -rf $OUT; mkdir -p $OUT
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key storetest --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
Build/Together.exe -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key storetest -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none -tg-storetest -logFile "$ROOT_W\\$OUT\\game.log" > /dev/null 2>&1 & H=$!
for i in $(seq 1 ${1:-240}); do grep -aq "\[StoreTest\] done" $OUT/game.log 2>/dev/null && break; sleep 1; done
kill $H $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'storetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
grep -a "\[StoreTest\]\|\[Cook\] a toaster\|Exception\|NullRef" $OUT/game.log | cut -c1-300
grep -aq "\[StoreTest\] done: everything" $OUT/game.log
