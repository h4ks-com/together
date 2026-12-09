import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('filing_cabinet')
M = tk.mat
c = tk.col('item')

pastel = M('paint_pastel_peach', '#F8C9A8', paint=0.03)
pastel_d = M('paint_pastel_peach_dark', '#EDB48C', paint=0.03)
metal = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
paper = M('paper_label', '#FFFDF6', paint=0.02)
ink = M('ink_8', '#EE5577', paint=0.03)

W, D, H = 0.45, 0.5, 0.7
LEG = 0.05
B = LEG
# carcass: rounded top, sides, back, feet
tk.box('top', -W / 2 - 0.006, -D / 2 - 0.006, H - 0.024, W / 2 + 0.006, D / 2 + 0.006, H, pastel, c, bevel=0.012, segs=4)
tk.box('side_L', -W / 2, -D / 2, B, -W / 2 + 0.02, D / 2, H - 0.024, pastel, c, bevel=0.008, segs=3)
tk.box('side_R', W / 2 - 0.02, -D / 2, B, W / 2, D / 2, H - 0.024, pastel, c, bevel=0.008, segs=3)
tk.box('back', -W / 2 + 0.02, D / 2 - 0.012, B, W / 2 - 0.02, D / 2, H - 0.024, pastel_d, c, bevel=0.003, segs=2)
tk.box('bottom', -W / 2 + 0.02, -D / 2, B, W / 2 - 0.02, D / 2 - 0.012, B + 0.02, pastel, c, bevel=0.006, segs=2)
for x in (-W / 2 + 0.03, W / 2 - 0.03):
    for y in (-D / 2 + 0.03, D / 2 - 0.03):
        tk.lathe('foot', [(0.0, 0.0), (0.016, 0.0), (0.018, 0.008), (0.012, 0.018), (0.0, 0.018)], (x, y, 0), pastel_d, c, segs=14)

# four drawers, each a front panel with a label card and a brass pull
n = 4
top = H - 0.024 - 0.012
inner = top - (B + 0.02)
dh = inner / n
fy = -D / 2 - 0.006
for k in range(n):
    z0 = B + 0.02 + dh * k + 0.006
    z1 = B + 0.02 + dh * (k + 1) - 0.006
    q = []
    # a paper label holder in the top of the drawer
    q.append(tk.box('label_%d' % k, -0.1, fy - 0.014, z1 - 0.07, 0.1, fy - 0.008, z1 - 0.025, paper, c, bevel=0.002, segs=2))
    q.append(tk.box('label_ink_%d' % k, -0.07, fy - 0.016, z1 - 0.055, 0.07, fy - 0.014, z1 - 0.045, ink, c, bevel=0.001, segs=1))
    # brass pull, a bar on posts
    pz = (z0 + z1) / 2 - 0.02
    q.append(tk.rod('pull_%d' % k, (-0.07, fy - 0.035, pz), (0.07, fy - 0.035, pz), 0.006, metal, c, segs=8))
    q.append(tk.rod('post_L_%d' % k, (-0.07, fy - 0.012, pz), (-0.07, fy - 0.035, pz), 0.004, metal, c, segs=6))
    q.append(tk.rod('post_R_%d' % k, (0.07, fy - 0.012, pz), (0.07, fy - 0.035, pz), 0.004, metal, c, segs=6))
    C.drawer('drawer_%d' % (k + 1), -W / 2 + 0.03, W / 2 - 0.03, z0, z1, fy + 0.012, D - 0.04, pastel, pastel_d, c, t=0.022, extra=q, bev=0.01, out=0.8)

K.finish()
