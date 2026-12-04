#!/bin/bash
# host stands facing the watcher; the watcher photographs them
cd "$(dirname "$0")"
ROOT_W="$(cygpath -w "$PWD")"
[ -f local.env ] && . ./local.env      # your own test settings (not in git), e.g. TG_AVATAR_A / TG_AVATAR_B
OUT=nettest; PORT=47913; KEY=posetest
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/prelay.log 2>&1 & R=$!
sleep 2
G=Build/Together.exe
C="-screen-fullscreen 0 -screen-width 960 -screen-height 720 -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest"
"$G" $C -tg-name Host -tg-host -tg-avatar "$1" -tg-pose "${5:--7},${6:--3.6},${4:-0},$2" $3 -tg-probe -logFile "$ROOT_W\\nettest\\phost.log" & H=$!
for i in $(seq 1 40); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/phost.log 2>/dev/null | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$G" $C -tg-name Watcher -tg-avatar none -tg-join $CODE -tg-pose "${5:--7},${7:--0.6},180,14" -tg-probe -tg-shot "$ROOT_W\\nettest\\pose.png" -logFile "$ROOT_W\\nettest\\pwatch.log" & W=$!
sleep 30
kill $H $W $R 2>/dev/null
