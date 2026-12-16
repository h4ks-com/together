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

## Seats and stands (model space)
- Tram: driver stands at (6.35, 0, 0.92) front and (-6.35, 0, 0.92) rear (marks driver_front, driver_rear), facing outwards; controller at x=+-6.72, y=0.1.
  Bench seats (sit height z=1.32): x = -3.7, -1.0, 1.0, 3.7 on y = +0.93 and -0.93 (marks seat_0..7), more room along each bench (2.0, 1.0 m long). Doors at x = -5.3, -2.1, 2.1, 5.3 on both sides (marks door_0..3), 1.1 m wide.
- Canal boat: cross benches at x = -2.6, -1.2, 0.2, 1.6, 3.0, seats at y = +-0.45, z=0.4 (marks seat_<i>_l/_r, facing +x); helm/stern seat at x=-3.9 (mark helm).
- Rowboat: rower sits at (0, 0, 0.14) facing the stern (-x); rowlocks (0, +-0.68, 0.45); front mark (1.7, 0, 0.4). Oar's lock point is its origin.
- Cable car: seats along both long sides at y=+-0.85, x = -0.8, 0, 0.8, z=-3.14 (marks seat_0..5); doorways at x=+-1.35 (door_a, door_b), floor at z=-3.65.

## Half done right now
Next: city_fountain, city_kiosk, city_stall, city_cafe_set, city_parasol_beach, city_lifeguard, bench, planter, crane, crates, bollard, statue, footbridge, bridge arch, ferris x3.
The last Unity import failed on someone else's compile error (RemotePlayer.cs 'swimming'): run ./run_unity.sh TogetherCatalogueBatch.ImportNewer again once it compiles; fbx for the earliest ids exist.

## Left to do
Everything after the cable car, in the brief's order, each with `_far` where taller than 2.5 m.

## Not tested / known wrong
Looks not seen (no renders, by rule). Tram is 5% over its 12000 triangle budget.
