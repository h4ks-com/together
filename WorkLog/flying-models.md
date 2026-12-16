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
