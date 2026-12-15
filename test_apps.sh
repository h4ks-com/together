#!/bin/bash
# The App Store: a local relay, a host and a guest (the built game, no window, no graphics, no sound). Both keep the
# house's apps, installs and app data in this test's own folder (-tg-appsdir), never the player's. Checks the list,
# starter apps, the host making and adding apps, a guest getting one (its own copy, then an update), notifications,
# badges, removing apps from a phone and from the house (and putting them back), old site.json folders, and that only
# the host can change the house's apps. Usage: ./test_apps.sh [game folder, default Build_apps]
cd "$(dirname "$0")"
GAMEDIR=${1:-Build_apps}
KEY=appstest
PORT=47961
OUT=appstest
rm -rf $OUT; mkdir -p $OUT/hostdata/inbox $OUT/hostdata/apps $OUT/guestdata
ROOT_W="$(cygpath -w "$PWD")"
# an app waiting in the host's "Downloads" (the test's inbox), and an old in-game site dropped in the apps folder
cp -r Web_src/AppKit/example $OUT/hostdata/inbox/hello
sed -i 's/"name": "Pinboard"/"name": "Hello board"/' $OUT/hostdata/inbox/hello/app.json
mkdir -p $OUT/hostdata/apps/oldsite
echo '{ "title": "Old Site", "description": "made before apps", "icon": "🕰" }' > $OUT/hostdata/apps/oldsite/site.json
echo '<!doctype html><title>Old</title><p>old site page</p>' > $OUT/hostdata/apps/oldsite/index.html
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="$GAMEDIR/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none"
"$GAME" $COMMON -tg-name AppHost -tg-host -tg-appsdir "$ROOT_W\\$OUT\\hostdata" -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name AppGuest -tg-join $CODE -tg-appsdir "$ROOT_W\\$OUT\\guestdata" -logFile "$OUT/guest.log" &
GUEST=$!
for i in $(seq 1 60); do grep -q "joined as" $OUT/guest.log 2>/dev/null && grep -q "test key" $OUT/guest.log && break; sleep 1; done
sleep 4
port() { grep -o "sites on [0-9]*" $1 | awk '{print $3}'; }
osport() { grep -o "screens on [0-9]*" $1 | awk '{print $3}'; }
key() { grep -o "test key [0-9a-f]*" $1 | awk '{print $3}'; }
HS=$(port $OUT/host.log); GS=$(port $OUT/guest.log); HO=$(osport $OUT/host.log); GO=$(osport $OUT/guest.log); HK=$(key $OUT/host.log); GK=$(key $OUT/guest.log)
echo "host sites $HS screens $HO | guest sites $GS screens $GO"
fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
hb() { curl -s -m 60 -H "X-Phone: $HK" -H "Content-Type: application/json" ${2:+-d "$2"} "http://127.0.0.1:$HO/bridge/$1"; }
gb() { curl -s -m 60 -H "X-Phone: $GK" -H "Content-Type: application/json" ${2:+-d "$2"} "http://127.0.0.1:$GO/bridge/$1"; }
app() { grep -o "{[^{}]*\"id\":\"$2\"[^{}]*}" $1; }      # one app's line from a saved list

hb apps > $OUT/h1.json
gb apps > $OUT/g1.json
check "the host's App Store lists the starter apps"         'for a in feed forum news party search videos; do app $OUT/h1.json $a | grep -q "\"installed\":true" || exit 1; done'
check "a guest new to the house begins with them too"       'for a in feed forum news videos; do app $OUT/g1.json $a | grep -q "\"installed\":true" || exit 1; done'
check "the toolkit isn't listed as an app"                  '! grep -q "\"id\":\"kit\"" $OUT/h1.json'
check "each app has its name, maker, size, version and icon" 'app $OUT/g1.json forum | grep -q "\"name\":\"The Hearth\".*\"author\":\"Together\".*\"version\":\"1.1\".*\"build\":\"[0-9a-f]\{12\}\".*\"size\":[1-9]" && app $OUT/g1.json forum | grep -q "\"iconFile\":\"icon.svg\""'
check "an old site.json folder loads as an app"             'app $OUT/h1.json oldsite | grep -q "\"name\":\"Old Site\".*\"installed\":false"'
check "the guest is told it isn't the house's manager"      'grep -q "\"manage\":false" $OUT/g1.json && grep -q "\"manage\":true" $OUT/h1.json'
check "the guest gets an app's icon (a picture, from the host)" '[ "$(curl -s -o /dev/null -w "%{http_code} %{content_type}" "http://127.0.0.1:$GO/appicon/forum?t=$GK")" = "200 image/svg+xml" ]'
check "and not without the phone's key"                     '[ "$(curl -s -o /dev/null -w "%{http_code}" "http://127.0.0.1:$GO/appicon/forum")" = "403" ]'

