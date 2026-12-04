import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('wall_shelf')
M = tk.mat
c = tk.col('item')

oak = M('wood_oak', '#D6A77A', scale=2)
oak_d = M('wood_oak_dark', '#BE8D60', scale=2)
ceramic = M('ceramic_cream', '#F6EFE2', rough=0.35, paint=0.03)
ceramic_p = M('ceramic_pink', '#F2B5C4', rough=0.35, paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
glass = M('glass_clear', '#E6F4F7', rough=0.05, paint=0)
candle = M('paint_candle_cream', '#FFF6E0', paint=0.02)
wax_flame = M('lamp_bulb', '#FFD58A', paint=0.02, emit='#FFC46B', emit_strength=3.0)
book_m = M('paper_book_mint', '#A8D8C8', paint=0.04)
book_r = M('paper_book_rose', '#F2A7B8', paint=0.04)
book_b = M('paper_book_sky', '#A8CDE8', paint=0.04)

# plank sits on z = 0; the wall is at y = +0.1 and the shelf projects toward -y
W, D, T = 0.9, 0.2, 0.034
tk.box('plank', -W / 2, -D + 0.02, 0.12, W / 2, 0.1, 0.12 + T, oak, c, bevel=0.01, segs=3)
# two hidden-ish brackets under the plank, drawn as thin rods
for x in (-0.3, 0.3):
    tk.box('bracket', x - 0.012, -0.12, 0.03, x + 0.012, -0.11, 0.12, brass, c, bevel=0.003, segs=2)
    tk.rod('bracket_arm', (x, -0.11, 0.03), (x, -0.02, 0.12), 0.008, brass, c, segs=8)

z = 0.12 + T
# a small vase, a bud vase, a glass dome, a trinket box and books, arranged across the plank
tk.lathe('vase', [(0.0, 0.0), (0.045, 0.0), (0.05, 0.02), (0.035, 0.07), (0.028, 0.1), (0.04, 0.13), (0.035, 0.14), (0.0, 0.14)],
         (-0.3, -0.08, z), ceramic, c, segs=28)
tk.lathe('bud', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.03), (0.012, 0.06), (0.0, 0.06)], (-0.22, -0.1, z), ceramic_p, c, segs=18)
tk.lathe('dome_base', [(0.0, 0.0), (0.06, 0.0), (0.06, 0.008), (0.0, 0.008)], (0.02, -0.08, z), brass, c, segs=28, resample=0)
tk.lathe('dome', [(0.0, 0.008), (0.06, 0.008), (0.062, 0.02), (0.055, 0.06), (0.03, 0.09), (0.0, 0.095)], (0.02, -0.08, z), glass, c, segs=32)
tk.lathe('trinket_box', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.02), (0.04, 0.03), (0.0, 0.03)], (0.25, -0.06, z), ceramic_p, c, segs=24)
for k, (bx, bw, bh) in enumerate(((0.3, 0.024, 0.11), (0.32, 0.03, 0.1), (0.35, 0.022, 0.12))):
    m = (book_m, book_r, book_b)[k]
    tk.box('book', bx, -0.16, z, bx + bw, -0.02, z + bh, m, c, bevel=0.003, segs=2)
# a single candle in brass holder
tk.lathe('candle_holder', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.006), (0.006, 0.01), (0.006, 0.03), (0.0, 0.03)], (-0.1, -0.12, z), brass, c, segs=18)
tk.cyl('candle', -0.1, -0.12, z + 0.03, z + 0.1, 0.012, 0.012, candle, c, segs=16)
tk.blob('flame', (-0.1, -0.12, z + 0.11), (0.006, 0.006, 0.01), wax_flame, c, segs=8, rings=6)

K.finish()
