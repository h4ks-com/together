import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('toy_chest')
M = tk.mat
c = tk.col('item')

pink = M('paint_pastel_pink', '#F2B5C4', paint=0.03)
pink_d = M('paint_pastel_pink_dark', '#E39AAE', paint=0.03)
mint = M('paint_mint', '#BFE0D2', paint=0.03)
cream = M('paint_cream', '#F6EFE2', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
wood_c = M('wood_caramel', '#CC9367', scale=2)

W, D, H = 0.8, 0.45, 0.5
LEG = 0.06
B = LEG
# the body: sides, front and back boards with bevelled edges, a painted base
tk.box('base', -W / 2, -D / 2, 0, W / 2, D / 2, LEG, wood_c, c, bevel=0.01, segs=3)
tk.box('side_L', -W / 2, -D / 2, B, -W / 2 + 0.02, D / 2, H, pink, c, bevel=0.008, segs=3)
tk.box('side_R', W / 2 - 0.02, -D / 2, B, W / 2, D / 2, H, pink, c, bevel=0.008, segs=3)
tk.box('front', -W / 2 + 0.02, -D / 2, B, W / 2 - 0.02, -D / 2 + 0.02, H, mint, c, bevel=0.006, segs=3)
tk.box('back', -W / 2 + 0.02, D / 2 - 0.02, B, W / 2 - 0.02, D / 2, H, mint, c, bevel=0.006, segs=3)
# a painted lip inside the top edge
for k, (a, b, c0, d) in enumerate(((-W / 2 + 0.02, W / 2 - 0.02, -D / 2 + 0.02, -D / 2 + 0.03), (-W / 2 + 0.02, W / 2 - 0.02, D / 2 - 0.03, D / 2 - 0.02),
                                   (-W / 2 + 0.02, -W / 2 + 0.03, -D / 2 + 0.03, D / 2 - 0.03), (W / 2 - 0.03, W / 2 - 0.02, -D / 2 + 0.03, D / 2 - 0.03))):
    tk.box('lip_%d' % k, a, c0, H - 0.03, b, d, H - 0.012, pink_d, c)
tk.box('lining', -W / 2 + 0.02, -D / 2 + 0.02, B - 0.002, W / 2 - 0.02, D / 2 - 0.02, B + 0.006, cream, c)
# lid: rounded, with a moulding around the edge
L = []
L.append(tk.soft('lid', -W / 2 - 0.01, -D / 2 - 0.01, H, W / 2 + 0.01, D / 2 + 0.01, H + 0.05, pink, c, r=0.03, puff=0.012, cuts=6))
L.append(tk.box('lid_rim', -W / 2 - 0.012, -D / 2 - 0.012, H + 0.0, W / 2 + 0.012, D / 2 + 0.012, H + 0.008, pink_d, c, bevel=0.003, segs=2))
# two brass hinges at the back, a handle on the lid
for x in (-0.22, 0.22):
    tk.rod('hinge', (x, D / 2 + 0.004, H + 0.004), (x, D / 2 + 0.014, H + 0.004), 0.006, brass, c, segs=8)
tk.box('hinge_plate', -0.26, D / 2 + 0.002, H - 0.01, 0.26, D / 2 + 0.008, H + 0.01, brass, c, bevel=0.002, segs=2)
# lid handle: a turned knob pair with a bar
L.append(tk.arc('lid_handle', (0.0, 0.0, H + 0.02), 0.09, 180, 0, 0.007, brass, c, plane='xz', steps=20, segs=8))
for x in (-0.07, 0.07):
    L.append(tk.cyl('handle_post', x, 0, H + 0.04, H + 0.06, 0.008, 0.008, brass, c, segs=10))
C.lid('lid', L, D / 2 + 0.006, H + 0.004, angle=100)
C.bay('box', -W / 2 + 0.03, W / 2 - 0.03, -D / 2 + 0.03, D / 2 - 0.03, B, H - 0.02)
# feet: small painted cubes on the base
for x in (-W / 2 + 0.06, W / 2 - 0.06):
    for y in (-D / 2 + 0.06, D / 2 - 0.06):
        tk.lathe('foot', [(0.0, 0.0), (0.022, 0.0), (0.024, 0.006), (0.018, 0.012), (0.0, 0.012)], (x, y, 0), wood_c, c, segs=16)

K.finish()