# ---- only the host changes the house's apps
gb appsnew '{"name":"Sneaky"}' > $OUT/gnew.json
check "a guest can't make an app in the house"              'grep -q "only the host" $OUT/gnew.json && [ ! -d $OUT/hostdata/apps/sneaky ] && [ ! -d $OUT/guestdata/apps/sneaky ]'
gb appsdrop '{"id":"forum"}' > $OUT/gdrop.json
check "or take one out"                                      'grep -q "only the host" $OUT/gdrop.json'
hb appsnew '{"name":"Chore chart"}' > $OUT/hnew.json
check "the host makes a new app from the example"           'grep -q "\"ok\":true" $OUT/hnew.json && grep -q "\"id\":\"chore-chart\"" $OUT/hnew.json && grep -q "\"name\": \"Chore chart\"" $OUT/hostdata/apps/chore-chart/app.json'
check "and the guide is put in the apps folder"             '[ -f "$OUT/hostdata/apps/How to make an app.md" ]'
hb appsget '{"id":"chore-chart"}' > $OUT/hget.json
check "the host gets it on their own phone"                 'grep -q "\"ok\":true" $OUT/hget.json'
sleep 1
gb apps > $OUT/g2.json
check "the guest's App Store has it, not yet got"           'app $OUT/g2.json chore-chart | grep -q "\"installed\":false"'

# ---- a guest gets it: the files come from the host, then its pages from the guest's own copy
gb appsget '{"id":"chore-chart"}' > $OUT/gget.json
check "the guest gets it"                                    'grep -q "\"ok\":true" $OUT/gget.json'
check "its files are kept on the guest's computer"           'ls $OUT/guestdata/apps-cache/*/chore-chart/index.html > /dev/null 2>&1 && ls $OUT/guestdata/apps-cache/*/chore-chart/.build > /dev/null 2>&1'
gb apps > $OUT/g3.json
check "it shows as installed, up to date"                    'app $OUT/g3.json chore-chart | grep -q "\"installed\":true.*\"update\":false"'
curl -s "http://127.0.0.1:$GS/chore-chart/" > $OUT/chore1.html
check "the guest opens it"                                   'grep -q "Pinboard" $OUT/chore1.html && grep -q "RTCPeerConnection" $OUT/chore1.html'
sed -i 's/📌 Pinboard/📌 Chores this week/' $OUT/hostdata/apps/chore-chart/index.html
sleep 1
gb apps > $OUT/g4.json
curl -s "http://127.0.0.1:$GS/chore-chart/" > $OUT/chore2.html
check "the host changes a file: the guest's App Store says Update" 'app $OUT/g4.json chore-chart | grep -q "\"update\":true"'
check "and until then the guest's own copy is what it opens" 'grep -q "📌 Pinboard" $OUT/chore2.html'
gb appsget '{"id":"chore-chart"}' > $OUT/gget2.json
gb apps > $OUT/g5.json
curl -s "http://127.0.0.1:$GS/chore-chart/" > $OUT/chore3.html
check "updating brings the new files"                        'grep -q "\"ok\":true" $OUT/gget2.json && grep -q "Chores this week" $OUT/chore3.html && app $OUT/g5.json chore-chart | grep -q "\"update\":false"'

# ---- notifications and badges
hb apps > /dev/null      # (the host has seen the forum as it is now)
curl -s -X POST -H "Content-Type: application/json" -d '{"title":"Who took my mug","board":"General","body":"the blue one"}' "http://127.0.0.1:$GS/forum/api/list/threads" > $OUT/thread.json
TID=$(grep -o '"id":"[0-9a-f]*"' $OUT/thread.json | head -1 | cut -d'"' -f4)
sleep 1
hb apps > $OUT/h2.json
check "the host's forum icon has a badge for the guest's thread" 'app $OUT/h2.json forum | grep -q "\"badge\":1"'
hb appsopened '{"id":"forum"}' > /dev/null
hb apps > $OUT/h3.json
check "opening the forum clears it"                          'app $OUT/h3.json forum | grep -q "\"badge\":0"'
curl -s -X POST -H "Content-Type: application/json" -d "{\"thread\":\"$TID\",\"body\":\"it was me, sorry\"}" "http://127.0.0.1:$HS/forum/api/list/posts" > /dev/null
sleep 2
check "a reply notifies the thread's author (the guest)"     'grep -q "\[Apps\] notification from forum: The Hearth: AppHost replied in “Who took my mug”: it was me, sorry" $OUT/guest.log'
check "but not the one who replied"                          '! grep -q "notification from forum" $OUT/host.log'
curl -s -X POST -H "Content-Type: application/json" -d '{"text":"bins out tonight"}' "http://127.0.0.1:$GS/chore-chart/api/list/notes" > /dev/null
sleep 2
check "a new note tells everyone who has the app (the host)" 'grep -q "notification from chore-chart: Chore chart: AppGuest pinned a note: bins out tonight" $OUT/host.log'
curl -s -X POST -H "Content-Type: application/json" -d '{"text":"tea is ready"}' "http://127.0.0.1:$HS/chore-chart/api/notify" > /dev/null
sleep 2
check "an app's own notification (Kit.notify) reaches the guest" 'grep -q "notification from chore-chart: Chore chart: tea is ready" $OUT/guest.log'
hb state > $OUT/hstate.json
check "notifications land on the phone's screen too"         'grep -q "\"kind\":\"app\",\"app\":\"chore-chart\"" $OUT/hstate.json'

