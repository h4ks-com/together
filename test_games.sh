#!/bin/bash
# Games test: pool, cues and racks, paint and confetti guns, chess, the mirror ball, washing and wiping.
# A local relay, a host, a guest, and a third player who comes in late (the built game, no window, no graphics, no
# sound). Each game runs the -tg-gametest script and writes "[GameTest]" lines; this checks them and that every game
# agrees on where the balls are and how much mess there is.
cd "$(dirname "$0")"
KEY=gametest
PORT=47953
OUT=gametest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="Build/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none -tg-gametest"
"$GAME" $COMMON -tg-name Hostess -tg-host -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name Guest -tg-join $CODE -logFile "$OUT/guest.log" &
GUEST=$!
# the late one comes in once the host has made a mess
for i in $(seq 1 400); do grep -q "ready for the late one" $OUT/host.log 2>/dev/null && break; sleep 1; done
"$GAME" $COMMON -tg-name Late -tg-join $CODE -logFile "$OUT/late.log" &
LATE=$!
for i in $(seq 1 300); do grep -q "\[GameTest\] finished" $OUT/host.log 2>/dev/null && grep -q "\[GameTest\] finished" $OUT/guest.log 2>/dev/null && grep -q "\[GameTest\] finished" $OUT/late.log 2>/dev/null && break; sleep 1; done
kill $LATE $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null

fail=0
echo "--- each game's own checks"
for who in host guest late; do
  grep -h "\[GameTest\] \(PASS\|FAIL\)" $OUT/$who.log | sed "s/.*\[GameTest\] /  $who: /"
  grep -q "\[GameTest\] FAIL" $OUT/$who.log && fail=1
done
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
val() { grep -h "\[GameTest\] $2" $OUT/$1.log | tail -1 | sed "s/.*$2//"; }
echo "--- do the games agree?"
for step in "pool after host's break: " "pool after guest's shot: " "pool after the cue ball was put back: " "pool after racking: "; do
  H=$(val host "$step" | awk '{print $1}'); G=$(val guest "$step" | awk '{print $1}')
  check "${step%: } — host $H, guest $G" '[ -n "$H" ] && [ "$H" = "$G" ]'
done
H=$(val host "paint splashes: " | awk '{print $1}'); G=$(val guest "paint splashes: " | awk '{print $1}')
check "the same paint splashes on both ($H / $G)" '[ -n "$H" ] && [ "$H" = "$G" ]'
H=$(val host "pistol P:[^ ]* has " ); G=$(val guest "pistol P:[^ ]* has ")
check "both know how full the pistol is ($H / $G)" '[ -n "$H" ] && [ "$H" = "$G" ]'
H=$(val host "for the late one: " ); L=$(val late "on arrival: ")
check "the late one gets the pool table and the paint as they stand ($H / $L)" '[ -n "$H" ] && [ "$H" = "$L" ]'
H=$(val host "house: "); G=$(val guest "house: "); L=$(val late "house: ")
check "the same house stands in all three games ($H / $G / $L)" '[ -n "$H" ] && [ "$H" != "built" ] && [ "$H" = "$G" ] && [ "$H" = "$L" ]'
check "every game finished its script" 'grep -q "\[GameTest\] finished" $OUT/host.log && grep -q "\[GameTest\] finished" $OUT/guest.log && grep -q "\[GameTest\] finished" $OUT/late.log'
check "no errors from the games in the logs" '! grep -E "NullReferenceException|IndexOutOfRange|\[Games\] bad|\[Pool\].*Exception|\[House\] couldn" $OUT/host.log $OUT/guest.log $OUT/late.log'
exit $fail
