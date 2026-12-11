import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('luohan_bed')
M = tk.mat
c = tk.col('item')

# A luohan bed: a wide daybed for sitting and lounging, with solid railings on three sides (the back higher, the
# ends stepping down), each a panel framed in rosewood with a lattice of interlocking squares; a waisted seat frame
# on short cabriole legs with hoof feet; a hard mat seat with a red silk cushion, two round bolsters with gold end
# caps, and a little kang table in the middle with a teacup on it.
wood = M('wood_hongmu', '#5B2A1F', rough=0.4, paint=0.05, scale=4)
wood_lt = M('wood_hongmu_bead', '#74382A', rough=0.4, paint=0.04, scale=5)
silk = M('fabric_brocade_red', '#B3202A', rough=0.55, paint=0.06, scale=10)
gold = M('fabric_cord_gold', '#D8A93E', rough=0.45, paint=0.04, scale=10)
mat_ = M('wood_cane_mat', '#D7B97C', rough=0.6, paint=0.04, scale=12)
cup = M('ceramic_celadon_cup', '#C9DCC4', rough=0.25, paint=0.03, scale=6)

L, D, S = 1.05, 0.5, 0.46       # half length, half depth, seat height
parts = []
# legs and the waisted seat frame
for sx in (-1, 1):
    for sy in (-1, 1):
        cx, cy = sx * (L - 0.05), sy * (D - 0.05)
        parts.append(tk.loft('leg', [((cx + sx * 0.01, cy + sy * 0.01, 0.0), 0.034, 0.034), ((cx + sx * 0.012, cy + sy * 0.012, 0.03), 0.028, 0.028),
                                    ((cx, cy, 0.12), 0.024, 0.024), ((cx + sx * 0.015, cy + sy * 0.015, 0.28), 0.032, 0.032), ((cx, cy, S - 0.1), 0.034, 0.034)], wood, c, n=14, p=4.0))
parts.append(W.bevbox('apron', -L, -D, S - 0.12, L, D, S - 0.08, wood, bevel=0.006, segs=2))
parts.append(W.bevbox('waist', -L + 0.02, -D + 0.02, S - 0.08, L - 0.02, D - 0.02, S - 0.05, wood_lt, bevel=0.003, segs=1))
parts.append(W.bevbox('seat_frame', -L - 0.01, -D - 0.01, S - 0.05, L + 0.01, D + 0.01, S, wood, bevel=0.008, segs=3))
parts.append(W.bevbox('seat_mat', -L + 0.05, -D + 0.05, S - 0.004, L - 0.05, D - 0.05, S + 0.002, mat_, bevel=0.002, segs=1))
for sy in (-1,):
    pts = [(t * (L - 0.1), -0.02 - 0.05 * (1 - abs(t) ** 1.8) - 0.012 * math.cos(t * math.pi * 5) * (1 - abs(t))) for t in [-1 + 2 * i / 40 for i in range(41)]]
    parts.append(W.slab('kunmen', [(-(L - 0.1), 0)] + pts + [(L - 0.1, 0)], (0, -D + 0.004, S - 0.12), (1, 0, 0), (0, 0, 1), 0.016, wood, bev=0.002))

# railings: back (taller), and the two ends; each a framed lattice panel
RB, RE = 0.42, 0.3
parts += W.lattice('rail_back', (0, D - 0.02, S + RB / 2), (1, 0, 0), (0, 0, 1), 2 * L, RB, 0.09, 0.012, wood, depth=0.03, frame=0.04)
for sx in (-1, 1):
    parts += W.lattice('rail_end', (sx * (L - 0.02), 0.0, S + RE / 2), (0, 1, 0), (0, 0, 1), 2 * D, RE, 0.09, 0.012, wood, depth=0.03, frame=0.04)
    # the end rail steps down at the front in a scroll
    parts.append(tk.arc('end_scroll', (sx * (L - 0.02), -D + 0.04, S + RE - 0.04), 0.04, 90, 300, 0.012, wood_lt, c, plane='yz', steps=12, segs=8))
# the back rail's top: a moulded cap
parts.append(W.bevbox('back_cap', -L - 0.01, D - 0.045, S + RB, L + 0.01, D + 0.005, S + RB + 0.025, wood_lt, bevel=0.008, segs=2))
for sx in (-1, 1):
    parts.append(W.bevbox('end_cap', sx * (L - 0.02) - 0.025, -D - 0.005, S + RE, sx * (L - 0.02) + 0.025, D, S + RE + 0.022, wood_lt, bevel=0.008, segs=2))

# cushion and bolsters
parts.append(tk.soft('cushion', -L + 0.06, -D + 0.06, S, L - 0.06, D - 0.08, S + 0.07, silk, c, r=0.03, puff=0.02, cuts=12))
for sx in (-1, 1):
    x = sx * (L - 0.2)
    parts.append(tk.lathe('bolster', [(0.0, 0.0), (0.09, 0.0), (0.1, 0.02), (0.1, 0.36), (0.09, 0.38), (0.0, 0.38)], (x, -D + 0.08, S + 0.17), silk, c, segs=24, axis='y', resample=3))
    for y in (-D + 0.08, -D + 0.46):
        parts.append(W.flat('bolster_end', (x, y - 0.001 if y < 0 else y + 0.001, S + 0.17), (1, 0, 0) if y < 0 else (-1, 0, 0), (0, 0, 1),
                            [('disc', 0, 0, 0.085, 0.085, gold), ('disc', 0, 0, 0.06, 0.06, silk), ('disc', 0, 0, 0.03, 0.03, gold)], c))
# kang table
KT = S + 0.07
parts.append(W.bevbox('kang_top', -0.3, -0.22, KT + 0.24, 0.3, 0.22, KT + 0.27, wood, bevel=0.006, segs=2))
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.loft('kang_leg', [((sx * 0.26 + sx * 0.012, sy * 0.18 + sy * 0.012, KT), 0.02, 0.02), ((sx * 0.26 + sx * 0.012, sy * 0.18 + sy * 0.012, KT + 0.02), 0.016, 0.016),
                                          ((sx * 0.26, sy * 0.18, KT + 0.12), 0.015, 0.015), ((sx * 0.26 + sx * 0.008, sy * 0.18 + sy * 0.008, KT + 0.24), 0.02, 0.02)], wood, c, n=10, p=4))
parts.append(W.bevbox('kang_apron', -0.28, -0.2, KT + 0.2, 0.28, 0.2, KT + 0.24, wood_lt, bevel=0.003, segs=1))
parts.append(tk.lathe('cup', [(0.0, 0.0), (0.018, 0.0), (0.02, 0.004), (0.03, 0.03), (0.032, 0.045), (0.029, 0.045), (0.0, 0.008)], (0.1, 0.0, KT + 0.27), cup, c, segs=20, resample=3))

K.mark('seat', (0.55, -0.15, S + 0.07))
K.mark('lie_head', (-L + 0.3, -0.1, S + 0.07))
K.mark('lie_foot', (L - 0.2, -0.1, S + 0.07))
tk.join(parts, 'luohan_bed')
K.finish()
