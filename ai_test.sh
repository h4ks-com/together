#!/bin/bash
# AI companion test: a stand-in player opens a room in the living room and keeps saying a recorded line (as voice);
# the AI joins in her own windowless copy, hears it, thinks with Ollama, walks and answers aloud. Nothing is saved.
cd "$(dirname "$0")"
ROOT_W="$(cygpath -w "$PWD")"
OUT=nettest; PORT=47940; KEY=aitest; SECS=${1:-150}
rm -f $OUT/aihost.log $OUT/aiher.log
[ -f local.env ] && . ./local.env      # your own test settings (not in git): TG_AI_AVATAR=<a .vrm for the AI>
AVATAR="${TG_AI_AVATAR:-none}"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/airelay.log 2>&1 & R=$!
sleep 2
G=Build/Together.exe
"$G" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none \
  -tg-pose "-21,-8,0,0" -tg-voicewav "$ROOT_W\\nettest\\${TG_AI_WAV:-ask.wav}" -logFile "$ROOT_W\\nettest\\aihost.log" & H=$!
for i in $(seq 1 40); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" $OUT/aihost.log 2>/dev/null | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
echo "room $CODE"
"$G" -batchmode -nographics -tg-ai -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-join $CODE -tg-name Mika -tg-avatar "$AVATAR" \
  -tg-ai-model qwen3.5:4b -tg-ai-url http://127.0.0.1:11434 -tg-captions -tg-voicetyping -logFile "$ROOT_W\\nettest\\aiher.log" & A=$!
sleep $SECS
kill $H $A $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1; taskkill //PID $A //F > /dev/null 2>&1
taskkill //IM whisper-server.exe //F > /dev/null 2>&1
echo "--- her"; grep -a "^\[AI\]\|^\[Talk\]\|Exception\|NullRef" $OUT/aiher.log | cut -c1-300 | head -60
echo "--- the stand-in player"; grep -a "^\[Talk\]\|^\[Net\] peer\|Exception" $OUT/aihost.log | cut -c1-200 | head -20
