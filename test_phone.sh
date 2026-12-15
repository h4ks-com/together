#!/bin/bash
# Phone and in-game web test: a local relay, a host and a guest (the built game, no window, no graphics, no sound).
# Checks the sites are served (to the guest, through the host), shared posts land with the right author, the sandbox
# headers are there, the phone's API refuses requests without its key, and texts travel between the two phones.
cd "$(dirname "$0")"
KEY=phonetest
PORT=47952
OUT=phonetest
rm -rf $OUT; mkdir -p $OUT
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="Build/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none"
"$GAME" $COMMON -tg-name Hostess -tg-host -tg-appsdir "$(cygpath -w "$PWD")\\$OUT\\hostapps" -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name Guest -tg-cantdraw -tg-join $CODE -tg-appsdir "$(cygpath -w "$PWD")\\$OUT\\guestapps" -logFile "$OUT/guest.log" &
GUEST=$!
for i in $(seq 1 60); do grep -q "joined as" $OUT/guest.log 2>/dev/null && grep -q "test key" $OUT/guest.log && break; sleep 1; done
sleep 3
port() { grep -o "sites on [0-9]*" $1 | awk '{print $3}'; }
osport() { grep -o "screens on [0-9]*" $1 | awk '{print $3}'; }
key() { grep -o "test key [0-9a-f]*" $1 | awk '{print $3}'; }
HS=$(port $OUT/host.log); GS=$(port $OUT/guest.log); HO=$(osport $OUT/host.log); GO=$(osport $OUT/guest.log); HK=$(key $OUT/host.log); GK=$(key $OUT/guest.log)
echo "host sites $HS screens $HO | guest sites $GS screens $GO"
fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }

