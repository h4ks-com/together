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
balloon_basket, balloon_burner, balloon_envelope, balloon_envelope_far, balloon_pegs, then pool_*; then to_unity + `./run_unity.sh TogetherCatalogueBatch.ImportNewer`.

## Not tested / known wrong
Nothing looked at (no renders by rule). Drone body was decimated from 8548 to 6500 tris by the kit.
