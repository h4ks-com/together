#!/bin/bash
# Starts a local relay, a host and two guests (the real built game, in small windows), lets them run, and checks from
# their logs that everyone found everyone and that shared state travelled. Usage: ./test_multiplayer.sh
cd "$(dirname "$0")"
ROOT_W="$(cygpath -w "$PWD")"
[ -f local.env ] && . ./local.env      # your own test settings (not in git), e.g. TG_AVATAR_A / TG_AVATAR_B
KEY=localtest
PORT=47912
OUT=nettest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
node nettest_assets/mock_tts.js nettest_assets/probe_tts.wav 47930 > $OUT/tts.log 2>&1 &
TTS=$!
A="$ROOT_W\\nettest_assets"
sleep 2
GAME="Build/Together.exe"
COMMON="-screen-width 640 -screen-height 360 -screen-fullscreen 0 -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest"
"$GAME" $COMMON -tg-name Hostess -tg-host -tg-voicewav "$A\\probe_host.wav" -tg-avatar "${TG_AVATAR_A:?set TG_AVATAR_A to a .vrm file in local.env}" -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do
  CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}')
  [ -n "$CODE" ] && break
  sleep 1
done
echo "invite code: '$CODE'"
if [ -z "$CODE" ]; then echo "FAIL: host never got an invite code"; kill $HOST $RELAY 2>/dev/null; tail -5 $OUT/host.log; exit 1; fi
"$GAME" $COMMON -tg-name Ann -tg-captions -tg-whisperport 47921 -tg-join $CODE -tg-avatar "${TG_AVATAR_B:?set TG_AVATAR_B to a .vrm file in local.env}" -logFile "$OUT/ann.log" &
ANN=$!
sleep 4
"$GAME" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-name Bea -tg-avatar none -tg-voicetyping -tg-ttsurl http://127.0.0.1:47930/v1/audio/speech -tg-join $CODE -tg-shot "$ROOT_W\\nettest\\bea_view.png" -logFile "$OUT/bea.log" &
BEA=$!
sleep 40
kill $ANN 2>/dev/null
sleep 19     # a killed game is only noticed when the relay times it out (15 s)
kill $BEA $HOST 2>/dev/null
sleep 1
kill $RELAY $TTS 2>/dev/null
taskkill //IM whisper-server.exe //F > /dev/null 2>&1

fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
check "host heard both guests join"            'grep -q "peer joined 1 Ann" $OUT/host.log && grep -q "peer joined 2 Bea" $OUT/host.log'
check "guests joined as players 1 and 2"       'grep -q "joined as 1" $OUT/ann.log && grep -q "joined as 2" $OUT/bea.log'
check "host sees two other players moving"     'grep -q "sees 2 other player" $OUT/host.log'
check "each guest sees two other players"      'grep -q "sees 2 other player" $OUT/ann.log && grep -q "sees 2 other player" $OUT/bea.log'
check "positions actually change over time"    '[ $(grep -o "0@[-0-9.,]*" $OUT/ann.log | sort -u | wc -l) -gt 2 ]'
check "host and the others hear a guest leave" 'grep -q "peer left 1" $OUT/host.log && grep -q "peer left 1" $OUT/bea.log'
check "guests follow the host into night"      'grep -q "mood=night" $OUT/ann.log && grep -q "mood=night" $OUT/bea.log'
check "host keeps the first jacket; the guest who asked for it has another" 'grep -q -E "Jacket_[A-Za-z]*:0,Jacket_[A-Za-z]*:1" $OUT/bea.log'
check "when a guest leaves, their jacket goes back on the rail" 'grep "worn=" $OUT/bea.log | tail -1 | grep -v -q ":1"'
check "guest got a different jacket, seen by all" 'grep -q "Jacket_[A-Za-z]*:1" $OUT/host.log && grep -q "Jacket_[A-Za-z]*:1" $OUT/bea.log && grep -q "Jacket_[A-Za-z]*:1" $OUT/ann.log'
check "avatars arrive: a guest gets the host avatar, the host gets a guest avatar, the third player gets both" 'grep -q "avatar of 0 loaded" $OUT/ann.log && grep -q "avatar of 1 loaded" $OUT/host.log && grep -q "avatar of 0 loaded" $OUT/bea.log && grep -q "avatar of 1 loaded" $OUT/bea.log'
check "guests hear the host voice at a real level" 'grep -q -E "hears=\[0:0\.[0-9]*[1-9]" $OUT/ann.log'
check "captions: Ann (captions on) reads the host speech as text" 'grep -i -q "caption 0:.*kitchen" $OUT/ann.log'
check "captions: Bea (captions off) runs no speech recognition" '! grep -q "\[Talk\] caption" $OUT/bea.log'
check "voice my typing: Bea's game asked her speech service to say her line" 'grep -q "my typed line" $OUT/tts.log'
check "Ann got Bea's typed line as text, marked as voiced" 'grep -q "2 typed \"This is my typed line, spoken.\" (voiced" $OUT/ann.log'
check "Ann heard Bea's voiced line" 'grep -q -E "hears=\[[^]]*2:0\.[0-9]*[1-9]" $OUT/ann.log'
check "Ann did not caption Bea's voiced line a second time" '! grep -q "caption 2:" $OUT/ann.log'
check "relay logged the room"                  'grep -q "opened by" $OUT/relay.log && grep -q "joined room" $OUT/relay.log'
[ $fail = 0 ] && echo "multiplayer test passed" || echo "multiplayer test FAILED"
exit $fail
