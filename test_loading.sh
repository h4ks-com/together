#!/bin/bash
# The loading screen, timed (silent, nothing saved): a game with a screen presses Play and hosts, and is timed until its house,
# street, island and body are in; then a second game (no screen) comes into its house, is timed until the host's street,
# arrangement, the island and both bodies are in, and goes back home again.
# usage: test_loading.sh [game folder] [avatar.vrm|none]
cd "$(dirname "$0")"
GAME="${1:-Build}"; AV="${2:-$PWD/Build/Avatars/Hush.vrm}"; [ "$AV" != none ] && AV="$(cygpath -w "$AV")"; D="$(mktemp -d)"; W="$(cygpath -w "$D")"; P=47996
stop() { powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'loadtest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1; }
dotnet Relay/bin/Release/net8.0/together-relay.dll --key loadtest --port $P > /dev/null 2>&1 & R=$!
sleep 2
A="-batchmode -tg-autotest -tg-nojacket -tg-relay 127.0.0.1 -tg-port $P -tg-key loadtest -tg-loading"
"$GAME/Together.exe" $A -tg-avatar "$AV" -tg-host -tg-name Ann -logFile "$W\\host.log" > /dev/null 2>&1 &
for i in $(seq 1 90); do CODE=$(grep -ao "\[Net\] room code [A-Z0-9]*" "$D/host.log" 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
for i in $(seq 1 200); do grep -aq "\[Loading\] test done" "$D/host.log" 2>/dev/null && break; sleep 1; done
"$GAME/Together.exe" $A -nographics -tg-avatar "$AV" -tg-name Bee -tg-join $CODE -tg-loading-home -logFile "$W\\guest.log" > /dev/null 2>&1 &
for i in $(seq 1 240); do grep -aq "\[Loading\] test done" "$D/guest.log" 2>/dev/null && break; sleep 1; done
sleep 2; stop; kill $R 2>/dev/null
echo "== the host (with a screen)"; grep -a "^\[Loading\]\|^\[Town\] the island stands\|^\[Town\] steps the quick\|^\[Startup\]\|^\[Avatar\].*loaded in\|Exception" "$D/host.log" | cut -c1-420
echo "== the guest (no screen)"; grep -a "^\[Loading\]\|^\[Town\] the island stands\|^\[Startup\]\|^\[Street\] the host's\|Exception" "$D/guest.log" | cut -c1-420
echo "== checks"
bad=0
chk() { if [ "$1" = 1 ]; then echo "ok: $2"; else echo "WRONG: $2"; bad=1; fi; }
secs() { grep -ah "^\[Loading\] $1: up for" "$2" | head -1 | sed 's/.*up for \([0-9.]*\) s.*/\1/'; }
S=$(secs start "$D/host.log"); J=$(secs join "$D/guest.log"); H=$(secs home "$D/guest.log")
HOUSE=$(grep -ah "^\[Loading\] join: up for" "$D/guest.log" | sed 's/.*(house \([0-9.]*\) s.*/\1/')
chk "$([ -n "$S" ] && awk "BEGIN{exit !($S < 20)}" && echo 1)" "Play to playing in ${S:-never} s (under 20; aimed at 8 to 10)"
chk "$([ -n "$J" ] && awk "BEGIN{exit !($J < 20)}" && echo 1)" "coming into their house in ${J:-never} s (under 20)"
chk "$([ -n "$HOUSE" ] && awk "BEGIN{exit !($HOUSE < 20)}" && echo 1)" "their house was in after ${HOUSE:-never} s (not given up on at 25)"
chk "$([ -n "$H" ] && awk "BEGIN{exit !($H < 5)}" && echo 1)" "back home in ${H:-never} s"
chk "$( ! grep -ah "^\[Loading\] then:" "$D/host.log" "$D/guest.log" | grep -q "NOT" && [ $(cat "$D/host.log" "$D/guest.log" | grep -ac "^\[Loading\] then:") -ge 3 ] && echo 1)" "each time, the island stood and every body was in when it lifted"
chk "$(grep -aq "^\[Loading\] then:.*1 of 1 others with theirs (Ann)" "$D/guest.log" && echo 1)" "the guest saw the host, by name (Ann), with their body when it lifted"
chk "$(grep -aq "steps the quick way: the same" "$D/host.log" && echo 1)" "the stairs worked out the quick way are the whole house's"
chk "$( ! grep -aq "Exception" "$D/host.log" "$D/guest.log" && echo 1)" "no exceptions"
[ $bad = 0 ] && echo "== everything right" || echo "== SOMETHING WRONG"
echo "logs: $D"
