import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('canopy_bed_chinese')
M = tk.mat
c = tk.col('item')

# A Chinese canopy bed (jiazichuang): six posts rising from a waisted bed frame to a canopy, a carved lattice frieze
# hanging all round under the canopy, low lattice railings along the back and the ends, a pair of front posts
# framing the way in; red silk curtains tied back at the front posts; inside, a mattress with a red quilt and two
# square pillows.
wood = M('wood_hongmu', '#5B2A1F', rough=0.4, paint=0.05, scale=4)
wood_lt = M('wood_hongmu_bead', '#74382A', rough=0.4, paint=0.04, scale=5)
silk = M('fabric_silk_red', '#B4232C', rough=0.6, paint=0.06, scale=8)
quilt = M('fabric_brocade_red', '#B3202A', rough=0.55, paint=0.06, scale=10)
gold = M('fabric_cord_gold', '#D8A93E', rough=0.45, paint=0.04, scale=10)
linen = M('fabric_linen_pillow', '#F3EEE2', rough=1.0, paint=0.03, scale=8)

L, D, S, TOP = 1.05, 0.75, 0.48, 2.2     # half length, half depth, mattress platform height, canopy top
parts = []
# platform: legs, waist, frame
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.loft('leg', [((sx * (L - 0.04) + sx * 0.01, sy * (D - 0.04) + sy * 0.01, 0.0), 0.036, 0.036), ((sx * (L - 0.04), sy * (D - 0.04), 0.1), 0.028, 0.028),
                                    ((sx * (L - 0.04), sy * (D - 0.04), S - 0.12), 0.036, 0.036)], wood, c, n=12, p=4))
parts.append(W.bevbox('apron', -L, -D, S - 0.14, L, D, S - 0.09, wood, bevel=0.006, segs=2))
parts.append(W.bevbox('waist', -L + 0.02, -D + 0.02, S - 0.09, L - 0.02, D - 0.02, S - 0.06, wood_lt, bevel=0.003, segs=1))
parts.append(W.bevbox('frame', -L - 0.01, -D - 0.01, S - 0.06, L + 0.01, D + 0.01, S, wood, bevel=0.008, segs=3))
# six posts: four corners and two at the front either side of the way in
posts = [(-L + 0.03, -D + 0.03), (L - 0.03, -D + 0.03), (-L + 0.03, D - 0.03), (L - 0.03, D - 0.03), (-L + 0.45, -D + 0.03), (L - 0.45, -D + 0.03)]
for x, y in posts:
    parts.append(W.bevbox('post', x - 0.028, y - 0.028, S, x + 0.028, y + 0.028, TOP - 0.06, wood, bevel=0.008, segs=2))
# canopy: a frame and a panelled roof
parts.append(W.bevbox('canopy', -L - 0.03, -D - 0.03, TOP - 0.06, L + 0.03, D + 0.03, TOP, wood, bevel=0.008, segs=2))
parts.append(W.bevbox('canopy_cap', -L - 0.05, -D - 0.05, TOP - 0.015, L + 0.05, D + 0.05, TOP + 0.01, wood_lt, bevel=0.006, segs=2))
# lattice frieze hanging under the canopy, all round
FZ = 0.3
parts += W.lattice('frieze_f', (0, -D + 0.03, TOP - 0.06 - FZ / 2), (1, 0, 0), (0, 0, 1), 2 * L - 0.06, FZ, 0.075, 0.01, wood, depth=0.02, frame=0.03)
parts += W.lattice('frieze_b', (0, D - 0.03, TOP - 0.06 - FZ / 2), (1, 0, 0), (0, 0, 1), 2 * L - 0.06, FZ, 0.075, 0.01, wood, depth=0.02, frame=0.03)
for sx in (-1, 1):
    parts += W.lattice('frieze_s', (sx * (L - 0.03), 0, TOP - 0.06 - FZ / 2), (0, 1, 0), (0, 0, 1), 2 * D - 0.06, FZ, 0.075, 0.01, wood, depth=0.02, frame=0.03)
# low railings: back and ends, and short ones either side of the way in
RH = 0.34
parts += W.lattice('rail_b', (0, D - 0.03, S + RH / 2), (1, 0, 0), (0, 0, 1), 2 * L - 0.06, RH, 0.085, 0.012, wood, depth=0.025, frame=0.03)
for sx in (-1, 1):
    parts += W.lattice('rail_s', (sx * (L - 0.03), 0, S + RH / 2), (0, 1, 0), (0, 0, 1), 2 * D - 0.06, RH, 0.085, 0.012, wood, depth=0.025, frame=0.03)
    parts += W.lattice('rail_f', (sx * (L - 0.24), -D + 0.03, S + RH / 2), (1, 0, 0), (0, 0, 1), 0.39, RH, 0.085, 0.012, wood, depth=0.025, frame=0.03)
# mattress, quilt, pillows
parts.append(tk.soft('mattress', -L + 0.05, -D + 0.05, S, L - 0.05, D - 0.05, S + 0.12, linen, c, r=0.04, puff=0.02, cuts=10))
parts.append(tk.soft('quilt', -L + 0.06, -D + 0.04, S + 0.1, L - 0.35, D - 0.06, S + 0.17, quilt, c, r=0.04, puff=0.03, cuts=12))
for y in (-0.3, 0.3):
    parts.append(tk.soft('pillow', L - 0.34, y - 0.24, S + 0.12, L - 0.08, y + 0.24, S + 0.26, quilt, c, r=0.05, puff=0.05, cuts=9))
    parts.append(W.flat('pillow_end', (L - 0.21, y, S + 0.261), (0, 1, 0), (-1, 0, 0), [('disc', 0, 0, 0.09, 0.07, gold), ('disc', 0, 0, 0.07, 0.05, quilt)], c))
# curtains: gathered at the top all along the front, tied back to each front corner post
for sx in (-1, 1):
    x0 = sx * (L - 0.06)
    for k in range(5):
        xk = x0 - sx * k * 0.06
        top = (xk, -D - 0.005, TOP - 0.07)
        tie = (sx * (L - 0.06) - sx * 0.02 * k, -D - 0.02, 1.05)
        bottom = (sx * (L - 0.04) - sx * 0.05 * k, -D - 0.02, S + 0.04)
        parts.append(tk.tube_path('curtain', tk.densify([top, ((top[0] + tie[0]) / 2, -D - 0.03, (top[2] + tie[2]) / 2), tie, bottom], 3), [0.035, 0.04, 0.03, 0.022, 0.03, 0.045, 0.05, 0.055, 0.06, 0.06], silk, c, segs=10))
    parts.append(tk.arc('tie', (sx * (L - 0.1), -D - 0.03, 1.05), 0.08, 0, 360, 0.008, gold, c, plane='xy', steps=16, segs=6))
    parts += W.tassel('tie_tassel', (sx * (L - 0.1), -D - 0.1, 1.04), 0.08, gold, gold, n=12, r=0.01)

K.mark('lie_head', (L - 0.3, 0.0, S + 0.12))
K.mark('lie_foot', (-L + 0.25, 0.0, S + 0.12))
tk.join(parts, 'canopy_bed_chinese')
K.finish()