# ---- taking an app off a phone, and out of the house
gb appsremove '{"id":"chore-chart"}' > $OUT/grm.json
gb apps > $OUT/g6.json
check "the guest takes it off their phone (and its copy goes)" 'grep -q "\"ok\":true" $OUT/grm.json && app $OUT/g6.json chore-chart | grep -q "\"installed\":false" && ! ls $OUT/guestdata/apps-cache/*/chore-chart > /dev/null 2>&1'
gb appsremove '{"id":"news"}' > /dev/null
curl -s -X POST -H "Content-Type: application/json" -d '{"title":"Big news","standfirst":"s","section":"House","body":"b"}' "http://127.0.0.1:$HS/news/api/list/stories" > /dev/null
sleep 2
check "someone without the app isn't notified by it"         '! grep -q "notification from news" $OUT/guest.log'
hb appsdrop '{"id":"chore-chart"}' > $OUT/hdrop.json
sleep 1
gb apps > $OUT/g7.json
check "the host takes an app out of the house"               'grep -q "\"ok\":true" $OUT/hdrop.json && ! grep -q "\"id\":\"chore-chart\"" $OUT/g7.json'
check "its folder is kept aside, not deleted"                'ls -d $OUT/hostdata/apps-removed/chore-chart@* > /dev/null 2>&1 && [ ! -d $OUT/hostdata/apps/chore-chart ]'
check "and its pages are gone"                               '[ "$(curl -s -o /dev/null -w "%{http_code}" "http://127.0.0.1:$GS/chore-chart/")" = "404" ]'
hb appstakenout > $OUT/out.json
hb appsrestore '{"id":"chore-chart"}' > $OUT/back.json
gb apps > $OUT/g8.json
check "it can be put back, with its notes"                   'grep -q "\"id\":\"chore-chart\"" $OUT/out.json && grep -q "\"ok\":true" $OUT/back.json && grep -q "\"id\":\"chore-chart\"" $OUT/g8.json && curl -s "http://127.0.0.1:$GS/chore-chart/api/list/notes" | grep -q "bins out tonight"'
hb appsdrop '{"id":"party"}' > /dev/null
gb apps > $OUT/g9.json
hb appsrestore '{"id":"party"}' > /dev/null
gb apps > $OUT/g10.json
check "a starter app can be hidden and brought back"         '! grep -q "\"id\":\"party\"" $OUT/g9.json && grep -q "\"id\":\"party\"" $OUT/g10.json'

# ---- adding an app found on the host's computer
hb appsfind > $OUT/found.json
check "the host's App Store finds an app folder in Downloads" 'grep -q "\"name\":\"Hello board\"" $OUT/found.json'
HP=$(grep -o '"path":"[^"]*hello"' $OUT/found.json | head -1 | cut -d'"' -f4)
hb appsadd "{\"path\":\"$HP\"}" > $OUT/add.json
sleep 1
gb apps > $OUT/g11.json
check "and adds it to the house"                             'grep -q "\"ok\":true" $OUT/add.json && app $OUT/g11.json hello | grep -q "\"name\":\"Hello board\""'

# ---- the rest of the web still works
curl -s "http://127.0.0.1:$GS/api/sites" > $OUT/sites.json
check "the search app (and the AI) still get every app"      'grep -q "\"site\":\"forum\"" $OUT/sites.json && grep -q "\"ai\"" $OUT/sites.json && grep -q "\"site\":\"hello\"" $OUT/sites.json'
check "the guest still gets the search page through the host" 'curl -s "http://127.0.0.1:$GS/search/" | grep -q "Lantern"'
curl -s "http://127.0.0.1:$GO/os/index.html" > $OUT/index.html
check "the phone has the App Store and no Browser"           'grep -q "App Store" $OUT/index.html && grep -q "apps.js" $OUT/index.html && ! grep -q "id=\"browser\"" $OUT/index.html'
check "the computers' desktop lists apps, not addresses"     'curl -s "http://127.0.0.1:$GO/os/pc.html" | grep -q "Your apps" && ! curl -s "http://127.0.0.1:$GO/os/pc.html" | grep -q "id=\"addr\""'
check "nothing went to the player's own folder"            '[ ! -e "$USERPROFILE/AppData/LocalLow/Together/Together/apps.json" ] && [ ! -d "$USERPROFILE/AppData/LocalLow/Together/Together/apps" ] && [ ! -d "$USERPROFILE/AppData/LocalLow/Together/Together/sites-data/chore-chart" ]'

kill $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'appstest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1
check "no errors from the apps in the logs"                  '! grep -E "\[Apps\].*(Exception|couldn)|Exception.*(App|SiteStore)|NullReference.*(Phone|App)" $OUT/host.log $OUT/guest.log'
exit $fail
