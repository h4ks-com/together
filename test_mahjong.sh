#!/bin/bash
# Mahjong test: the rules on their own, then a host and a guest sit in at a mahjong table and let their games play
# their sides (the table plays the other two) for eight hands. A local relay and two copies of the built game (no
# window, no graphics, no sound). Each writes "[MahjongTest]" lines; this checks them and that both agree on the table.
cd "$(dirname "$0")"
KEY=mjtest
PORT=47961
OUT=mahjongtest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="Build/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none -tg-mahjongtest"
"$GAME" $COMMON -tg-name Hostess -tg-host -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name Guest -tg-join $CODE -logFile "$OUT/guest.log" &
GUEST=$!
for i in $(seq 1 400); do grep -q "\[MahjongTest\] finished" $OUT/host.log 2>/dev/null && grep -q "\[MahjongTest\] finished" $OUT/guest.log 2>/dev/null && break; sleep 1; done
kill $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null

fail=0
for who in host guest; do
  echo "--- $who"
  grep -h "\[MahjongTest\] \(PASS\|FAIL\|hand\|problem\|scores\)" $OUT/$who.log | sed "s/.*\[MahjongTest\] /  /"
  grep -q "\[MahjongTest\] FAIL" $OUT/$who.log && fail=1
  grep -q "\[MahjongTest\] finished" $OUT/$who.log || { echo "  FAIL never finished"; fail=1; }
done
echo "--- do the two games agree?"
for n in 1 2 3 4 5 6 7 8; do
  H=$(grep -h "table after hand $n:" $OUT/host.log | tail -1 | awk '{print $NF}'); G=$(grep -h "table after hand $n:" $OUT/guest.log | tail -1 | awk '{print $NF}')
  if [ -n "$H" ] && [ "$H" = "$G" ]; then echo "  ok   hand $n: $H"; else echo "  FAIL hand $n: host $H, guest $G"; fail=1; fi
done
grep -h "Exception" $OUT/host.log $OUT/guest.log | grep -i mahjong | sort | uniq -c | head
[ $fail = 0 ] && echo "ALL PASS" || echo "SOME FAILED"
