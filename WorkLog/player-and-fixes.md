# Player, chat and fixes (main conversation)

## Done and in Build/ (2026-12-15)
Rides, mirrors, emoji (chat, typing box, floating words, bursts), photo into a frame with Use, lock screen clock. test_ride.sh: everything right.

## Left out of Build/ (untested work of the helpers, in the project again)
App store (Phone/*, Web_src/Apps), hedge maze (Build/Hedge*, Street*), restaurant (wrapped in #if TG_RESTAURANT). WorkLog/park.sh out / back
sets the first two aside for a build and puts them back; Build/Web/PhoneOS then needs the committed os.js and os.css.

## Moves: done, committed and in Build/ (2026-12-15)
Jump (Space), steered flips and falls in a heap, feet (Z, X), swatting, hugs (E on a person), companion tools hug, let_go, flip, kick.
Code: *.Moves.cs, FirstPersonController.Jump.cs / .Hug.cs, Hands.Feet.cs. Test: test_moves.sh <avatar.vrm> [game folder], everything right.
Only a wave swats (Hands.Feet.cs, HandsPush): a hand reaching, just raised, or carried by walking does not, and companions never do.
-tg-handtest never took hold of the radio or the big thing in the build before this either: the test's own aim, not looked into.
A host running the moves test with a real guest joined: no errors on either side; whether the guest SEES them right is for Valerie's eyes.

## Left to do, in order
App store: done, committed, in Build/ (test_apps.sh 43 ok, test_phone.sh 35 ok, every store button clicked in a browser).
Hedges and mazes: done, committed, in Build/ (test_hedges.sh 63 ok). park.sh is no longer needed.
1. Helpers' pieces, one at a time: restaurant.md (being finished now), then blender-plugin.md.
   Waiting for Valerie: how the restaurant's customers look (Avatars/Diners is empty; her own avatar files are not used, they would be sent to guests).
   A test page inside the project folder reloads in Prism's browser on every file change: keep test data in a temp folder.
2. Offered, waiting for her answer: stumbling into furniture, flopping onto seats, pushing each other over, being knocked down by
   thrown things or hard kicks; the host reopening its room by itself after a relay drop.

## Not tested
Emoji drawing on screen (feed, typing box widths), the frame picker window, mirrors in play, passengers, companions riding, a second player
seeing a ride or a frame's photo.
