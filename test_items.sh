#!/bin/bash
# Things made with the Blender add-on (Tools_src/blender_addon). Uses the files the add-on really exported
# (Art/items_addon_test/out, made by: blender --background --factory-startup --python Art/items_addon_test/test_addon.py).
# A local relay, a host and a guest (the built game, no window, no graphics, no sound, saving off). Each has its own
# Items folder and cache in this test's folder (-tg-items, -tg-itemscache), never the player's.
#  - the host has the TV, chair, lamp, mirror, cabinet and frame: each is placed and measured (size, front, on the
#    floor, its marks working, recolour, collision, saving and loading, the drawer), then bad files must be refused;
#  - the host puts the cabinet and the lamp in the house for the guest, who has neither file: stand-ins first, then
#    the files come in pieces and become the real things;
#  - the guest alone has test_box.glb; the host places it (by its hash) and must get the file from the guest.
# Usage: ./test_items.sh [game folder, default Build_blender]
cd "$(dirname "$0")"
GAMEDIR=${1:-Build_blender}
KEY=itemstest
PORT=47971
OUT=itemstest
SRC=Art/items_addon_test/out
rm -rf $OUT; mkdir -p $OUT/host/items $OUT/host/cache $OUT/guest/items $OUT/guest/cache
for f in my_tv my_dining_chair my_table_lamp my_oval_mirror my_bedside_cabinet my_photo_frame; do
  [ -f $SRC/$f.glb ] || { echo "FAIL: $SRC/$f.glb missing: run the add-on test first"; exit 1; }
  cp $SRC/$f.glb $OUT/host/items/
done
cp $SRC/test_box.glb $OUT/guest/items/
WANT=$(sha256sum $SRC/test_box.glb | cut -c1-40)
ROOT_W="$(cygpath -w "$PWD")"
dotnet Relay/bin/Release/net8.0/together-relay.dll --key $KEY --port $PORT > $OUT/relay.log 2>&1 &
RELAY=$!
sleep 2
GAME="$GAMEDIR/Together.exe"
COMMON="-batchmode -nographics -tg-relay 127.0.0.1 -tg-port $PORT -tg-key $KEY -tg-autotest -tg-nojacket -tg-avatar none -tg-itemstest"
"$GAME" $COMMON -tg-name ItemHost -tg-host -tg-items "$ROOT_W\\$OUT\\host\\items" -tg-itemscache "$ROOT_W\\$OUT\\host\\cache" -tg-itemswant $WANT -logFile "$OUT/host.log" &
HOST=$!
CODE=""
for i in $(seq 1 60); do CODE=$(grep -o "\[Net\] room code [A-Z0-9]*" $OUT/host.log 2>/dev/null | head -1 | awk '{print $4}'); [ -n "$CODE" ] && break; sleep 1; done
[ -z "$CODE" ] && { echo "FAIL: no room"; kill $HOST $RELAY; exit 1; }
"$GAME" $COMMON -tg-name ItemGuest -tg-join $CODE -tg-items "$ROOT_W\\$OUT\\guest\\items" -tg-itemscache "$ROOT_W\\$OUT\\guest\\cache" -logFile "$OUT/guest.log" &
GUEST=$!
for i in $(seq 1 300); do grep -q "\[ItemsTest\] done" $OUT/host.log 2>/dev/null && grep -q "\[ItemsTest\] guest done" $OUT/guest.log 2>/dev/null && break; sleep 1; done
sleep 1
kill $GUEST $HOST 2>/dev/null; sleep 1; kill $RELAY 2>/dev/null
powershell.exe -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='Together.exe'\" | Where-Object { \$_.CommandLine -match 'itemstest' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }" > /dev/null 2>&1

echo "---- host"; grep -E "\[ItemsTest\]" $OUT/host.log
echo "---- guest"; grep -E "\[ItemsTest\]" $OUT/guest.log
echo "---- files sent and taken"; grep -hE "\[Items\] (sending|took|asked|refused a file)" $OUT/host.log $OUT/guest.log | sed 's/^/  /'
fail=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; fail=1; fi; }
echo "---- summary"
check "the host's checks all passed"                     'grep -q "\[ItemsTest\] done: 0 wrong" $OUT/host.log'
check "the guest's checks all passed"                    'grep -q "\[ItemsTest\] guest done: 0 wrong" $OUT/guest.log'
check "the host sent the guest the cabinet in pieces"    'grep -qE "\[Items\] sending [0-9a-f]{40} to [1-9][0-9]*: [0-9]+ bytes in ([2-9]|[1-9][0-9]+) pieces" $OUT/host.log'
check "the guest sent the host its own file"             'grep -qE "\[Items\] sending $WANT to 0:" $OUT/guest.log'
check "nothing went to the player's own folder"          '[ ! -d "$USERPROFILE/AppData/LocalLow/Together/Together/items" ] || [ -z "$(find "$USERPROFILE/AppData/LocalLow/Together/Together/items" -newer $OUT/relay.log -type f 2>/dev/null)" ]'
check "no errors from the items code"                    '! grep -E "Exception.*(Items|UserItems|ItemShare|GlbCheck|UniGLTF)|(Items|UserItems|ItemShare|GlbCheck)\.cs.*Exception|NullReference.*Item" $OUT/host.log $OUT/guest.log'
exit $fail
