# City things (helper B, batch of 2026-12-16)

## What was asked
Brief `WorkLog/city-models-brief.md` part B: the city's vehicles, boats, trees, lamps, furniture and landmarks as catalogue
models (category `city`), in the order given there. Models only, no C#.

## Decided
- Kit `Art/catalogue_gen/citythings.py`, maker `mk_citythings.py` (run in Blender: `-P mk_citythings.py -- <ids>`; `sizes` takes sizes from what was built),
  `run_city.sh <ids>` models (takes the Blender lock, KIT_NOSCALE=1), `ship_city.sh <ids>` runs to_unity, then `./run_unity.sh TogetherCatalogueBatch.ImportNewer`.
- Vehicles run along x, front at +x, doors/open sides towards +-y. `K.keep_origin()` is used for vehicles, boats, oar, cable car and ferris parts, so the origin is where the brief says
  (tram: floor centre on z=0; boats: waterline z=0; cablecar: the grip on the cable).
- Marks are also written by the game's importer as `<id>__at_<name>` empties; absolute positions (metres, model space, origin as above) are below.

## Done (id, size x y z m, triangles)
- city_tram 14.24 x 2.48 x 3.27, 12680 (two cars with a bellows joint, 4 door pairs per side, 8 wheelsets as pieces `wheelset_<bogie>_<axle>`, pivot on axle); city_tram_far 92
- city_canalboat 9.0 x 2.52 x 2.73 (keel to -0.45), 10464
- city_rowboat 3.46 x 1.38 x 0.92, 3172; city_oar 2.86 x 0.19 x 0.07, 540 (lies along x, blade at +x, origin at the button, loom end at x=-0.7)
- city_cablecar 2.9 x 2.4 x 4.28 (z from +0.3 to -3.95), 5160; city_cablecar_far 84
- city_pylon 5.0 x 4.8 x 12.05, 3820 (cable runs along x; ropes at y=+-1.8, z=11.82 above the arm: marks rope_a, rope_b; ladder on the -y face); city_pylon_far 80
- city_tram_stop 4.55 x 2.43 x 3.45, 2404 (open side towards -y; bench seats at (-0.7, 0.2), (0, 0.2), (0.7, 0.2), z=0.53); city_tram_stop_far 112
- city_landing 6.1 x 2.84 x 4.24 (deck top z=0.4, piles down to -1.4, open edge with ladder on -y; stand mark (0,0,0.4)), 4244
- city_lighthouse 9.3 x 8.4 x 25.98 (door towards -y, keeper's hut at +x, lamp mark z=22.4), 4212; city_lighthouse_far 150
- city_palm_a 7.25 x 7.0 x 9.7, 2672 (coconut palm); city_palm_b 4.9 x 4.8 x 5.6, 1188 (fan palm); city_pine 7.5 x 6.4 x 9.0, 2556 (umbrella pine); city_cypress 1.5 x 1.5 x 10.1, 996; each has a _far (32 to 60 triangles)
- city_lamp_prom 0.52 x 1.94 x 4.22, 1592 (two globes on arms along y; light mark), _far 150; city_lamp_old 0.34 x 0.85 x 2.08, 664 (lantern on a bracket towards -y); city_railing 3.0 x 0.28 x 0.98, 2280 (half a pier at each end so runs join)
- city_fountain 3.65 x 3.66 x 3.26, 4090 (octagon-less round basin, three tiers, eight spouts; water is material glass_city_water); city_kiosk 3.65 x 3.74 x 3.7, 4076 (eight-sided, serving window towards -y, back door, striped roof); city_stall 2.74 x 1.82 x 2.5, 3772 (serving side -y, three fruit crates); city_cafe_set 2.77 x 2.8 x 2.6, 2792 (seats at 0.74 m from the pole, marks seat_0/1, ~0.5 m up); city_parasol_beach 3.2 x 3.2 x 2.78, 2236 (two loungers at x=+-0.62, marks seat_0/1); all but the stall with a _far
- city_lifeguard 4.1 x 2.45 x 4.1, 2152 (stilts end at z=0; deck at z=1.0 after the shift, front -y with serving window, stairs on the +x side; marks stand/watch), _far 104; city_bench_prom 1.76 x 0.74 x 0.93, 972 (seats at x=-0.45, 0, 0.45); city_planter 1.2 x 0.54 x 0.95, 2300
- city_crates 1.83 x 1.19 x 1.11, 2260; city_bollard 0.4 x 0.4 x 0.6, 852; city_statue 2.6 x 2.6 x 4.62, 2444 (robed lantern-bearer on a plinth, looking -y; light mark), _far 72; city_crane 3.1 x 8.84 x 9.11, 3516 (jib towards -y, hook mark, operator's hut), _far 88
- city_footbridge_span 6.02 x 1.9 x 1.59, 3796 (deck top at z=0.42, deck ends flush at x=+-3.0: lay end to end; 2 cm over because of a post cap); city_bridge_arch 10.1 x 3.0 x 7.25, 3120 (origin z=0 is street level, canal walls go down to -2.2, crest at z=2.52, steps up and down along x, ends at x=+-5), _far 88
- city_ferris 14.0 x 10.1 x 15.85, 1836 (stand: axle at z=15.4 on y=0, wheel plane x-z, boarding platform on the -y side with booth; marks axle, board), _far 64; city_ferris_wheel 28.4 x 2.0 x 28.4, 9112 (origin at the axle, axis along y, marks cabin_00..23 for the pivots on the rim at radius 14 starting at +x, going round towards +z), _far 128; city_ferris_cabin 2.6 x 2.6 x 2.79, 1816 (origin at the pivot, hangs below; round gondola, door towards -y, four seats on the back bench marks seat_0..3)

## Seats and stands (model space)
- Tram: driver stands at (6.35, 0, 0.92) front and (-6.35, 0, 0.92) rear (marks driver_front, driver_rear), facing outwards; controller at x=+-6.72, y=0.1.
  Bench seats (sit height z=1.32): x = -3.7, -1.0, 1.0, 3.7 on y = +0.93 and -0.93 (marks seat_0..7), more room along each bench (2.0, 1.0 m long). Doors at x = -5.3, -2.1, 2.1, 5.3 on both sides (marks door_0..3), 1.1 m wide.
- Canal boat: cross benches at x = -2.6, -1.2, 0.2, 1.6, 3.0, seats at y = +-0.45, z=0.4 (marks seat_<i>_l/_r, facing +x); helm/stern seat at x=-3.9 (mark helm).
- Rowboat: rower sits at (0, 0, 0.14) facing the stern (-x); rowlocks (0, +-0.68, 0.45); front mark (1.7, 0, 0.4). Oar's lock point is its origin.
- Cable car: seats along both long sides at y=+-0.85, x = -0.8, 0, 0.8, z=-3.14 (marks seat_0..5); doorways at x=+-1.35 (door_a, door_b), floor at z=-3.65.

## Half done right now
Nothing: all ids of part B are made, shipped and imported (53 fbx in Game/Assets/Art/Catalogue/city).

## Left to do
Nothing in the brief. A look by Valerie may ask for changes.

## Not tested / known wrong
Looks not seen (no renders, by rule). Tram is 12680 triangles (5% over 12000). Lighthouse is 26 m with the vane (brief: about 24). Palm and pine hold to 2672 and 2556 (brief 2500). The fountain, kiosk, stall and cafe set have a pleated cloth/stone look made from simple lathes: judge by eye. The tram doors are open doorways with the leaves folded back (no moving doors). city_stall, city_bollard, city_crates, city_planter, city_bench_prom, city_railing, city_lamp_old and city_footbridge_span are under 2.5 m or not tall and have no _far. Seat marks in the glb are fractions of the box (the importer's empties carry exact points).
