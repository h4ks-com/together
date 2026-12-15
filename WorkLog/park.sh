#!/bin/bash
# Keeps the helpers' unfinished, untested work out of a build. park.sh out: sets it aside (copies in WorkLog/parked);
# park.sh back: puts it back. PhoneHub.cs is shared, so it is cut by node (WorkLog/parkhub.js), not swapped whole.
cd "$(dirname "$0")/.."
S=Game/Assets/Scripts
NEW="$S/Build/BuildMode.Hedge.cs $S/Build/HedgeBuilder.cs $S/Build/HedgeDoc.cs $S/Build/HedgeMaze.cs $S/Build/HedgeTest.cs $S/Phone/AppCatalog.cs $S/Phone/PhoneHub.Apps.cs"
OLD="$S/Build/BuildMode.Street.cs $S/Build/StreetBuilder.cs $S/Build/StreetDoc.cs $S/Phone/PhoneBridge.cs $S/Phone/SiteStore.cs $S/Phone/WebDisplays.cs $S/Phone/WebSafety.cs $S/AI/AiAgent.Phone.cs"
P=WorkLog/parked
if [ "$1" = out ]; then
  [ -e $P ] && { echo "already parked"; exit 1; }
  for f in $NEW $OLD $S/Phone/PhoneHub.cs; do mkdir -p "$P/$(dirname $f)"; cp "$f" "$P/$f" || exit 1; done
  for f in $NEW; do mv "$f.meta" "$P/$f.meta" 2>/dev/null; rm "$f"; done
  for f in $OLD; do git show "HEAD:$f" > "$f"; done
  "/c/Program Files/nodejs/node" WorkLog/parkhub.js
elif [ "$1" = back ]; then
  (cd $P && find . -type f) | while read f; do cp "$P/$f" "$f" || exit 1; done && mv $P "WorkLog/parked_done_$(date +%H%M%S)"
fi
