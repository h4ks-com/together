import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('shoe_rack')
M = tk.mat
c = tk.col('item')
random.seed(9)

wood = M('wood_oak', '#D6A77A', scale=2)
wood_d = M('wood_oak_dark', '#BE8D60', scale=2)
canvas_r = M('shoe_canvas_rose', '#F08A9B', paint=0.05, scale=9)
canvas_n = M('shoe_canvas_navy', '#4D5E94', paint=0.05, scale=9)
canvas_m = M('shoe_canvas_mint', '#9FD3C2', paint=0.05, scale=9)
rubber = M('rubber_white', '#F7F2EA', rough=0.6, paint=0.02)
lace = M('shoe_lace', '#FFFDF6', paint=0.01)
insole = M('shoe_insole', '#E9D9C4', paint=0.03)

W, D, H = 0.8, 0.3, 0.8
# two side panels with feet, and three shelves tilted slightly up at the front
for x in (-W / 2, W / 2 - 0.02):
    tk.box('side', x, -D / 2, 0.02, x + 0.02, D / 2, H - 0.02, wood, c, bevel=0.006, segs=2)
    tk.box('foot', x, -D / 2 + 0.01, 0, x + 0.02, D / 2 - 0.01, 0.02, wood_d, c, bevel=0.004, segs=2)
ZS = [0.12, 0.38, 0.62]
for i, z in enumerate(ZS):
    b = tk.box('shelf_%d' % i, -W / 2 + 0.02, -D / 2 + 0.01, z, W / 2 - 0.02, D / 2 - 0.01, z + 0.018, wood, c, bevel=0.005, segs=2)
    tk.rot(b, rx=-4, pivot=(0, 0, z))
    # a lip at the front edge so shoes do not slide off
    tk.box('lip_%d' % i, -W / 2 + 0.02, -D / 2 - 0.004, z, W / 2 - 0.02, -D / 2 + 0.01, z + 0.03, wood_d, c, bevel=0.004, segs=2)
tk.box('top', -W / 2 - 0.01, -D / 2 - 0.01, H - 0.02, W / 2 + 0.01, D / 2 + 0.01, H, wood, c, bevel=0.008, segs=3)
tk.box('back', -W / 2 + 0.02, D / 2 - 0.015, 0.02, W / 2 - 0.02, D / 2, H - 0.02, wood_d, c, bevel=0.003, segs=2)


def sneaker(name, x, y, z, rz, m, hi=0.04):
    """One trainer lying on a shelf: a lofted upper with a rubber sole, lying along x. Centre at (x, y), base at z."""
    L = 0.24
    last = [(0.0, 0.016, 0.04), (0.04, 0.03, 0.052), (0.2, 0.036, 0.06), (0.5, 0.04, 0.05), (0.75, 0.041, 0.046), (0.92, 0.036, 0.04), (1.0, 0.01, 0.036)]
    last = tk.densify(last, 3)
    sole = tk.loft_y('sole', [(f * L, 0, 0.006, hw + 0.002, 0.006) for (f, hw, _) in last], rubber, c, n=20, p=3.0, resample=0)
    body = tk.loft_y('upper', [(f * L, 0, 0.012 + (h - 0.012) / 2, hw, (h - 0.012) / 2) for (f, hw, h) in last], m, c, n=20, p=2.4, resample=0)
    q = [sole, body, tk.blob('insole', (0, 0.09, 0.02), (0.027, 0.07, 0.005), insole, c, segs=12, rings=6)]
    q.append(tk.box('laces', -0.012, 0.13, 0.05, 0.012, 0.16, 0.06, lace, c, bevel=0.003, segs=2))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(0, L / 2, 0))
    for v in o.data.vertices:
        v.co.x += x
        v.co.y += y
        v.co.z += z
    o.data.update()
    return o


# shoes on each shelf: two per shelf, toes forward
for i, z in enumerate(ZS):
    sh = z + 0.018 + 0.0
    sneaker('shoe_%d_a' % i, -0.14, -0.02, sh, 90, (canvas_r, canvas_n, canvas_m)[i], )
    sneaker('shoe_%d_b' % i, 0.16, 0.02, sh, 90, (canvas_n, canvas_m, canvas_r)[i])

K.finish()
