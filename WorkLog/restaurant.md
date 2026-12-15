# Restaurant

## What was asked
Valerie, 2026-12-15: a restaurant where "fully automated (not AI) NPCs" come as customers, and she and friends "work"
there; "not ACTUAL overcooked, but the underlying logic of serving customers"; "this should pay out in money for us in
our bank". Original names, look and wording (no copying any existing game).
Her answers: the place is "Starter, then change it" (one click puts a small furnished, working restaurant on a plot of
the street, changed afterwards in build mode like any house); the shift is "Choose on the Open sign": Rush (fast timed
shift with order tickets, patience and tips) or Relaxed (real kitchen pace).

## Decided
- **What makes a restaurant**: the Open sign (catalogue thing `rest_open_sign`). A restaurant is the building whose plot
  the sign stands on (in it or in its front garden), or the big house if it is there. Nothing new in StreetDoc: the
  street editor only gets one button ("Put a starter restaurant here") which sets a floor plan on the plot and places
  ordinary catalogue things in it. Whatever is moved or replaced afterwards, the restaurant is re-read from what stands
  there: tables (catalogue "tables" that are dining height) with the seats near them, the pass (`rest_pass`, else the
  worktop nearest the dining room), the kitchen's cookers, sinks and fridge, the front door (plot.Front()).
- **Open sign**: a hanging board with two small plaques under it; pointing at the Rush plaque and pressing E opens a
  Rush shift, the Relaxed plaque a Relaxed one, the board itself while open closes. Lettering is written on it in the
  game (OPEN · RUSH 4:12 / CLOSED), so it shows the clock. The name board over the door (`rest_fascia`) carries the name.
- **Rush**: 6 minutes; cooking in the restaurant's kitchen runs 3x; a diner every ~25 s (sooner with more workers);
  patience 70 s to be seated, 150 s for food; streaks (right dishes in a row) raise tips; the fridge and cupboards are
  topped up every 15 s with what the menu needs; a results card at the end.
- **Relaxed**: open until someone closes; real cooking speed; a diner every 2 to 4 minutes; patience 6 min to be seated,
  15 min for food; stocked once when it opens; no clock. Closing mid-meal: newcomers are sent away, those eating finish,
  then it pays out.
- **Menu**: 15 dishes the cooking really names (checked by cooking each), offered only if the kitchen has what makes it.
  Prices from the ingredients' shop prices: £4.50 to £15.50.
- **Judging a plate**: a plate still and upright at a waiting diner's place (within 0.36 m, at table height, not held,
  not flying, still for 0.7 s) is theirs. Wrong dish and burnt are sent back; half-cooked or poor is paid at half, no
  tip. A plate knocked or kicked off the table mid-meal stops counting: they wait again.
- **Money**: takings + tips − the shop price of ingredients of plates eaten, shared equally among workers (did a job,
  or were in the restaurant a fifth of the shift), paid once at close, one bank line each; pennies split fairly.
- **Bodies**: diners wear VRM avatars only from Avatars\Diners and the game's Avatars folder (tests: -tg-dinersdir),
  never one someone wears. No looks: the sign says what is missing and where to put the files, and no shift opens.
- **Network**: the host decides everything. `rest.*` envelopes: state, at, said, end, want, look. Guests work through
  the normal kitchen and hands; the sign asks the host ("rest.do").
- **Smaller choices of mine**: one restaurant open at a time; single diners only; the server is whoever last carried
  the plate, else the nearest person within 3 m; the plot is renamed to the restaurant's name; tips in both modes,
  streaks in Rush only; `Looks.ForgetForTest` is test-only.
- **AI companions** (AI/AiAgent.Restaurant.cs): `restaurant_look` (tickets, patience, plates ready on the pass and who
  for) and `restaurant_serve` (carries a ready plate to its customer's place); she notices new orders and plates put up
  on the pass while she is inside the restaurant. She cooks with her usual kitchen tools.

## Done
- All code in Game/Assets/Scripts/Restaurant (Menu, Site, WalkMap, Kitchen.Restaurant, AvatarBody.Copy, Looks, Diner,
  Shift, Restaurants, OpenSign, Tickets, Starter, RestaurantTest); #if wrappers gone. Button in BuildMode.Street.cs.
- Models (Blender on CPU, one at a time): rest_open_sign, rest_pass, rest_ticket_rail, rest_fascia, imported.
- AI/AiAgent.Restaurant.cs, plus one line each in AiAgent.cs and AiAgent.Skills.cs.
- test_restaurant.sh: passes. Host "done: everything right", guest "done: everything right" (2026-12-15).
- .gitignore: /restauranttest/ added.

## Half done right now
Nothing. Waiting for the coordinator to commit.

## Left to do
Valerie to look (see below). Commit (coordinator).

## Not tested / known wrong
- Nothing seen with eyes: the four models, diners' bodies (AvatarBody.Copy is untried with graphics; the test runs
  without them), the patience pill, the ticket HUD and rail tickets, the sign's lettering, the starter's layout.
- The AI companion tools compile but were never run with a companion.
- standing_chalkboard_01 outside the door sits 0.25 m above the garden ground in the test street.
- A guest only judged with a cheese omelette; the guest test teleports the guest rather than walking.
