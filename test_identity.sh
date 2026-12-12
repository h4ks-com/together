#!/bin/bash
# Names tied to computers: a local relay, a host and guests (the built game, no window, no graphics, no sound; saving
# is off, so nobody's real book or bank is touched). Each guest's "computer" is a key file of its own in identitytest/.
#   - a guest shows the host its key and is let in; another guest sees it only then
#   - a second "Guest" from another computer is turned away (while the first is here, and after it has gone)
#   - someone using the host's own name is turned away
#   - the first Guest's computer comes back as "Guesty": let in, and its money follows it; "Guest" is still its name
#   - a game that never shows its key (an older Together) is turned away after 20 s, and nobody acts on what it sent
#   - a host that never asks (an older Together): guests take everyone at their word after a few seconds
# Takes about three minutes.
cd "$(dirname "$0")"
KEY=identitytest
PORT=47963
OUT=identitytest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="Build/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none"
PIDS="$RELAY"
fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
waitfor() { for i in $(seq 1 $3); do grep -q "$2" $1 2>/dev/null && return 0; sleep 1; done; return 1; }
code() { grep -o "\[Net\] room code [A-Z0-9]*" $1 2>/dev/null | head -1 | awk '{print $4}'; }
# guest <log> <name> <keyfile> <code> [extra flags]
guest() { "$GAME" $COMMON -tg-name "$2" -tg-idfile "$(cygpath -w "$PWD/$OUT/$3")" -tg-join "$4" $5 -logFile "$OUT/$1.log" > /dev/null 2>&1 & echo $!; }

"$GAME" $COMMON -tg-name Hostess -tg-host -logFile "$OUT/host.log" > /dev/null 2>&1 &
HOST=$!; PIDS="$PIDS $HOST"
waitfor $OUT/host.log "room code" 60 || { echo "FAIL: no room"; kill $PIDS; exit 1; }
CODE=$(code $OUT/host.log)

A=$(guest a1 Guest a.key $CODE); PIDS="$PIDS $A"
waitfor $OUT/a1.log "the host knows who I am" 60
check "a guest shows its key and the host lets it in"   'grep -q "\[Identity\] Guest is who they say" $OUT/host.log && grep -q "\[Identity\] the host knows who I am" $OUT/a1.log'
check "its key was made and kept in its own file"       'grep -q "made a new key" $OUT/a1.log && [ -s $OUT/a.key ]'
check "the host saw it come in only once it was checked" '[ $(grep -n "Guest is who they say" $OUT/host.log | head -1 | cut -d: -f1) -lt $(grep -n "peer joined [0-9]* Guest" $OUT/host.log | head -1 | cut -d: -f1) ]'

F=$(guest f1 Friend f.key $CODE); PIDS="$PIDS $F"
waitfor $OUT/f1.log "the host knows who I am" 60
sleep 3
check "guests know the host by name"                   'grep -q "peer joined 0 Hostess" $OUT/a1.log && grep -q "peer joined 0 Hostess" $OUT/f1.log'
check "a second guest sees the first, and the first sees it" 'grep -q "peer joined [0-9]* Guest" $OUT/f1.log && grep -q "peer joined [0-9]* Friend" $OUT/a1.log'

B=$(guest b1 Guest b.key $CODE); PIDS="$PIDS $B"
waitfor $OUT/b1.log "the host removed me" 60
check "a second Guest (another computer) is turned away while the first is here" 'grep -q "the host removed me: Someone called Guest is already in this room" $OUT/b1.log'
C=$(guest c1 Hostess c.key $CODE); PIDS="$PIDS $C"
waitfor $OUT/c1.log "the host removed me" 60
check "someone using the host's own name is turned away" 'grep -q "the host removed me: Hostess is the host.s own name" $OUT/c1.log'
sleep 2
check "the others never saw them come in"               '! grep -q "peer joined [1-9][0-9]* Hostess" $OUT/a1.log $OUT/f1.log && [ $(grep -c "peer joined [0-9]* Guest\b" $OUT/f1.log) -eq 1 ]'

kill $A 2>/dev/null; waitfor $OUT/host.log "peer left 1" 40; sleep 1
B2=$(guest b2 Guest b.key $CODE); PIDS="$PIDS $B2"
waitfor $OUT/b2.log "the host removed me" 60
check "with the first Guest gone, another computer still can't be Guest" 'grep -q "Someone else is already known in this house as Guest" $OUT/b2.log'

A2=$(guest a2 Guesty a.key $CODE); PIDS="$PIDS $A2"
waitfor $OUT/a2.log "the host knows who I am" 60
sleep 2
check "the first computer comes back as Guesty: let in, its key read from its file" 'grep -q "Guesty is who they say" $OUT/host.log && grep -q "key is .* (read in" $OUT/a2.log'
check "and its money follows it"                       'grep -q "\[People\] Guest (.*) is now called Guesty: their money follows them" $OUT/host.log && grep -q "\[Wallet\] Guest.s account is now Guesty.s" $OUT/host.log'
D=$(guest d1 Guest d.key $CODE); PIDS="$PIDS $D"
waitfor $OUT/d1.log "the host removed me" 60
check "Guest is still that computer's name"            'grep -q "Someone else is already known in this house as Guest" $OUT/d1.log'

E=$(guest e1 Olden e.key $CODE -tg-noproof); PIDS="$PIDS $E"
waitfor $OUT/host.log "Olden's game didn't show who they are" 40
check "a game that never shows its key is turned away after 20 s" 'grep -q "Olden.s game didn.t show who they are" $OUT/host.log'
waitfor $OUT/e1.log "the host removed me" 10
check "and told to update"                             'grep -q "the host removed me: This house needs a newer Together" $OUT/e1.log'
check "nobody acted on anything it sent"               '! grep -q "peer joined [0-9]* Olden" $OUT/host.log $OUT/a2.log $OUT/f1.log'

# an older host, which never asks
"$GAME" $COMMON -tg-name Oldhost -tg-host -tg-noask -logFile "$OUT/oldhost.log" > /dev/null 2>&1 &
OH=$!; PIDS="$PIDS $OH"
waitfor $OUT/oldhost.log "room code" 60
CODE2=$(code $OUT/oldhost.log)
G=$(guest g1 Gina g.key $CODE2); PIDS="$PIDS $G"
waitfor $OUT/g1.log "joined as" 60
H=$(guest h1 Hal h.key $CODE2); PIDS="$PIDS $H"
waitfor $OUT/h1.log "doesn't check who people are" 60
sleep 3
check "under a host that never asks, guests take everyone at their word" 'grep -q "doesn.t check who people are" $OUT/g1.log && grep -q "peer joined [0-9]* Hal" $OUT/g1.log && grep -q "peer joined [0-9]* Gina" $OUT/h1.log'

kill $PIDS 2>/dev/null; sleep 1
# (and any copy the shell lost track of)
powershell -NoProfile -Command "Get-CimInstance Win32_Process | Where-Object { \$_.CommandLine -like '*identitytest*' -and \$_.Name -ne 'powershell.exe' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" 2>/dev/null
check "no errors in the logs"                          '! grep -E "Exception" $OUT/*.log | grep -v "Shader\|DllNotFound" | grep -q .'
exit $fail
