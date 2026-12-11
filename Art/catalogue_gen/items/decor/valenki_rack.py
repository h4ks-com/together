import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('valenki_rack')
M = tk.mat
c = tk.col('item')
random.seed(109)

# By the door: a pine peg rack on the wall with an ushanka (grey rabbit fur, flaps tied up on top) hanging
# from one peg and a long knitted scarf from another; below on the floor a pair of grey felt valenki with
# rubber galoshes on, and a small birch-twig broom for brushing the snow off. The rack's back is to the wall.
pine = M('wood_pine_old', '#B98A56', rough=0.6, paint=0.08, scale=4)
felt = M('fabric_valenki_felt', '#8C8880', rough=0.95, paint=0.08, scale=8)
rubber = M('plastic_galosh_black', '#1E1E1E', rough=0.35, paint=0.04, scale=5)
lining = M('fabric_galosh_red', '#9E1E22', rough=0.8, paint=0.03)
fur = M('fabric_rabbit_fur_grey', '#9A948C', rough=0.95, paint=0.1, scale=10)
fur_dk = M('fabric_ushanka_crown', '#3A3A3E', rough=0.9, paint=0.05, scale=6)
tie = M('fabric_cord_black', '#1E1E1E', rough=0.8, paint=0.03)
scarf = M('fabric_knit_red', '#A82A2A', rough=0.95, paint=0.06, scale=10)
scarf2 = M('fabric_knit_white', '#EDE6D8', rough=0.95, paint=0.06, scale=10)
twig = M('wood_birch_twig', '#7A5A3A', rough=0.8, paint=0.06)
band = M('fabric_cord_natural', '#D8C9A6', rough=0.8, paint=0.04)

RZ = 1.55
parts = [W.bevbox('rack', -0.3, -0.025, RZ - 0.05, 0.3, 0.0, RZ + 0.05, pine, bevel=0.006, segs=2)]
pegs = [-0.2, -0.05, 0.1, 0.22]
for x in pegs:
    parts.append(tk.lathe('peg', [(0.0, 0.0), (0.012, 0.0), (0.01, 0.06), (0.016, 0.075), (0.0, 0.08)], (x, -0.025, RZ), pine, c, segs=10, axis='y', resample=2))
    tk.rot(parts[-1], rz=180, pivot=(x, -0.025, RZ))
    tk.rot(parts[-1], rx=-15, pivot=(x, -0.025, RZ))
# ushanka on peg 2
ux, uy, uz = pegs[1], -0.12, RZ - 0.06
us = [tk.blob('ushanka_crown', (ux, uy, uz), (0.1, 0.1, 0.07), fur_dk, c, segs=16, rings=10)]
us.append(tk.lathe('ushanka_band', [(0.095, -0.04), (0.115, -0.04), (0.12, 0.0), (0.11, 0.03), (0.095, 0.03)], (ux, uy, uz), fur, c, segs=24, resample=2, closed=True))
for s in (-1, 1):
    us.append(tk.blob('ear_flap', (ux + s * 0.08, uy, uz + 0.06), (0.04, 0.07, 0.025), fur, c, segs=12, rings=8))
us.append(tk.rod('flap_tie', (ux - 0.06, uy, uz + 0.08), (ux + 0.06, uy, uz + 0.08), 0.0025, tie, c, segs=4))
K.piece('ushanka', us)
# scarf over peg 4: two hanging ends with stripes
sx = pegs[3]
for s, drop in ((-1, 0.6), (1, 0.75)):
    pts = [(sx + s * 0.03, -0.09, RZ - 0.01), (sx + s * 0.05, -0.08, RZ - 0.2), (sx + s * 0.055, -0.07, RZ - drop)]
    parts.append(K.sweep('scarf', tk.densify(pts, 3), [0.07] * 7, [0.008] * 7, scarf, c, n=4, resample=1))
    for j in range(3):
        z = RZ - drop + 0.03 + j * 0.05
        parts.append(W.bevbox('scarf_stripe', sx + s * 0.055 - 0.035, -0.08, z, sx + s * 0.055 + 0.035, -0.068, z + 0.02, scarf2, bevel=0.003, segs=1))
parts.append(K.sweep('scarf_top', [(sx - 0.03, -0.09, RZ - 0.01), (sx, -0.1, RZ + 0.015), (sx + 0.03, -0.09, RZ - 0.01)], [0.07] * 3, [0.008] * 3, scarf, c, n=4, resample=3))
# valenki on the floor
def valenok(x, y, ang):
    out = []
    # leg (shaft) and foot of felt
    out.append(tk.lathe('shaft', [(0.0, 0.08), (0.055, 0.08), (0.058, 0.2), (0.06, 0.4), (0.062, 0.45), (0.0, 0.45)], (x, y, 0), felt, c, segs=18, resample=2))
    out.append(K.sweep('foot', [(x, y + 0.03, 0.06), (x, y - 0.06, 0.05), (x, y - 0.15, 0.04), (x, y - 0.2, 0.035)], [0.11, 0.1, 0.09, 0.05], [0.1, 0.085, 0.07, 0.04], felt, c, n=14, resample=3))
    out.append(K.sweep('galosh', [(x, y + 0.05, 0.03), (x, y - 0.06, 0.028), (x, y - 0.15, 0.024), (x, y - 0.215, 0.02)], [0.12, 0.112, 0.1, 0.055], [0.06, 0.056, 0.048, 0.03], rubber, c, n=14, resample=3))
    out.append(W.flat('galosh_lining', (x, y - 0.0, 0.0612), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.055, 0.004, lining)], c))
    for o in out:
        tk.rot(o, rz=ang, pivot=(x, y, 0))
    return out
parts += valenok(-0.12, -0.18, 6) + valenok(0.02, -0.2, -4)
# twig broom leaning against the wall
bx = 0.22
for k in range(30):
    a = random.uniform(-0.5, 0.5)
    parts.append(tk.rod('twig', (bx + 0.005 * a, -0.06, 0.42), (bx + a * 0.08, -0.12 - random.uniform(0, 0.04), 0.0), 0.0025, twig, c, segs=3))
parts.append(tk.lathe('broom_band', [(0.0, 0.0), (0.022, 0.0), (0.022, 0.03), (0.0, 0.03)], (bx, -0.07, 0.3), band, c, segs=12, resample=0))
tk.join(parts, 'valenki_rack')
K.finish()
