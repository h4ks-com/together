import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('ladder_shelf')
M = tk.mat
c = tk.col('item')
random.seed(5)

wood = M('wood_honey', '#DA9970', scale=2)
wood_d = M('wood_walnut', '#A96E4E', scale=2)
ceramic = M('ceramic_mint', '#A6C5C3', rough=0.35, paint=0.03)
ceramic_p = M('ceramic_pink', '#F2B5C4', rough=0.35, paint=0.03)
leaf = M('plant_leaf_green', '#7DB873', paint=0.05, scale=6)
leaf_d = M('plant_leaf_dark', '#5E9C62', paint=0.05, scale=6)
soil = M('stone_soil', '#6B5141', paint=0.08)

# two leaning stiles (front and back) so the frame reads as a ladder
for x in (-0.27, 0.27):
    tk.rod('stile_back', (x, 0.1, 0.0), (x, 0.13, 1.8), 0.018, wood, c, segs=12)
    tk.rod('stile_front', (x, -0.11, 0.0), (x, 0.08, 1.8), 0.02, wood, c, segs=12)
# ladder rungs run as shelves, each a slim board with a small bevel
ZS = [0.04, 0.46, 0.88, 1.3, 1.72]
for i, z in enumerate(ZS):
    tk.box('shelf_%d' % i, -0.3, -0.15, z, 0.3, 0.13, z + 0.024, wood, c, bevel=0.007, segs=2)
    # a diagonal brace under each shelf for the stile tilt
    if i < len(ZS) - 1:
        tk.rod('brace', (-0.27, -0.01, z + 0.024), (0.27, -0.01, ZS[i + 1] - 0.02), 0.008, wood_d, c, segs=6)

# plants: one pot per shelf, different heights and leaves
def plant(px, pz, py, pot, scale, tilt):
    tk.lathe('pot', [(0.0, 0.0), (0.05, 0.0), (0.062, 0.05), (0.066, 0.1), (0.058, 0.11), (0.0, 0.11)], (px, py, pz), pot, c, segs=26)
    tk.lathe('soil', [(0.0, 0.0), (0.058, 0.0), (0.0, 0.0)], (px, py, pz + 0.105), soil, c, segs=24, resample=0)
    for k in range(5):
        a = math.radians(k * 72 + tilt)
        s = scale * (0.85 + 0.15 * (k % 2))
        tk.blob('leaf', (px + math.cos(a) * 0.035, py + math.sin(a) * 0.035, pz + 0.16 + 0.03 * (k % 3)),
                (0.03 * s / 0.8, 0.012, 0.075 * s / 0.8), leaf if k % 2 else leaf_d, c, rx=20, ry=0, rz=k * 72 + tilt, segs=10, rings=6)

plant(-0.16, ZS[0] + 0.024, -0.03, ceramic, 1.0, 10)
plant(0.13, ZS[1] + 0.024, -0.03, ceramic_p, 0.9, 40)
plant(-0.12, ZS[2] + 0.024, -0.02, ceramic_p, 1.0, 5)
plant(0.16, ZS[3] + 0.024, -0.03, ceramic, 0.85, 25)
# a trailing pot at the very top
tk.lathe('top_pot', [(0.0, 0.0), (0.045, 0.0), (0.055, 0.05), (0.06, 0.08), (0.0, 0.08)], (0.0, -0.02, ZS[4] + 0.024), ceramic, c, segs=24)
for k in range(4):
    tk.rod('vine', (0.04 - 0.02 * k, -0.02, ZS[4] + 0.1), (0.04 - 0.02 * k - 0.03, -0.02, ZS[4] - 0.12 + 0.05 * k), 0.007, leaf_d, c, segs=5)

K.finish()
