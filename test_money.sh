#!/bin/bash
# Sending money: a local relay, a host and a guest (the built game, no window, no graphics, no sound; saving is off,
# so nobody's real bank is touched). Everyone starts with £20. The host's phone sends the guest money with a note;
# the guest's phone sends some back (through the host, who keeps the books); then the things the bank refuses.
# Takes about a minute.
cd "$(dirname "$0")"
KEY=moneytest
PORT=47953
OUT=moneytest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="Build/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none"
"$GAME" $COMMON -tg-name Hostess -tg-host -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name Guest -tg-join $CODE -logFile "$OUT/guest.log" &
GUEST=$!
for i in $(seq 1 60); do grep -q "joined as" $OUT/guest.log 2>/dev/null && grep -q "test key" $OUT/guest.log && break; sleep 1; done
sleep 4
osport() { grep -o "screens on [0-9]*" $1 | awk '{print $3}'; }
key() { grep -o "test key [0-9a-f]*" $1 | awk '{print $3}'; }
HO=$(osport $OUT/host.log); GO=$(osport $OUT/guest.log); HK=$(key $OUT/host.log); GK=$(key $OUT/guest.log)
fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
hpost() { curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d "$2" "http://127.0.0.1:$HO/bridge/$1"; }
gpost() { curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d "$2" "http://127.0.0.1:$GO/bridge/$1"; }
bal() { curl -s -H "X-Phone: $1" "http://127.0.0.1:$2/bridge/state" | grep -o '"wallet":{"balance":[0-9.]*' | grep -o '[0-9.]*$'; }

curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/h0.json
check "the host's bank lists the guest to pay, here now" 'grep -q "\"people\":\[{\"name\":\"Guest\",\"here\":true" $OUT/h0.json'
check "and not the host herself"                 '! grep -q "\"people\":\[[^]]*\"name\":\"Hostess\"" $OUT/h0.json'
echo "  (start: host $(bal $HK $HO), guest $(bal $GK $GO))"

hpost sendmoney '{"to":"Guest","amount":12.34,"note":"for the pizza"}' > $OUT/s1.json
check "the host sends the guest £12.34"          'grep -q "\"ok\":true" $OUT/s1.json && grep -q "Sent £12.34 to Guest" $OUT/s1.json'
sleep 2
check "the host has £7.66 left"                  '[ "$(bal $HK $HO)" = "7.66" ]'
check "the guest has £32.34"                     '[ "$(bal $GK $GO)" = "32.34" ]'
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/g1.json
check "the guest's statement says who from, with the note" 'grep -q "\"why\":\"from Hostess: for the pizza\",\"amount\":12.34" $OUT/g1.json'
check "the guest's game was told (as a companion's would be)" 'grep -q "\[Wallet\] Hostess sent me £12.34; I have £32.34" $OUT/guest.log'
check "the guest's bank lists the host to pay"   'grep -q "\"people\":\[{\"name\":\"Hostess\",\"here\":true" $OUT/g1.json'

gpost sendmoney '{"to":"hostess","amount":"5","note":""}' > $OUT/s2.json
check "the guest sends £5 back (through the host's books)" 'grep -q "\"ok\":true" $OUT/s2.json && grep -q "Sent £5.00 to Hostess" $OUT/s2.json'
sleep 2
check "the host has £12.66"                      '[ "$(bal $HK $HO)" = "12.66" ]'
check "the guest has £27.34"                     '[ "$(bal $GK $GO)" = "27.34" ]'
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/h2.json
check "the host's statement has both"            'grep -q "\"why\":\"to Guest: for the pizza\",\"amount\":-12.34" $OUT/h2.json && grep -q "\"why\":\"from Guest\",\"amount\":5" $OUT/h2.json'

gpost sendmoney '{"to":"Hostess","amount":1000}' > $OUT/s3.json
check "more than you have is refused"            'grep -q "\"ok\":false" $OUT/s3.json && grep -q "Not enough money: you have £27.34" $OUT/s3.json'
hpost sendmoney '{"to":"Hostess","amount":1}' > $OUT/s4.json
check "your own account is refused"              'grep -q "\"ok\":false" $OUT/s4.json && grep -q "your own account" $OUT/s4.json'
hpost sendmoney '{"to":"Nobody","amount":1}' > $OUT/s5.json
check "someone the bank doesn't know is refused" 'grep -q "\"ok\":false" $OUT/s5.json && grep -q "know anyone called Nobody" $OUT/s5.json'
hpost sendmoney '{"to":"Guest","amount":0.004}' > $OUT/s6.json
check "less than a penny is refused"             'grep -q "\"ok\":false" $OUT/s6.json'
hpost sendmoney '{"to":"Guest","amount":-5}' > $OUT/s7.json
check "a minus amount is refused"                'grep -q "\"ok\":false" $OUT/s7.json'
sleep 1
check "and nothing moved"                        '[ "$(bal $HK $HO)" = "12.66" ] && [ "$(bal $GK $GO)" = "27.34" ]'
check "the phone has Send money"                 'curl -s "http://127.0.0.1:$HO/os/os.js" | grep -q "sendmoney" && curl -s "http://127.0.0.1:$HO/os/index.html" | grep -q "chatPay"'

kill $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null
check "no errors in the logs"                    '! grep -E "Exception|\[Phone\].*error" $OUT/host.log $OUT/guest.log | grep -v "^.*Shader\|DllNotFound" | grep -q .'
exit $fail