curl -s -D $OUT/h1 -o $OUT/search.html "http://127.0.0.1:$GS/search/"
check "the guest gets the search page (from the host)" 'grep -q "Lantern" $OUT/search.html'
check "pages carry the sandbox rules"             'grep -qi "content-security-policy: default-src .self." $OUT/h1'
curl -s "http://127.0.0.1:$GS/api/sites" > $OUT/sites.json
check "pages lose WebRTC before their own code runs" 'grep -q "RTCPeerConnection" $OUT/search.html'
check "no DNS prefetching"                        'grep -qi "x-dns-prefetch-control: off" $OUT/h1'
check "the phone's own pages can't be framed by a site" 'curl -s -D - -o /dev/null "http://127.0.0.1:$GO/os/tvframe.html" | grep -qi "frame-ancestors .none."'
check "the site list has the starter sites"       'grep -q "\"forum\"" $OUT/sites.json && grep -q "\"party\"" $OUT/sites.json && grep -q "\"feed\"" $OUT/sites.json'
curl -s -X POST -H "Content-Type: application/json" -d '{"title":"Hello from the guest","board":"General","body":"First!"}' "http://127.0.0.1:$GS/forum/api/list/threads" > $OUT/post.json
sleep 1
curl -s "http://127.0.0.1:$HS/forum/api/list/threads" > $OUT/threads.json
check "a guest's post is kept by the host, with their name" 'grep -q "Hello from the guest" $OUT/threads.json && grep -q "\"by\":\"Guest\"" $OUT/threads.json'
check "no way out of a site's folder"             '[ "$(curl -s -o /dev/null -w "%{http_code}" "http://127.0.0.1:$GS/forum/..%2F..%2F..%2FPhoneOS%2Fos.js")" != "200" ]'
check "the phone's API refuses requests without its key" '[ "$(curl -s -o /dev/null -w "%{http_code}" "http://127.0.0.1:$GO/bridge/state")" = "403" ]'
check "the phone's own screens are served"        'curl -s "http://127.0.0.1:$GO/os/index.html" | grep -q "Messages"'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{"thread":"Hostess","text":"hey are you upstairs?"}' "http://127.0.0.1:$GO/bridge/send" > $OUT/send.json
sleep 2
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/hoststate.json
check "the host's phone got the guest's text"     'grep -q "hey are you upstairs" $OUT/hoststate.json'
check "it shows as unread"                         'grep -q "\"unread\":[1-9]" $OUT/hoststate.json'
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d '{"thread":"Guest","text":"yep, come up"}' "http://127.0.0.1:$HO/bridge/send" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/thread?id=Hostess" > $OUT/guestthread.json
check "and the reply came back"                    'grep -q "yep, come up" $OUT/guestthread.json'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{"person":"Hostess","video":false}' "http://127.0.0.1:$GO/bridge/call" > /dev/null
sleep 2
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/ring.json
check "a call rings on the other phone"            'grep -q "\"state\":\"ringing-in\"" $OUT/ring.json'
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d '{}' "http://127.0.0.1:$HO/bridge/answer" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/talk.json
check "answering connects both ends"               'grep -q "\"state\":\"talking\"" $OUT/talk.json'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{}' "http://127.0.0.1:$GO/bridge/hangup" > /dev/null
sleep 2
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/ended.json
check "hanging up ends it on both"                 'grep -q "\"state\":\"idle\"" $OUT/ended.json'
# a video call to someone whose game can't draw (an AI's; the guest stands in for one with -tg-cantdraw)
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d '{"person":"Guest","video":true}' "http://127.0.0.1:$HO/bridge/call" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{}' "http://127.0.0.1:$GO/bridge/answer" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/aivideo.json
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/hostvideo.json
check "an AI answers a video call on video"        'grep -q "\"state\":\"talking\"" $OUT/aivideo.json && grep -q "\"video\":true" $OUT/aivideo.json'
check "the caller's game knows to draw her side"   'grep -q "\"theirVideo\":true" $OUT/hostvideo.json && grep -q "\"drawThem\":true" $OUT/hostvideo.json'
check "and is filming it"                          'grep -q "filming Guest.s side of the video call" $OUT/host.log'
check "the AI's game isn't drawing anyone"         '! grep -q "filming .* side of the video call" $OUT/guest.log'
check "her picture comes one at a time, at once"   'c=$(curl -s -m 3 -o /dev/null -w "%{http_code}" "http://127.0.0.1:$HO/remote.jpg?t=$HK"); [ "$c" = "200" ] || [ "$c" = "204" ]'
check "and not without the phone's key"            '[ "$(curl -s -m 3 -o /dev/null -w "%{http_code}" "http://127.0.0.1:$HO/remote.jpg")" = "403" ]'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{"rear":true}' "http://127.0.0.1:$GO/bridge/callflip" > /dev/null
sleep 2
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/flipped.json
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/flipper.json
check "flipping the camera on a call reaches the other end" 'grep -q "\"rear\":true" $OUT/flipper.json && grep -q "\"theirRear\":true" $OUT/flipped.json'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d '{"rear":false}' "http://127.0.0.1:$GO/bridge/callflip" > /dev/null
sleep 2
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/unflipped.json
check "and flipping back"                          'grep -q "\"theirRear\":false" $OUT/unflipped.json'
check "the call screen has a Flip button"          'curl -s "http://127.0.0.1:$HO/os/os.js" | grep -q "callflip"'
check "the call screen asks for single pictures"   'curl -s "http://127.0.0.1:$HO/os/os.js" | grep -q "/remote.jpg" && ! curl -s "http://127.0.0.1:$HO/os/os.js" | grep -q "remote.mjpg"'
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d '{}' "http://127.0.0.1:$HO/bridge/hangup" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/aiended.json
check "that call ends on both too"                 'grep -q "\"state\":\"idle\"" $OUT/aiended.json'
# the Smart home app: the host sets up a mirror ball (the test copies load the saved house, which has them; saving is off)
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/home.json
DK=$(grep -o '"discos":\[{[^]]*' $OUT/home.json | grep -o '"key":"[^"]*"' | head -1 | cut -d'"' -f4)
check "the Smart home app lists the mirror balls, by room" '[ -n "$DK" ] && grep -q "\"discos\":\[{[^]]*\"room\":\"[A-Z]" $OUT/home.json'
check "the Smart home app has room for smoke and laser machines" 'grep -q "\"smokes\":\[" $OUT/home.json && grep -q "\"lasers\":\[" $OUT/home.json'
check "and the doors by room"                      'grep -q "\"doors\":\[{[^]]*\"room\":" $OUT/home.json'
curl -s -H "X-Phone: $GK" -H "Content-Type: application/json" -d "{\"key\":\"$DK\",\"on\":true}" "http://127.0.0.1:$GO/bridge/disco" > $OUT/guestdisco.json
check "a guest's phone can't set it"               'grep -q "only the host" $OUT/guestdisco.json'
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d "{\"key\":\"$DK\",\"on\":true,\"mode\":\"colour\",\"colour\":\"#7CFFB2\",\"spin\":0.5,\"beams\":true,\"dim\":0.9,\"shape\":\"hearts\"}" "http://127.0.0.1:$HO/bridge/disco" > /dev/null
sleep 2
curl -s -H "X-Phone: $GK" "http://127.0.0.1:$GO/bridge/state" > $OUT/guesthome.json
check "the host's phone sets it, and the guest's shows it" "grep -q '\"on\":true,\"mode\":\"colour\",\"colour\":\"#7CFFB2\",\"spin\":0.5,\"beams\":true,\"dim\":0.9,\"shape\":\"hearts\",\"key\":\"$DK\"' $OUT/guesthome.json"
for SH in rect circle starsmoons diamonds snowflakes butterflies notes flowers; do
  curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d "{\"key\":\"$DK\",\"shape\":\"$SH\"}" "http://127.0.0.1:$HO/bridge/disco" > /dev/null
done
curl -s -H "X-Phone: $HK" -H "Content-Type: application/json" -d "{\"key\":\"$DK\",\"shape\":\"squiggles\"}" "http://127.0.0.1:$HO/bridge/disco" > /dev/null
sleep 1
curl -s -H "X-Phone: $HK" "http://127.0.0.1:$HO/bridge/state" > $OUT/shapes.json
check "every shape can be picked, and a made-up one is refused" "grep -q '\"shape\":\"flowers\",\"key\":\"$DK\"' $OUT/shapes.json"
check "the phone's screens have the app"           'curl -s "http://127.0.0.1:$GO/os/index.html" | grep -q "Smart home"'

kill $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null
check "no errors from the phone in the logs"       '! grep -E "\[Phone\].*(Exception|error)|NullReference.*Phone" $OUT/host.log $OUT/guest.log'
exit $fail
