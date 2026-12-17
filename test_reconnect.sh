#!/bin/bash
# The relay forgets everybody in the middle of a game: the host opens the room again and the guest goes back in by
# themselves (silent, nothing saved). usage: test_reconnect.sh [game folder] [relay dll]
cd "$(dirname "$0")"
GAME="${1:-Build_apps}"; RELAY="${2:-Relay/bin/Release/net8.0/together-relay.dll}"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47991
relay() { dotnet "$RELAY" --key rectest --port $P >> "$D/relay.log" 2>&1 & R=$!; }
relay; sleep 2
A="-batchmode -nographics -tg-autotest -tg-nojacket -tg-avatar none -tg-relay 127.0.0.1 -tg-port $P -tg-key rectest"
"$GAME/Together.exe" $A -tg-host -tg-name Ann -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 90); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
"$GAME/Together.exe" $A -tg-name Bee -tg-join $CODE -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 90); do grep -aq "\[Net\] joined as" "$D/guest.log" 2>/dev/null && break; sleep 1; done
sleep 15; kill -9 $R; sleep 1; relay
for i in $(seq 1 60); do [ "$(grep -ac "\[Net\] joined as" "$D/guest.log")" -ge 2 ] && break; sleep 1; done; sleep 6
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'rectest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
kill $R 2>/dev/null
for w in host guest; do echo "== $w"; grep -aE "\[Net\] (room code|joined|peer joined|disconnected|the connection|the room)|^[A-Za-z.]*Exception" "$D/$w.log" | cut -c1-200; grep -a "\[Net\] sees" "$D/$w.log" | tail -1 | cut -c1-90; done
[ "$(grep -ac "\[Net\] joined as" "$D/guest.log")" -ge 2 ] && echo "ok: back together after $((i)) s" || echo "WRONG: the guest never got back in"
echo "logs: $D"
