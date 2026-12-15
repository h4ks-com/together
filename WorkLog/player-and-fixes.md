# Player, chat and fixes (main conversation)

## Done and in Build/ (2026-12-15)
Rides, mirrors, emoji (chat, typing box, floating words, bursts), photo into a frame with Use, lock screen clock. test_ride.sh: everything right.

## Left out of Build/ (untested work of the helpers, in the project again)
App store (Phone/*, Web_src/Apps), hedge maze (Build/Hedge*, Street*), restaurant (wrapped in #if TG_RESTAURANT). WorkLog/park.sh out / back
sets the first two aside for a build and puts them back; Build/Web/PhoneOS then needs the committed os.js and os.css.

## Left to do, in order
1. Hug: E on a person hugs them; they press E on you too: a mutual hug. Companions can hug.
2. Space jumps. Space held in the air + mouse spins you (forwards, backwards, sideways), nothing evens it out: land near
   your feet and you stay up, else you go down in a heap and get back up. Better jump emote (Editor/TogetherAnims.cs ~185).
3. Z left foot, X right foot, like Q and E for hands; a moving hand or foot pushes what it hits the way it was moving.
4. Body physics ideas she asked for, to offer: ragdoll falls, stumbling into furniture, flopping onto seats, pushing each
   other, being knocked by thrown things.
5. Helpers' pieces: see app-store.md, restaurant.md, hedge-maze.md, blender-plugin.md (continue each from its log).

## Not tested
Emoji drawing on screen (feed, typing box widths), the frame picker window, mirrors in play, passengers, companions riding, a second player
seeing a ride or a frame's photo.
