import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('trunk_vintage')
M = tk.mat
c = tk.col('item')

leather = M('fabric_leather_tan', '#B5795A', rough=0.6, paint=0.06, scale=6)
leather_d = M('fabric_leather_dark', '#8C5A40', rough=0.6, paint=0.06, scale=6)
wood = M('wood_plywood', '#D9B28A', scale=3)
metal = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
lining = M('fabric_lining_rose', '#F2B5C4', paint=0.05, scale=5)

W, D, H = 0.9, 0.5, 0.36
LIDH = 0.12
# the box: rounded body with a leather skin, brass corners and straps
body = tk.box('body', -W / 2, -D / 2, 0.02, W / 2, D / 2, H, leather, c, bevel=0.018, segs=4)
body.data.materials.append(lining)
hole = tk.box('hole', -W / 2 + 0.022, -D / 2 + 0.022, 0.045, W / 2 - 0.022, D / 2 - 0.022, H + 0.05, lining, c)
tk.cut(body, hole)
tk.box('lining_floor', -W / 2 + 0.022, -D / 2 + 0.022, 0.04, W / 2 - 0.022, D / 2 - 0.022, 0.048, lining, c)
L = []
tk.box('base_board', -W / 2 + 0.01, -D / 2 + 0.01, 0, W / 2 - 0.01, D / 2 - 0.01, 0.02, wood, c, bevel=0.004, segs=2)
# lid: a domed top made from a soft form, sitting over the body
L.append(tk.soft('lid', -W / 2 + 0.01, -D / 2 + 0.01, H + 0.004, W / 2 - 0.01, D / 2 - 0.01, H + LIDH, leather, c, r=0.14, puff=0.05, cuts=8))
L.append(tk.box('lid_band', -W / 2 - 0.002, -D / 2 - 0.002, H + 0.001, W / 2 + 0.002, D / 2 + 0.002, H + 0.02, leather_d, c, bevel=0.006, segs=3))
L.append(tk.box('lid_lining', -W / 2 + 0.03, -D / 2 + 0.03, H - 0.002, W / 2 - 0.03, D / 2 - 0.03, H + 0.003, lining, c))
# brass corner caps on the bottom and top edges
for x in (-W / 2, W / 2):
    for y in (-D / 2, D / 2):
        tk.blob('corner', (x, y, 0.03), (0.02, 0.02, 0.02), metal, c, segs=10, rings=6)
        L.append(tk.blob('corner_top', (x, y, H + 0.024), (0.02, 0.02, 0.02), metal, c, segs=10, rings=6))
# leather straps around the lid, two each side
for x in (-0.25, 0.25):
    tk.box('strap', x - 0.02, -D / 2 - 0.004, 0.02, x + 0.02, -D / 2 + 0.003, H - 0.002, leather_d, c, bevel=0.002, segs=2)
    tk.box('strap_back', x - 0.02, D / 2 - 0.003, 0.02, x + 0.02, D / 2 + 0.004, H - 0.002, leather_d, c, bevel=0.002, segs=2)
    L.append(tk.box('strap_lid', x - 0.02, -D / 2 - 0.006, H + 0.001, x + 0.02, D / 2 + 0.006, H + 0.024, leather_d, c, bevel=0.003, segs=2))
# a carry handle on each end, a pair of brass latches on the front
for x in (-W / 2 - 0.012, W / 2 + 0.012):
    tk.arc('end_handle', (x, 0, H - 0.12), 0.07, 0, 180, 0.012, leather_d, c, plane='xz', steps=18, segs=8)
    tk.cyl('end_mount', x, 0, H - 0.05, H - 0.01, 0.01, 0.01, metal, c, segs=10)
for x in (-0.1, 0.1):
    tk.box('latch', x - 0.04, -D / 2 - 0.012, H - 0.06, x + 0.04, -D / 2 + 0.004, H - 0.01, metal, c, bevel=0.004, segs=2)
    tk.blob('latch_knob', (x, -D / 2 - 0.015, H - 0.035), (0.01, 0.008, 0.01), metal, c, segs=8, rings=6)

C.lid('lid', L, D / 2 + 0.002, H + 0.002, angle=100)
C.bay('box', -W / 2 + 0.035, W / 2 - 0.035, -D / 2 + 0.035, D / 2 - 0.035, 0.048, H - 0.01)
K.finish()
