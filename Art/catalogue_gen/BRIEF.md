# Modelling catalogue items for Together (brief for each helper)

You are modelling furniture and objects, in Blender, by writing Python scripts, for a cosy stylised (MiSide-like,
painted pastel) multiplayer house game. Players place these in their house, so each must look like a finished,
properly made object at arm's length.

## Where things are

- Item list: `Art\catalogue_gen\items.json` (from the project folder) (id, cat, p = description,
  size = real longest side in metres, faces = triangle budget). Model only the ids you were given.
- Kit: `Art\catalogue_gen\cat_kit.py` (from the project folder) (read its top docstring first).
- Modelling toolkit: `Art\blender\tk.py` (from the project folder). Read the signatures and docstrings of:
  `mat, box (bevel=, segs=), cyl, lathe (profile of (radius, height) points, turned), loft, loft_y, tube_path,
  soft (puffy rounded cushion block), blob, rod, arc, flat, rot, join, set_origin, col`.
- Good examples of the standard wanted (read one or two before starting):
  `Art\blender\s07_kitchen_hard.py` (spindle-back chairs: lathe-turned legs, tube spindles, bent rail),
  `Art\blender\s02_hall_hard.py` (louvred cabinet, turned legs, cup pulls), `Art\blender\s06_living_hard.py`.
- Your scripts: `Art\catalogue_gen\items\<cat>\<id>.py` (from the project folder), one per item, starting:

```python
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('<id>')
M = tk.mat
c = tk.col('item')
# ... model ...
K.finish()
```

- Run each one (Bash / shell):
  `"/c/Program Files/Blender Foundation/Blender 5.1/blender.exe" -b --factory-startup -P "<script path>" 2>&1 | grep -E "\[kit\]|Error|Traceback|line [0-9]+"`
  Success is a line starting `[kit] DONE <id>`. On an error, read the traceback, fix the script, run it again.
  Output lands in `Art\catalogue\final\<cat>\` (.glb, .png, .json). Never edit or delete anything outside
  `Art\catalogue_gen\items\<your categories>\` and the output files of your own items.

## The quality bar (important)

- Model the real object as it is really made: turned legs with lathe profiles (not plain cylinders), bevelled
  edges on every hard piece (`bevel=` on tk.box, never sharp 90-degree boxes), upholstery as puffy `tk.soft` cushions
  with seams, frames with mouldings, handles and knobs, real proportions. Look at how the real thing is built
  (rails, aprons, stretchers, panels, hinges, feet, pipes, cords) and build those parts.
- Never make a thing out of a few plain stacked boxes and cylinders. Detail where the eye lands.
- Real size in metres, standing on z = 0, front facing -y (towards the viewer), centred near x = y = 0.
- Colours: soft painted pastels and warm woods, like a cosy anime room. Material names must start with a kind word
  so the game paints them right: `wood_`, `fabric_`, `metal_`, `paint_`, `ceramic_`, `glass_`, `plastic_`, `plant_`,
  `paper_`, `rubber_`, `stone_`. Lit parts: lamp shades `lamp_shade` (or `lamp_shade_pink`), bulbs `lamp_bulb`,
  fairy lights `fairy_light` (use `emit=` and `emit_strength=` in tk.mat). TV screens `tv_screen`, monitors
  `pc_screen`. Mirrors `mirror`. Window-type glass `glass_clear`. Reuse a name only for the same colour.
- Picture frames (category frames): leave the picture area as its own flat quad with material named `photo_slot`
  (plain light grey), facing the front, so the game can put a real photo there later.
- Radios, TVs and speakers: give the front (dial, grille, screen) real detail; screens a separate `tv_screen` quad.
- Stay within the item's `faces` budget where you can (finish() decimates anything over it, which can blur detail,
  so prefer fewer segments on hidden parts over losing detail on visible ones).
- Spend real effort on each item, but keep moving: if one fights you after several tries, write down why and go on.
- Don't render extra previews or look at pictures to judge; the project owner reviews the results.

## When you finish

Reply with a short list: each id, done or not, its triangle count, and any problem.
