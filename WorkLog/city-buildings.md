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
- All 110 ids built (5 styles x 12 parts + 50 far versions), every CHECK ok, all within budget (old u_window2 exactly 1200),
  converted with to_unity, sizes synced into items.json (mk_citykit.py sizes).
- Unity: ImportNewer run; all 110 prefabs are in Game/Assets/Resources/Catalogue (committed). Not looked at in play.

## Measured table
| id | size x, y, z (m) | tris | materials |
|---|---|---|---|
| city_canal_g_corner | 0.35, 0.35, 4.00 | 124 | city_trim city_wall stone_city |
| city_canal_g_corner_far | 0.31, 0.31, 4.00 | 20 | city_wall |
| city_canal_g_door | 3.00, 1.49, 4.00 | 1220 | city_glass city_trim city_wall metal_city paint_city_door |
| city_canal_g_door_far | 3.00, 1.30, 4.00 | 22 | city_glass city_trim city_wall paint_city_door |
| city_canal_g_shop | 3.00, 0.60, 4.00 | 636 | city_accent city_glass city_trim city_wall metal_city paint_city_door |
| city_canal_g_shop_far | 3.00, 0.08, 4.00 | 26 | city_accent city_glass city_trim city_wall |
| city_canal_g_window | 3.00, 0.21, 4.00 | 596 | city_glass city_trim city_wall metal_city |
| city_canal_g_window_far | 3.00, 0.03, 4.00 | 12 | city_glass city_trim city_wall |
| city_canal_roof_a | 3.00, 0.46, 2.82 | 558 | city_glass city_trim city_wall |
| city_canal_roof_b | 3.00, 1.28, 3.38 | 954 | city_glass city_trim city_wall metal_city wood_city |
| city_canal_top | 3.00, 0.24, 0.46 | 264 | city_trim |
| city_canal_top_corner | 0.24, 0.24, 0.46 | 88 | city_trim |
| city_canal_top_corner_far | 0.24, 0.24, 0.42 | 26 | city_trim |
| city_canal_top_far | 3.00, 0.24, 0.42 | 10 | city_trim |
| city_canal_u_balcony | 3.00, 0.76, 3.20 | 1288 | ceramic_city_roof city_glass city_trim city_wall metal_city paint_city_door plant_city_flower plant_city_leaf |
| city_canal_u_balcony_far | 3.00, 0.60, 3.20 | 18 | city_glass city_trim city_wall metal_city |
| city_canal_u_corner | 0.35, 0.35, 3.20 | 104 | city_trim city_wall stone_city |
| city_canal_u_corner_far | 0.31, 0.31, 3.20 | 20 | city_wall |
| city_canal_u_window | 3.00, 0.21, 3.20 | 754 | city_glass city_trim city_wall metal_city |
| city_canal_u_window2 | 3.00, 0.21, 3.20 | 710 | city_glass city_trim city_wall |
| city_canal_u_window2_far | 3.00, 0.03, 3.20 | 12 | city_glass city_trim city_wall |
| city_canal_u_window_far | 3.00, 0.03, 3.20 | 8 | city_glass city_trim city_wall |
| city_deco_g_corner | 0.42, 0.42, 4.00 | 176 | city_trim city_wall |
| city_deco_g_corner_far | 0.42, 0.42, 4.00 | 28 | city_trim |
| city_deco_g_door | 3.00, 1.20, 4.00 | 992 | city_accent city_glass city_trim city_wall |
| city_deco_g_door_far | 3.00, 0.95, 4.00 | 22 | city_glass city_trim city_wall |
| city_deco_g_shop | 3.00, 1.07, 4.00 | 478 | city_accent city_glass city_trim city_wall |
| city_deco_g_shop_far | 3.00, 0.85, 4.00 | 34 | city_accent city_glass city_trim city_wall |
| city_deco_g_window | 3.00, 0.52, 4.00 | 340 | city_glass city_trim city_wall |
| city_deco_g_window_far | 3.00, 0.34, 4.00 | 22 | city_glass city_trim city_wall |
| city_deco_roof_a | 2.60, 1.25, 2.60 | 712 | city_accent city_wall metal_city |
| city_deco_roof_b | 2.70, 2.70, 4.76 | 1440 | city_accent city_glass city_trim city_wall metal_city |
| city_deco_top | 3.00, 0.33, 1.39 | 362 | city_trim city_wall |
| city_deco_top_corner | 0.51, 0.51, 1.20 | 194 | city_trim city_wall |
| city_deco_top_corner_far | 0.46, 0.46, 1.00 | 28 | city_trim |
| city_deco_top_far | 3.00, 0.30, 1.34 | 52 | city_trim city_wall |
| city_deco_u_balcony | 3.00, 1.20, 3.20 | 1288 | ceramic_city_roof city_glass city_trim city_wall plant_city_flower plant_city_leaf |
| city_deco_u_balcony_far | 3.00, 1.00, 3.20 | 26 | city_glass city_trim city_wall |
| city_deco_u_corner | 0.42, 0.42, 3.20 | 176 | city_trim city_wall |
| city_deco_u_corner_far | 0.42, 0.42, 3.20 | 28 | city_trim |
| city_deco_u_window | 3.00, 0.47, 3.20 | 320 | city_glass city_trim city_wall |
| city_deco_u_window2 | 3.00, 0.39, 3.20 | 820 | city_glass city_trim city_wall |
| city_deco_u_window2_far | 3.00, 0.03, 3.20 | 16 | city_glass city_trim city_wall |
| city_deco_u_window_far | 3.00, 0.32, 3.20 | 18 | city_glass city_trim city_wall |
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
| city_port_g_corner | 0.55, 0.55, 4.00 | 68 | city_wall stone_city |
| city_port_g_corner_far | 0.44, 0.44, 4.00 | 20 | city_wall |
| city_port_g_door | 3.00, 0.65, 4.00 | 746 | city_trim city_wall metal_city paint_city_door stone_city wood_city |
| city_port_g_door_far | 3.00, 0.08, 4.00 | 28 | city_trim city_wall paint_city_door stone_city |
| city_port_g_shop | 3.00, 1.17, 4.00 | 663 | city_accent city_glass city_trim city_wall metal_city paint_city_door stone_city wood_city |
| city_port_g_shop_far | 3.00, 0.90, 4.00 | 48 | city_accent city_glass city_trim city_wall stone_city wood_city |
| city_port_g_window | 3.00, 0.34, 4.00 | 473 | city_glass city_trim city_wall metal_city stone_city |
| city_port_g_window_far | 3.00, 0.08, 4.00 | 28 | city_glass city_trim city_wall stone_city |
| city_port_roof_a | 1.84, 2.65, 2.55 | 476 | ceramic_city_roof metal_city paint_city_door wood_city |
| city_port_roof_b | 1.88, 1.94, 2.95 | 1020 | metal_city paint_city_shutter |
| city_port_top | 3.00, 0.48, 1.12 | 388 | city_wall stone_city |
| city_port_top_corner | 0.61, 0.61, 1.38 | 80 | city_wall stone_city |
| city_port_top_corner_far | 0.22, 0.22, 1.10 | 26 | city_wall |
| city_port_top_far | 3.00, 0.47, 1.10 | 12 | city_wall |
| city_port_u_balcony | 3.00, 1.30, 3.20 | 654 | city_trim city_wall metal_city paint_city_door wood_city |
| city_port_u_balcony_far | 3.00, 1.10, 3.20 | 46 | city_trim city_wall metal_city |
| city_port_u_corner | 0.54, 0.54, 3.20 | 72 | city_wall |
| city_port_u_corner_far | 0.44, 0.44, 3.20 | 20 | city_wall |
| city_port_u_window | 3.00, 0.29, 3.20 | 337 | city_glass city_trim city_wall metal_city stone_city |
| city_port_u_window2 | 3.00, 1.08, 3.20 | 732 | city_trim city_wall metal_city paint_city_door stone_city wood_city |
| city_port_u_window2_far | 3.00, 0.85, 3.20 | 36 | city_trim city_wall wood_city |
| city_port_u_window_far | 3.00, 0.08, 3.20 | 26 | city_glass city_trim city_wall |
| city_tall_g_corner | 0.52, 0.52, 4.00 | 176 | city_trim city_wall |
| city_tall_g_corner_far | 0.54, 0.54, 4.00 | 24 | city_trim |
| city_tall_g_door | 3.00, 1.29, 4.00 | 824 | city_accent city_glass city_trim city_wall metal_city stone_city |
| city_tall_g_door_far | 3.00, 1.00, 4.00 | 34 | city_accent city_glass city_trim city_wall |
| city_tall_g_shop | 3.00, 0.42, 4.00 | 364 | city_accent city_glass city_trim city_wall metal_city stone_city |
| city_tall_g_shop_far | 3.00, 0.22, 4.00 | 36 | city_accent city_glass city_trim city_wall stone_city |
| city_tall_g_window | 3.00, 0.40, 4.00 | 746 | city_glass city_trim city_wall metal_city |
| city_tall_g_window_far | 3.00, 0.22, 4.00 | 26 | city_glass city_trim city_wall |
| city_tall_roof_a | 2.15, 2.19, 4.06 | 1216 | metal_city wood_city |
| city_tall_roof_b | 2.70, 2.70, 5.58 | 596 | city_accent city_glass city_trim |
| city_tall_top | 3.00, 0.48, 1.38 | 294 | city_trim city_wall |
| city_tall_top_corner | 0.52, 0.52, 1.40 | 98 | city_trim |
| city_tall_top_corner_far | 0.54, 0.54, 1.30 | 24 | city_trim |
| city_tall_top_far | 3.00, 0.32, 1.30 | 44 | city_trim |
| city_tall_u_balcony | 3.00, 0.79, 3.20 | 2038 | city_glass city_trim city_wall metal_city |
| city_tall_u_balcony_far | 3.00, 0.65, 3.20 | 34 | city_glass city_trim city_wall |
| city_tall_u_corner | 0.52, 0.52, 3.20 | 36 | city_trim |
| city_tall_u_corner_far | 0.54, 0.54, 3.20 | 24 | city_trim |
| city_tall_u_window | 3.00, 0.34, 3.20 | 426 | city_glass city_trim city_wall metal_city |
| city_tall_u_window2 | 3.00, 0.34, 3.20 | 574 | city_glass city_trim city_wall metal_city |
| city_tall_u_window2_far | 3.00, 0.22, 3.20 | 48 | city_glass city_trim city_wall |
| city_tall_u_window_far | 3.00, 0.22, 3.20 | 36 | city_glass city_trim city_wall |
