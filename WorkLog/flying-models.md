# Flying things and pool fittings (helper C)

## What was asked
Part C of WorkLog/city-models-brief.md: `drone_body`, `drone_prop`, `drone_gimbal`, `balloon_basket`, `balloon_burner`, `balloon_envelope`
(+ `_far`), `balloon_pegs`, then the `pool_*` fittings. Models only (Blender), no C#. Kit `Art/catalogue_gen/flykit.py`, `mk_flykit.py`.

## Decided
- Added `K.keep_origin()` to `cat_kit.py` (tiny, backward compatible): the prop, the gimbal and the balloon's three big pieces keep the origin they were
  modelled at instead of the bottom centre of the box. Items are built with `KIT_NOSCALE=1` so nothing is rescaled.
- Balloon pieces share one origin: the middle of the basket's footprint at its underside (z = 0). The basket's floor inside is at z = 0.12.
- mk_flykit.py only adds ids to items.json whose function already exists in flykit.py (so unfinished ids never reach the catalogue generator).
- Run helper: build with `KIT_NOSCALE=1 blender -b --factory-startup -P items/<cat>/<id>.py` under `.blender_lock`.

## Done (metres; model frame, front -y)
- drone_body (fly): 0.326 x 0.317 x 0.110, 6500 tris, 8 materials. Motor tops (propeller origin) at (+-0.145, +-0.140, 0.108); marks `motor_fl/fr/bl/br`
  (front = -y). Gimbal pivot (0, -0.088, 0.046), mark `gimbal`. Origin: middle under the feet, x and y at 0.
- drone_prop: 0.23 x 0.03 x 0.024, 596 tris, origin on its axis at the blade plane (z 0; hub -0.0085..0.015).
- drone_gimbal: 0.055 x 0.058 x 0.049, 1328 tris, origin at the ball's centre, lens to -y, pins to +-x.
- Drone total 8424 of 9000.

## Half done right now
Nothing.

## Left to do
pool_* (ladder, board, slide, light, lounger, ring, lilo, ball, steps, shower, parasol); then to_unity and the Unity import.

## Not tested / known wrong
Nothing looked at (no renders by rule). Drone body was decimated from 8548 to 6500 tris by the kit.

## Update: balloon done (all fbx written to Game/Assets/Art/Catalogue/fly, catalogue.json updated)
All balloon pieces share one origin: middle of the basket footprint at its underside; z 0 = basket bottom, floor inside 0.12, rim top 1.10.
- balloon_basket: 2.092 x 1.712 x 2.10 (body 2.0 x 1.5, corners r 0.22; posts and handles stand outside), 13999 tris. Floor top z 0.12. Rim (leather) top z 1.10.
  Four steel uprights outside the corners at (+-0.953, +-0.703), up to z 2.10 (marks post_0..3). Gas bottles at (+-0.76, +-0.51), valves at z 0.92 (marks valve_0..3).
- balloon_burner: 1.967 x 1.47 x 1.8, 4520 tris. Frame on the post heads at z 2.10 to 2.14; two burners at x +-0.2, heads about z 2.75; hoses down to the two front bottles (-y).
- balloon_envelope: 15.26 wide, z 2.14 (ropes) to 19.9, 7336 tris. Hoop (mouth) at z 3.0, r 1.30; crown at z 19.8. 24 gores, materials balloon_a/b (alternate) and balloon_c (skirt, belly band, crown); outer and inner surfaces.
- balloon_envelope_far: 360 tris, same silhouette, outside only.
- balloon_pegs: 5.49 x 5.50 x 0.135, 4000 tris, origin at the middle of the mat, on the ground.

## Half done right now
Unity import (`./run_unity.sh TogetherCatalogueBatch.ImportNewer`) was blocked 2026-12-16 by somebody else's compile errors in Assets/Scripts/Build/Pools.cs; run it again later. Models are converted to FBX already.

## Update: pool things done, all imported (2026-12-16)
Unity import (ImportNewer) finished OK; 8 fly + 11 pool fbx imported. Origins: ladder, steps and light keep the origin as modelled (z 0 = deck edge; light's wall plane is y 0, origin at the lamp centre); the rest stand on z 0, centred.
- pool_ladder 0.60 x 0.70 x 2.09 (z -1.14..0.95; rails hook over the edge, flanges on the deck at y +0.34), 3160 tris
- pool_board 0.92 x 2.85 x 0.85 (hinge end top at z 0.80, tip reaches y -1.6, stand on the deck at +y), 2504
- pool_slide 1.16 x 4.97 x 2.65 (platform top z 2.0, chute lands at y -3.45, z 0.37; ladder on the back to y +1.45), 3662
- pool_light 0.24 x 0.08 x 0.25 (back on the wall plane y 0, stands out to -y; lens emissive), 772
- pool_lounger 0.70 x 2.11 x 0.88 (head at +y), 2776; pool_ring 0.91 dia, 1224; pool_lilo 0.76 x 1.9 x 0.16, 2928; pool_ball 0.4 dia, 1188
- pool_steps 2.26 x 2.06 x 2.25 (treads at z -0.3, -0.6, -0.9, -1.2, 0.4 m deep each, solid to -1.25, grab rails to z +0.97), 4000
- pool_shower 0.34 x 0.64 x 2.34, 2224; pool_parasol 2.63 dia x 2.62 high, 1952
## Not tested / known wrong
Nothing was looked at (rules: numbers only). Wicker weave is a displaced surface (checker bumps, 0.18 m period), not woven strands. The envelope's inside is a coarser
second surface. pool_slide has no legs out over the water (cantilever with two braces). pool_steps and drone_body/balloon_basket/pegs were decimated a little by the kit.
Game/Assets/Art/Catalogue/catalogue.json (shared) is updated by to_unity but not committed by me.
