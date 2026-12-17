#!/bin/bash
# Face emoji as Drama 3's acting tags: the lines themselves, then what is really sent to the voice service when typed (silent, nothing saved).
# usage: test_acting.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"
node -e 'require("http").createServer((q,s)=>{let b="";q.on("data",d=>b+=d);q.on("end",()=>{console.log("sent to "+q.url.slice(1)+": "+JSON.parse(b).input);s.statusCode=500;s.end()})}).listen(47995,"127.0.0.1")' > "$D/sent.txt" 2>&1 & S=$!
"$GAME/Together.exe" -batchmode -nographics -tg-autotest -tg-name T -tg-avatar none -tg-relay 127.0.0.1 -tg-port 47999 -tg-key actingtest -tg-actingtest -logFile "$W\\log.txt" > /dev/null 2>&1 &
for i in $(seq 1 90); do grep -aq "\[Acting\] typed" "$D/log.txt" 2>/dev/null && break; sleep 1; done
sleep 1
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'actingtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $S 2>/dev/null
grep -a "^\[Acting\]\|Exception" -A1 "$D/log.txt" | grep -a "Acting\|Exception"; cat "$D/sent.txt"; echo "logs: $D"
grep -aq "\[Acting\] done: everything" "$D/log.txt"
