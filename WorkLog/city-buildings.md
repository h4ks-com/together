# City buildings (helper A): the building kit

Category `citykit`. Files: `Art/catalogue_gen/citykit.py` (kit: helpers + one class per style), `mk_citykit.py` (adds ids to
items.json, writes `items/citykit/<id>.py`; `mk_citykit.py sizes` syncs sizes), `run_citykit.py -- <style|ids>` (builds many in one
Blender, prints CHECK lines: z >= 0, x within +-1.5, height, y -1.3..0.25, loose verts), `citykit_table.py` (prints the table below).
All runs with KIT_NOSCALE=1 and centre(0, 0): origins stay at the wall centre foot / the corner point.

Conventions as built: wall face y = 0, openings recessed (reveals built), no back. Corners: L-shaped, at the origin, cover
x -t..0.33 along the front and y -t..0.33 along the side (t = how far they stand out). Tops: foot at z = 0, run x -1.5..1.5,
may reach back to y = +0.25 (eaves tiles). Far versions: plain wall quad + flat panels 1.5 to 3 cm proud (no z-fighting) + boxes.
Shared materials: city_wall, city_trim, city_glass, city_accent, wood_city, paint_city_shutter, paint_city_door, metal_city,
ceramic_city_roof, stone_city, plant_city_leaf, plant_city_flower, plant_city_flower2.

## Progress
- old: all 22 built, imported to Unity (to_unity done; ImportNewer not yet run).
- next: deco, canal, port, tall.

## Measured table
| id | size x, y, z (m) | tris | materials |
|---|---|---|---|
| city_old_g_corner | 0.40, 0.40, 4.00 | 260 | city_wall stone_city |
| city_old_g_corner_far | 0.37, 0.37, 4.00 | 20 | stone_city |
| city_old_g_door | 3.00, 0.63, 4.00 | 782 | city_trim city_wall metal_city paint_city_door stone_city |
| city_old_g_door_far | 3.00, 0.35, 4.00 | 46 | city_trim city_wall paint_city_door stone_city |
| city_old_g_shop | 3.00, 1.23, 4.00 | 828 | city_accent city_glass city_trim city_wall metal_city paint_city_door stone_city wood_city |
| city_old_g_shop_far | 3.00, 1.00, 4.00 | 44 | city_accent city_glass city_trim city_wall wood_city |
| city_old_g_window | 3.00, 0.30, 4.00 | 896 | city_glass city_trim city_wall metal_city paint_city_shutter stone_city |
| city_old_g_window_far | 3.00, 0.10, 4.00 | 40 | city_glass city_trim city_wall paint_city_shutter stone_city |
| city_old_roof_a | 2.00, 0.72, 1.98 | 928 | ceramic_city_roof city_trim city_wall stone_city |
| city_old_roof_b | 1.74, 1.63, 1.92 | 646 | ceramic_city_roof city_glass city_trim city_wall paint_city_shutter wood_city |
| city_old_top | 3.00, 0.78, 0.74 | 432 | ceramic_city_roof city_trim wood_city |
| city_old_top_corner | 0.60, 0.59, 0.67 | 186 | ceramic_city_roof city_trim wood_city |
| city_old_top_corner_far | 0.42, 0.42, 0.52 | 14 | ceramic_city_roof city_trim |
| city_old_top_far | 3.00, 0.67, 0.66 | 12 | ceramic_city_roof city_trim |
| city_old_u_balcony | 3.00, 1.15, 3.20 | 1810 | ceramic_city_roof city_glass city_trim city_wall metal_city paint_city_shutter plant_city_flower plant_city_leaf stone_city |
| city_old_u_balcony_far | 3.00, 0.95, 3.20 | 40 | city_glass city_trim city_wall metal_city paint_city_shutter stone_city |
| city_old_u_corner | 0.40, 0.40, 3.20 | 220 | city_wall stone_city |
| city_old_u_corner_far | 0.37, 0.37, 3.20 | 20 | stone_city |
| city_old_u_window | 3.00, 0.50, 3.20 | 986 | city_glass city_trim city_wall paint_city_shutter plant_city_flower plant_city_flower2 plant_city_leaf wood_city |
| city_old_u_window2 | 3.00, 0.42, 3.20 | 1200 | city_glass city_trim city_wall metal_city paint_city_shutter |
| city_old_u_window2_far | 3.00, 0.20, 3.20 | 30 | city_glass city_trim city_wall metal_city paint_city_shutter |
| city_old_u_window_far | 3.00, 0.32, 3.20 | 30 | city_glass city_trim city_wall paint_city_shutter plant_city_leaf |
