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
  game (OPEN · RUSH 4:12 / CLOSED), so it shows the clock.
- **Rush**: 6 minutes; cooking in the restaurant's kitchen runs 3x; a diner every ~25 s (sooner with more workers);
  patience 70 s to be seated, 150 s for food; streaks (right dishes in a row) raise tips; the fridge is topped up with
  what the menu needs; a results card at the end.
- **Relaxed**: open until someone closes; real cooking speed; a diner every 2 to 4 minutes; patience 6 min to be seated,
  15 min for food; the fridge is stocked once when it opens; no clock.
- **Menu**: a fixed list of dishes the cooking really names (checked at start-up by cooking each one in a pretend pan
  through Dishes.Name), offered only if the kitchen has what makes it (a pan and a ring for fried, a pot and a tap for
  boiled). Prices are set from the ingredients' shop prices (about 3x the cost of what goes in, plus £2), so £5 to £15.
- **Judging a plate**: a plate put down on the table within reach of a seated diner who is waiting is theirs. Its name
  (Food.DishName, what the cooking says it is) must be what they ordered (seasoning words like "spicy" and extra helpings
  "X with Y" are allowed); burnt is sent back; half-cooked or a poor plate is paid at half and no tip; quality decides
  the tip. Wrong dish: "That isn't what I asked for", patience knocked down, the plate stays to be cleared.
- **Eating, plates**: the diner eats it bite by bite (Kitchen partial `Dine`, so the cook isn't paid the household £2);
  the empty dirty plate is brought back by itself to the washing-up spot by the restaurant's sink when they leave.
- **Money**: takings and tips go into the shift's pot; the shop price of every ingredient used comes off; what is left
  is shared equally among everyone who worked the shift (did a job in the restaurant, or was in it for a fifth of the
  shift), paid into the bank at close with one line each. Washing up still pays its own 50p as at home.
- **Bodies**: diners wear VRM avatars found on this computer: Avatars\Diners (a folder made for them), the game's
  Avatars folder, and the folders the host's own and the companions' avatars came from, never a file someone in the room
  or a companion or the shopkeeper wears. Each gets a height and a walk of its own. Up to 6 looks a session; guests get
  each look's file once (kept in their avatar cache). No stand-in figures: a diner with no body yet is not drawn.
- **Network**: the host decides everything (diners, tickets, judging, money). `rest.*` envelopes: state (1/s and on
  change), positions (8/s while walking), sayings, looks. Guests do all the work through the normal kitchen and hands;
  the sign asks the host.
- **Walking**: the restaurant draws its own walking map (its own NavMesh agent type) of the plot and the pavement in
  front, with furniture as obstacles, redrawn when things move.

## Done
- Log created; design above.
- Written, never compiled (stopped 2026-12-15 at the coordinator's word, usage limit), in Game/Assets/Scripts/Restaurant:
  Menu.cs (dish list, Check/price, Judge), Site.cs (reads the restaurant from its sign: land, rooms, door, tables, seats,
  cookers, sinks, fridges, pass), WalkMap.cs (own NavMesh agent type, Route/Snap), Kitchen.Restaurant.cs (Kitchen
  partial: Dine, Touched), AvatarBody.Copy.cs (AvatarBody partial: KeepAsPattern, Copy, BindPose), Looks.cs (diners' VRM
  pool: Candidates/Choose/BodyFor, rest.want / rest.look for guests). Nothing committed; no build run.
- **The coordinator wrapped these unfinished files in `#if TG_RESTAURANT` so the game builds. Remove that `#if` when
  carrying on** (WalkMap.cs needs the `Diner` class, which doesn't exist yet).

## Half done right now
Nothing mid-edit. Next file was Diner.cs (MonoBehaviour: arrive, queue, walk to seat by WalkMap.Route, sit with
body.seated at Seat.point/yaw, order, patience pill, eat via Kitchen.Dine, pay, leave; doors opened the Shopkeeper.Walk
way; host drives, guests follow rest.at/rest.state, like Shopkeeper.SendWhere/HeardWhere).

## Left to do (in order)
Diner.cs; RestaurantHub.cs (boot, shift open/close, clock, spawning, judging plates near Seat.place, dirty plates back to
Site.WashSpot via HouseLayout.Apply, restock, Rush cooker.Heat speed-up, streaks/tips, Wallet.Earn payout, results card,
rest.* envelopes); OpenSign.cs (IUsable+IWorded); tickets (rail + screen HUD); Starter.cs (plan 10x10, furnishing as in
the summary below Decided) and the one button in BuildMode.Street.cs (re-read first: shared); catalogue models
rest_open_sign, rest_pass, rest_ticket_rail, rest_fascia (cat_kit, to_unity, ImportNewer); AI/AiAgent.Restaurant.cs;
RestaurantTest.cs + test_restaurant.sh (-tg-restauranttest, silent, own port); Quick build into Build_restaurant; commits.

## Not tested / known wrong
Nothing compiled or run. AvatarBody.Copy (copying a loaded VRM) is the riskiest piece: untried. Looks.cs uses
AI.AiSpawner.Slot(i).avatar, ShopkeeperSettings/ShopMateSettings.AvatarPath (Together.Build), checked to exist.
