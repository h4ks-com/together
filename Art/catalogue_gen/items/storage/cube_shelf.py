import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('cube_shelf')
M = tk.mat
c = tk.col('item')
random.seed(3)

wood = M('wood_honey', '#DA9970', scale=2)
wood_c = M('wood_caramel', '#CC9367', scale=2)
straw = M('wood_straw', '#E6C48E', scale=6)
straw_d = M('wood_straw_dark', '#C9A36B', scale=6)
paint = M('paint_cream', '#F6EFE2', paint=0.03)
ceramic = M('ceramic_mint', '#A6C5C3', rough=0.35, paint=0.03)
leaf = M('plant_leaf_green', '#7DB873', paint=0.05, scale=6)

W, D, H = 1.1, 0.36, 1.1
T = 0.024          # board thickness
# outer sides, top and bottom
tk.box('side_L', -W / 2, -D / 2, 0, -W / 2 + T, D / 2, H, wood, c, bevel=0.007, segs=3)
tk.box('side_R', W / 2 - T, -D / 2, 0, W / 2, D / 2, H, wood, c, bevel=0.007, segs=3)
tk.box('top', -W / 2, -D / 2, H - T, W / 2, D / 2, H, wood_c, c, bevel=0.01, segs=3)
tk.box('bottom', -W / 2, -D / 2, 0, W / 2, D / 2, T, wood_c, c, bevel=0.01, segs=3)
tk.box('back', -W / 2 + T, D / 2 - 0.012, T, W / 2 - T, D / 2, H - T, paint, c, bevel=0.004, segs=2)

# the grid: two vertical and two horizontal dividers make nine cubes
cell = (W - 2 * T) / 3
for k in (1, 2):
    x = -W / 2 + T + cell * k - T / 2
    tk.box('divider_v', x, -D / 2, T, x + T, D / 2 - 0.012, H - T, wood, c, bevel=0.005, segs=2)
for k in (1, 2):
    z = T + cell * k - T / 2
    tk.box('divider_h', -W / 2 + T, -D / 2, z, W / 2 - T, D / 2 - 0.012, z + T, wood, c, bevel=0.005, segs=2)

# baskets in four cubes, one cube holds a tiny plant, the rest stay open
def basket(name, cx, cz, m):
    prof = [(0.0, 0.0), (0.05, 0.0), (0.09, 0.02), (0.105, 0.06), (0.11, 0.1), (0.104, 0.112), (0.1, 0.11), (0.1, 0.0)]
    prof = [(r, h) for (r, h) in prof]
    tk.lathe(name, [(0.0, 0.0), (0.075, 0.0), (0.095, 0.03), (0.105, 0.07), (0.11, 0.11), (0.1, 0.12), (0.09, 0.1), (0.0, 0.1)],
             (cx, -0.02, cz), m, c, segs=32)
    # woven rim: a ring of tiny rods around the top edge
    tk.arc(name + '_rim', (cx, -0.02, cz + 0.115), 0.1, 0, 360, 0.008, straw_d, c, plane='xy', steps=24, segs=6)


cw = cell
basket('basket_a', -W / 2 + T + cw / 2, T + 0.02, straw)
basket('basket_b', -W / 2 + T + cw * 1.5 + T, T + 0.02, straw)
basket('basket_c', -W / 2 + T + cw / 2, T + cell + T + 0.02, straw)
basket('basket_d', -W / 2 + T + cw * 2.5 + 2 * T, T + cell + T + 0.02, straw)

# potted plant in the top right cube
px, py, pz = W / 2 - cw / 2 - T / 2, -0.02, T + cell * 2 + T + 0.02
tk.lathe('pot', [(0.0, 0.0), (0.04, 0.0), (0.05, 0.035), (0.055, 0.07), (0.05, 0.08), (0.0, 0.08)], (px, py, pz), ceramic, c, segs=24)
for (dx, dy, dz, s) in [(0, 0, 0.17, (0.05, 0.05, 0.1)), (0.04, 0.02, 0.15, (0.03, 0.03, 0.08)), (-0.035, 0.01, 0.15, (0.03, 0.03, 0.08))]:
    tk.blob('leaf', (px + dx, py + dy, pz + dz), s, leaf, c, segs=10, rings=6)

K.finish()
