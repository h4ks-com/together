#!/bin/bash
# Footsteps: a silent companion copy (a body, no window, no sound, no mind) takes itself to bed; every step its feet take
# is written down. Steps should come at a walking rhythm, left and right, on the floor it is walking on.
# usage: test_steps.sh [game folder] [avatar.vrm]
cd "$(dirname "$0")"
GAME="${1:-Build}/Together.exe"; V="${2:-$USERPROFILE\\Downloads\\6459171730885057543.vrm}"; L="$(mktemp)"; P=47976
dotnet Relay/bin/Release/net8.0/together-relay.dll --key steptest --port $P > /dev/null 2>&1 & R=$!
sleep 2
"$GAME" -batchmode -nographics -tg-autotest -tg-nojacket -tg-avatar "$V" -tg-relay 127.0.0.1 -tg-port $P -tg-key steptest -tg-host -tg-name Walker -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-energy 0.02 -tg-steptest -logFile "$(cygpath -w "$L")" > /dev/null 2>&1 &
for i in $(seq 1 180); do grep -aq "\[AI\] asleep" "$L" 2>/dev/null && break; sleep 1; done
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'steptest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
echo "log: $L"
grep -a '^\[Step\]' "$L" | awk '{n++; k[$3]++; if (p) { d=$2-p; if (d<1) { s+=d; m++ } } p=$2} END { printf "%d steps, one every %.2f s;", n, m?s/m:0; for (x in k) printf " %s %d", x, k[x]; print "" }'
[ "$(grep -ac '^\[Step\]' "$L")" -gt 15 ] && echo PASS || { echo FAIL; exit 1; }
