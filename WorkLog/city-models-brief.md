# Brief for the three model makers (read WorkLog/README.md and WorkLog/city.md first)

You make models only: Blender scripts in `Art/catalogue_gen/`, run headless, exported and imported into Unity. No C#.

**Save as you go. The session can be cut off at any moment.** After EVERY two or three models: export, commit your own files
by name, and update your log with what is done and what is next. Never hold more than ten minutes of work uncommitted.
Keep your token use low: read only what you need (`BRIEF.md`, the top of `cat_kit.py`, one existing kit such as
`streetkit.py` or `ridekit.py`, `mk_street.py`), don't print long outputs, don't re-read files, no renders, no pictures.

How: one kit file of functions (`<yours>kit.py`), an `mk_<yours>.py` in the manner of `mk_street.py` that adds entries to
`items.json` and writes the item scripts (items.json is shared: re-read it immediately before writing, add only your ids),
then run the items, `to_unity.py -- <ids>`, and at the end (and at each commit if quick) `./run_unity.sh
TogetherCatalogueBatch.ImportNewer`. One Blender at a time between all of you: `mkdir .blender_lock` before, `rmdir` after
(wait if it exists; older than 20 minutes is stale). Put your ids in a new catalogue category as given below.

Standards: real sizes in metres, standing on z = 0, front towards -y, real modelling (bevels, mouldings, reveals, thickness,
sensible construction), the game's painted, colourful, cosy-but-stunning look, harmonious pastel palettes; nothing that reads
as plain boxes. Check with numbers only: size, triangle count, nothing below z = 0, no loose or inside-out faces.
Closed, well-behaved normals. Stay in the triangle budgets: hundreds of these are drawn at once.

## A. Building kit: `citykit.py`, `mk_citykit.py`, category `citykit`, log `city-buildings.md`
Buildings are assembled in the game from parts, like real facades. Each wall part is exactly 3.00 m wide (x -1.5 to 1.5). Its
wall face is at y = 0; things stand out to y < 0 (balconies to -1.3 at most), windows and doors are recessed to y up to +0.25;
the wall has real reveals round each opening; there is no back. Ground-floor parts are exactly 4.00 m high, upper ones 3.20 m,
edges dead straight at x = +-1.5 and top and bottom, so neighbours meet without a gap or an overlap. Materials: the main wall
surface is called `city_wall` and the accent (surrounds, bands, pilasters) `city_trim` (both are tinted per building by the
game: keep them near white), glass `city_glass`, shop signs and awnings `city_accent`; any others as you like, few, shared.
Five styles: `deco` (beach hotels: rounded eyebrows over windows, fluting, portholes, ziggurat parapets), `old` (old town:
plaster, shutters, timber, flower boxes, arched doors), `tall` (centre: elegant slender towers, tall windows, fins, setbacks;
nothing like a glass box), `port` (harbour: brick warehouses, loading doors, hoists, arched windows), `canal` (narrow canal houses: tall
sash windows, stoops, stepped and bell gables).
For each style, ids `city_<style>_<part>`:
`g_door`, `g_shop`, `g_window`, `u_window`, `u_window2`, `u_balcony` (walls); `g_corner`, `u_corner` (an outside corner: a
vertical piece at the origin that covers where two walls meet, faces towards -y and -x, at most 0.35 m along each); `top` (3 m
of cornice, parapet or eaves, its foot at z = 0, at most 1.4 m high) and `top_corner`; `roof_a`, `roof_b` (what stands on the
roof or is its crown: water tank, chimney group, lantern, dormer, neon-style sign frame without words, gable end).
Budget: walls up to 1200 triangles (doors, shops, balconies 2500), corners 300, tops 800, roofs 3000. For every wall, top and corner
also `<id>_far`: the same silhouette and colours in at most 60 triangles (window as a set-back or flat panel in the glass material).
Do `old` completely first, commit, then `deco`, `canal`, `port`, `tall`. Write the measured table (id, size, triangles, materials) to your log.

