#!/bin/bash
# Trading on the cloth, and a companion's own tools for it, the inventory and the gloves: a person and a companion (silent, nothing saved).
# usage: test_trade.sh [game folder]
cd "$(dirname "$0")"
GAME="${1:-Build}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47993
dotnet Relay/bin/Release/net8.0/together-relay.dll --key tradetest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key tradetest -tg-avatar none"
"$GAME/Together.exe" $A -tg-host -tg-name Ann -tg-tradetest -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A -tg-name Bee -tg-join $CODE -tg-ai -tg-ai-mind ollama -tg-ai-url http://127.0.0.1:9 -tg-ai-tradeprobe -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 420); do grep -aq "\[TradeTest\] done" "$D/host.log" 2>/dev/null && break; sleep 1; done
sleep 5
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'tradetest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
grep -ah "^\[TradeTest\]\|Exception" -A2 "$D/host.log" "$D/guest.log" | grep -a "Trade\|Exception\|  at " | cut -c1-520
echo "logs: $D"
grep -aq "done: everything" "$D/host.log" && grep -aq "finished: everything" "$D/guest.log"
