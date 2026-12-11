import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('rushnyk')
M = tk.mat
c = tk.col('item')

# A rushnyk hung on the wall: a long white linen towel, looped over a carved wooden peg rail, both ends hanging
# down; each end embroidered in red (and a little black) cross-stitch with a deep band: the tree of life with
# birds facing it, rhombs ('fields'), a border of eight-pointed stars; finished with a strip of bobbin lace and
# a fringe. Flat against the wall, facing out (-y).
linen = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)
red = M('fabric_cross_stitch_red', '#B8202A', rough=0.8, paint=0.03)
black = M('fabric_cross_stitch_black', '#1E1A18', rough=0.8, paint=0.03)
lace = M('fabric_lace_white', '#F6F2EA', rough=0.85, paint=0.04)
wood = M('wood_peg_rail', '#8A5A34', rough=0.5, paint=0.05, scale=4)

TW = 0.36
HZ = 1.3
F = ((1, 0, 0), (0, 0, 1))
parts = [W.bevbox('rail', -0.4, -0.04, HZ - 0.03, 0.4, 0.0, HZ + 0.03, wood, bevel=0.006, segs=2)]
for k in range(9):
    x = -0.38 + k * 0.095
    parts.append(W.slab('rail_carve', [(-0.02, 0.0), (0.02, 0.0), (0.0, -0.035)], (x, -0.03, HZ - 0.03), (1, 0, 0), (0, 0, 1), 0.01, wood, bev=0.002))
# the towel goes over the rail: a loop at the top, two ends hanging, the left longer than the right
for s, drop in ((-1, 1.0), (1, 0.82)):
    cx = s * 0.2
    top = HZ + 0.035
    parts.append(W.bevbox('towel', cx - TW / 2, -0.046, top - drop, cx + TW / 2, -0.042, top, linen, bevel=0.0008, segs=1))
    bz = top - drop
    sh = []
    # star border
    for k in range(9):
        x = -TW / 2 + 0.02 + k * (TW - 0.04) / 8
        for a in range(8):
            ang = math.pi * a / 4
            sh.append(('disc', x + math.cos(ang) * 0.006, 0.23 + math.sin(ang) * 0.006, 0.004, 0.0015, red))
    sh += [('rect', 0, 0.21, TW - 0.02, 0.004, red), ('rect', 0, 0.25, TW - 0.02, 0.004, red)]
    # tree of life
    sh.append(('rect', 0, 0.12, 0.006, 0.16, red))
    for j in range(4):
        z = 0.06 + j * 0.035
        w = 0.06 - j * 0.01
        sh += [('disc', -w / 2, z + 0.01, w / 2, 0.008, red), ('disc', w / 2, z + 0.01, w / 2, 0.008, red)]
    sh += W.flower_flat(0, 0.2, 0.014, red, black, n=6)
    # birds facing the tree
    for sx in (-1, 1):
        bx = sx * 0.1
        sh += [('disc', bx, 0.1, 0.03, 0.017, red), ('disc', bx - sx * 0.028, 0.12, 0.012, 0.012, red), ('disc', bx + sx * 0.035, 0.115, 0.02, 0.008, red), ('disc', bx - sx * 0.032, 0.123, 0.003, 0.003, linen)]
        sh += [('disc', bx + sx * 0.13 - sx * 0.0, 0.06, 0.016, 0.016, red), ('disc', bx + sx * 0.13, 0.06, 0.009, 0.009, linen), ('disc', bx + sx * 0.13, 0.06, 0.004, 0.004, black)]
    sh += [('rect', 0, 0.03, TW - 0.02, 0.006, black), ('rect', 0, 0.018, TW - 0.02, 0.003, red)]
    parts.append(W.flat('embroidery', (cx, -0.0462, bz), F[0], F[1], sh, c, step=0.0002))
    # lace and fringe
    for k in range(18):
        x = cx - TW / 2 + 0.01 + k * (TW - 0.02) / 17
        parts.append(tk.arc('lace', (x, -0.044, bz - 0.012), 0.012, 180, 360, 0.0018, lace, c, plane='xz', steps=8, segs=3))
        parts.append(tk.rod('fringe', (x, -0.044, bz - 0.024), (x, -0.044, bz - 0.07), 0.0015, linen, c, segs=3))
# the loop over the rail
parts.append(tk.lathe('towel_loop', [(0.035, -TW / 2 - 0.2), (0.037, -TW / 2 - 0.2), (0.037, TW / 2 + 0.2), (0.035, TW / 2 + 0.2)], (0.0, -0.02, HZ), linen, c, segs=20, axis='x', resample=0, closed=True))
tk.join(parts, 'rushnyk')
K.finish()