## B. City things: `citythings.py`, `mk_citythings.py`, category `city`, log `city-things.md`
In this order: `city_tram` (a two-car-length vintage-modern tram, about 14 x 2.4 x 3.3 m, hollow: real benches, poles, floor, open doorways on both
sides, a driver's stand at each end; wheels separate if simple), `city_canalboat` (long open passenger launch with awning and benches, about 9 x 2.2 m,
waterline at z = 0, so its keel may go below), `city_rowboat` (3.4 m, with two separate oars as `city_oar`), `city_cablecar` (hanging cabin, origin at the
grip on the cable so it hangs below z = 0, benches, big windows, doorways), `city_pylon` (12 m cable-car pylon with pulley arms), `city_tram_stop` (shelter with seats
and lamp), `city_landing` (wooden boat landing, 6 x 2.5 m), `city_lighthouse` (about 24 m), `city_palm_a`, `city_palm_b`, `city_pine`, `city_cypress`, `city_lamp_prom`
(promenade lamp), `city_lamp_old` (wall-bracket-like lantern on a short post), `city_railing` (3 m of promenade balustrade), `city_fountain`,
`city_kiosk`, `city_stall` (market stall with striped awning), `city_cafe_set` (table, two chairs, parasol), `city_parasol_beach` (with two loungers),
`city_lifeguard` (beach lifeguard hut, pastel), `city_bench_prom`, `city_planter`, `city_crane` (old harbour crane), `city_crates`, `city_bollard`, `city_statue`,
`city_footbridge_span` (6 m of white footbridge deck with railings, repeatable end to end along x) and `city_bridge_arch` (stone arch bridge over a 8 m canal),
`city_ferris` (big wheel, 30 m: `city_ferris` the stand, `city_ferris_wheel` the wheel about its axle at the origin, `city_ferris_cabin` hanging from the origin).
Budgets: vehicles 12000 triangles, landmarks 15000, trees 2500, small things 1500 to 3000. For anything taller than 2.5 m also `<id>_far` under 150 triangles.
Give vehicles their marks as `ridekit.py`/`rides.py` do for seats and the driver, or list the seat and stand positions (metres) in your log.

## C. Flying things and pool fittings: `flykit.py`, `mk_flykit.py`, category `fly` (pool ones `pool`), log `flying-models.md`
`drone_body` (camera drone about 0.32 m across, folding arms, soft colours, four motors; no propellers) , `drone_prop` (one two-bladed propeller about its own
axis at the origin), `drone_gimbal` (camera ball, origin at its pivot), `balloon_basket` (real wicker weave look, padded leather rim, 2.0 x 1.5 m, 1.1 m high,
hollow with a floor at about 0.12, rope handles, gas bottles in the corners, room for four people), `balloon_burner` (frame and double burner that stands on the
basket's four uprights at about 2.1 m up, origin at basket floor level, blast valves), `balloon_envelope` (the balloon itself about 15 m wide and 17 m
high: 24 gores with real bulge between the tapes, open mouth and scoop, crown ring, ropes down to the burner frame; origin at basket floor level so the three sit together;
gore materials `balloon_a`, `balloon_b`, `balloon_c` so the game can recolour it; outside and inside both visible), `balloon_envelope_far` under 400 triangles, `balloon_pegs`
(launch pad: round mat, pegs and coiled ropes). Then `pool_ladder` (chrome, hooks over an edge at z = 0, goes 1.1 m down), `pool_board` (springboard on its stand, 0.8 m up, board
reaches 1.6 m out over -y), `pool_slide` (2 m high, curved, lands at -y), `pool_light` (underwater light, flat to a wall), `pool_lounger`, `pool_ring`, `pool_lilo`, `pool_ball`, `pool_steps` (a flight of four broad steps, 2 m
wide, going 1.2 m down from z = 0), `pool_shower`, `pool_parasol`. Budgets: drone 9000 in all, basket 14000, envelope 9000, pool things 1000 to 4000.
