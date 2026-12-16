# The island city, drone, balloons, pools (batch of 2026-12-16)

## What was asked
"mobile phone operated camera drone; hot air balloons that really go up in the sky; a much bigger (probably culled at
runtime) city rather than this tiny street. this city should have NO cars or motor vehicles but other things may be on the
table as long as it doesn't need a road, on an island surrounded by ocean, to GTA vice city proportions. we'll populate
after it's built; fix videos; footstep sounds; pools that can actually be swum in; Cappie's lean; bookcase flicker."

## Decided (Valerie's answers)
- Map: **two halves and a lagoon**, about 3 km north to south. West half, north to south: OLD TOWN on hills, CENTRE (towers,
  trams), HARBOUR. East half, north to south: BEACH (hotels, promenade), CANAL QUARTER, and her own house and street,
  unchanged. Calm lagoon between, footbridges and boats across it. Sea all round.
- Districts differ; between buildings: canals, tram avenues in grass, lanes and stairs, cable cars up the hills.
- Buildings: finished outsides now, shut doors; opened one by one later. Everything editable in build mode from the map.
- Trams, canal boats, cable cars run themselves and anyone may take the controls; rowing boats are the player's to steer.
- Drone: phone app, picture on the phone, one key fills the screen; steady (hovers, stops before walls, return to me, follow)
  plus a sport mode that flips and can crash. Photos and videos to the gallery, live to the TV.
- Balloons steered freely with the movement keys; burner by hand; room for friends and companions; above the clouds.
- Pools: ready-made and drawn by hand, any depth, tiles, edging, steps, ladders, lights, diving board. The sea swims the same.

## Who does what
- Lead (Fable): all C#, the map, the runtime. This file.
- Helper A, `city-buildings.md`: the building kit. Helper B, `city-things.md`: what stands and moves in the city.
  Helper C, `flying-models.md`: drone, balloon, pool fittings.

## Done
- Phone videos and live TV (df: test_video.sh), walks (feet planted), bookcase flicker, footsteps (test_steps.sh).

## Pools and swimming (done, committed)
World/Water.cs, Build/Pools.cs, PoolToys.cs, BuildMode.Pools.cs, FirstPersonController.Swim.cs; `./test_pool.sh <vrm> Build_Test [ai]` passes. Not looked at by her yet.

## Camera drone (done, committed)
Fly/Drone.cs, Fly/DroneHands.cs, phone's Drone app; `./test_drone.sh <vrm> Build_Test` passes. Two-player sync not run with two real copies.

## Balloons and what carries people (done, committed)
Fly/Craft.cs (base for everything people ride in: places, walking about aboard, who steers, sync `MoveCraft`, shared clock `Craft.Now`), Fly/Balloon.cs (`Balloon.Make(key, at, yaw, livery, parent)` for the island's own; the catalogue's basket becomes one too), Player/FirstPersonController.Aboard.cs, AI/AiAgent.Craft.cs (get_aboard, get_out, fly_balloon, follows aboard), World/Clouds.cs. `./test_balloon.sh <vrm> Build_Test` passes. Trams, boats, cable cars: subclass Craft.
Sky shader globals: `_TgAloft`, `_TgIsland` (1 = no painted skyline; set it when the island is up).

## The island: how it is being built (lead's design, 2026-12-16; Windows Update restarted the computer 04:14, nothing lost)
Folder `Scripts/Town/`. Map units as the street's (x east, y north, metres; `PlanDoc.World`). Island centre (-600, 1050), about 2.1 x 3 km; her house stays at
(13, 11) in the south-east. Sea level y -1.0 (`TownPlan.Sea`), streets at -0.2. One 4 m height grid is the truth for ground, water, walking and buildings.
- TownPlan (pure data, made from a seed on a worker thread; her edits kept apart as added/changed/removed ids in town.json), TownLand (grid, ground tiles, paving
  drawn from a distance map in a shader), TownKit (kit parts baked to vertex-coloured meshes: near, mid, plus an always-there box and roof per building), Town (runtime, LOD, props, sea).
- Trams, boats, cable cars: Craft subclasses on the plan's lines. Companions: A* over the same grid. Street's ring of hills (`Beyond`) is replaced by the island.
