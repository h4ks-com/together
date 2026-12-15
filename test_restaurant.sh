#!/bin/bash
# The restaurant (silent: no window, graphics or sound; saving off, so never your own street, house or bank). A local
# relay, a host who runs the test and a guest who joins and serves a customer. About ten minutes.
# usage: test_restaurant.sh [game folder] [seconds to allow]
cd "$(dirname "$0")"
OUT=restauranttest
PORT=47987
KEY=restauranttest
GAME="${1:-Build}"
rm -rf $OUT; mkdir -p $OUT/diners
cp Staging/vroid-test/*.vrm $OUT/diners/ 2>/dev/null      # (copies: the customers' looks for this run)
ROOT_W="$(cygpath -w "$PWD")"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 & R=$!
sleep 2
"$GAME/Together.exe" $COMMON -tg-name Val -tg-host -tg-restauranttest -tg-dinersdir "$ROOT_W\\$OUT\\diners" -logFile "$ROOT_W\\$OUT\\host.log" > /dev/null 2>&1 & H=$!
CODE=""
for i in $(seq 1 90); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
G=""
if [ -n "$CODE" ]; then
  # the guest comes once the host's test is under way (it waits for the restaurant to open)
  for i in $(seq 1 600); do grep -aq "a Relaxed shift opens" $OUT/host.log 2>/dev/null && break; grep -aq "\[RestaurantTest\] done" $OUT/host.log 2>/dev/null && break; sleep 1; done
  "$GAME/Together.exe" $COMMON -tg-name Guest -tg-join $CODE -tg-restaurantguest -logFile "$ROOT_W\\$OUT\\guest.log" > /dev/null 2>&1 & G=$!
else
  echo "no room code from the host: the guest part is skipped"
fi
for i in $(seq 1 ${2:-1100}); do grep -aq "\[RestaurantTest\] done" $OUT/host.log 2>/dev/null && break; sleep 1; done
sleep 3
kill $H $G $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1; [ -n "$G" ] && taskkill //PID $G //F > /dev/null 2>&1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'restauranttest|restaurantguest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
echo "---- host"
grep -a "\[RestaurantTest\]\|WRONG\|Exception\|NullRef" $OUT/host.log | grep -v "^\s*at " | cut -c1-330
echo "---- guest"
grep -a "\[RestaurantGuestTest\]\|Exception\|NullRef" $OUT/guest.log 2>/dev/null | grep -v "^\s*at " | cut -c1-330
grep -aq "\[RestaurantTest\] done: everything" $OUT/host.log && grep -aq "\[RestaurantGuestTest\] done: everything" $OUT/guest.log
