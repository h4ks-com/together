#!/bin/bash
# AI companion scenario test: a stand-in player acts out nettest/<scene>.txt; the AI lives alongside. Nothing is saved
# except her own memory file (ai/<name>-memory.json), which is hers.
cd "$(dirname "$0")"
ROOT_W="$(cygpath -w "$PWD")"
OUT=nettest; PORT=47960; KEY=aiscene; SCENE=${1:-scene1}; SECS=${2:-300}; NAME=${3:-Hana}
rm -f $OUT/schost.log $OUT/scher.log
[ -f local.env ] && . ./local.env      # your own test settings (not in git): TG_AI_AVATAR=<a .vrm for the AI>
AVATAR="${TG_AI_AVATAR:-none}"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/screlay.log 2>&1 & R=$!
sleep 2
G=Build/Together.exe
"$G" -batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-name Val -tg-host -tg-avatar none \
  -tg-script "$ROOT_W\\nettest\\$SCENE.txt" -logFile "$ROOT_W\\nettest\\schost.log" & H=$!
for i in $(seq 1 40); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" $OUT/schost.log 2>/dev/null | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$G" -batchmode -nographics -tg-ai -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-join $CODE -tg-name $NAME -tg-avatar "$AVATAR" \
  -tg-ai-model qwen3.5:4b -tg-ai-url http://127.0.0.1:11434 -tg-captions -tg-voicetyping ${TG_AI_EXTRA} -logFile "$ROOT_W\\nettest\\scher.log" & A=$!
sleep $SECS
kill $H $A $R 2>/dev/null; taskkill //PID $H //F > /dev/null 2>&1; taskkill //PID $A //F > /dev/null 2>&1
taskkill //IM whisper-server.exe //F > /dev/null 2>&1
grep -a "^\[AI\]\|^\[Script\]\|Exception\|NullRef" $OUT/scher.log $OUT/schost.log | sed 's/^nettest\/sc\(her\|host\).log://' | grep -av "way to \|its collider\|rooms she\|map of\|cut [0-9]" > $OUT/scene.out
wc -l < $OUT/scene.out
