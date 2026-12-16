#!/bin/bash
# Videos on the phone and live to the TV: a silent copy that can draw (no window) films ten seconds, the film is checked,
# an .mp4 put on an in-game page comes back as something the page can play, and the camera goes live on the TV.
# usage: test_video.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}/Together.exe"; OUT="$(mktemp -d)"; P=47975; FF="$PWD/Build/Tools/ffmpeg/ffmpeg.exe"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key videotest --port $P > /dev/null 2>&1 & R=$!
sleep 2
"$GAME" -batchmode -tg-autotest -tg-nojacket -tg-avatar none -tg-relay 127.0.0.1 -tg-port $P -tg-key videotest -tg-host -tg-name Filmer -logFile "$(cygpath -w "$OUT/log")" > /dev/null 2>&1 &
for i in $(seq 1 90); do grep -aq "test key" "$OUT/log" 2>/dev/null && grep -aq "room code" "$OUT/log" && break; sleep 1; done
sleep 8
S=$(grep -ao "sites on [0-9]*" "$OUT/log" | head -1 | awk '{print $3}'); O=$(grep -ao "screens on [0-9]*" "$OUT/log" | head -1 | awk '{print $3}'); K=$(grep -ao "test key [0-9a-f]*" "$OUT/log" | head -1 | awk '{print $3}')
b() { curl -s -m 60 -H "X-Phone: $K" -H "Content-Type: application/json" -d "$2" "http://127.0.0.1:$O/bridge/$1"; }
fail=0; check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
b videostart '{"selfie":false}' > /dev/null; sleep 10
F=$(b videostop '{}' | grep -o '[0-9a-z-]*\.webm')
curl -s -o "$OUT/film.webm" "http://127.0.0.1:$O/media/$F?t=$K"
I=$("$FF" -hide_banner -i "$(cygpath -w "$OUT/film.webm")" 2>&1); echo "$I" | grep -E "Duration|Stream"
check "a film is VP8 with sound"            'echo "$I" | grep -q "Video: vp8" && echo "$I" | grep -q "Audio: opus"'
check "it is about ten seconds long"        'echo "$I" | grep -qE "Duration: 00:00:(09|1[0-3])"'
check "a part of it can be asked for"       '[ "$(curl -s -o /dev/null -w "%{http_code} %{size_download}" -H "Range: bytes=100-199" "http://127.0.0.1:$O/media/$F?t=$K")" = "206 100" ]'
"$FF" -y -hide_banner -loglevel error -f lavfi -i testsrc=s=640x480:r=15 -t 3 -c:v libx264 "$(cygpath -w "$OUT/old.mp4")"
U=$(curl -s -H "Content-Type: video/mp4" --data-binary @"$OUT/old.mp4" "http://127.0.0.1:$S/feed/api/upload" | grep -o '/feed/files/[^"]*')
curl -s -o "$OUT/back" -D "$OUT/h" "http://127.0.0.1:$S$U"
check "an old .mp4 comes back playable"     'grep -qi "video/webm" "$OUT/h" && "$FF" -hide_banner -i "$(cygpath -w "$OUT/back")" 2>&1 | grep -q "Video: vp8"'
rm -f "$LOCALAPPDATA/../LocalLow/Together/Together/sites-data$U"      # (the test's own upload)
b live '{"on":true}'; echo; sleep 14
check "the camera is live on the TV"        'grep -aq "\[TV\] last 5 s: [1-9]" "$OUT/log"'
grep -a "\[TV\]" "$OUT/log" | tail -4 | cut -c1-200
b live '{"on":false}' > /dev/null; b deletemedia "{\"file\":\"$F\"}" > /dev/null
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'videotest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null; echo "logs: $OUT"; [ $fail = 0 ] && echo PASS || { echo FAIL; exit 1; }
