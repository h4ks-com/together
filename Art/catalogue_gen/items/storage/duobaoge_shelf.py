import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('duobaoge_shelf')
M = tk.mat
c = tk.col('item')
random.seed(21)

# A duobaoge curio shelf in rosewood: a tall open case whose inside is divided by boards into staggered
# compartments of different sizes, some with cusped openwork arches, a closed two-door cupboard at the foot with
# brass hardware; a carved openwork cresting along the top. On the shelves: a blue-and-white vase, a celadon bowl
# on a stand, a jade bi disc on a stand, a small bronze tripod, a famille-rose plate on a stand, a stack of
# string-bound books, a scholar's rock, a little gourd, a teapot, and a carved jade horse.
wood = M('wood_rosewood', '#4E2518', rough=0.4, paint=0.05, scale=4)
wood_dk = M('wood_rosewood_dark', '#2E140D', rough=0.45, paint=0.05, scale=4)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
bw = M('ceramic_blue_white', '#F2F2EE', rough=0.2, paint=0.03, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
celadon = M('ceramic_celadon', '#A9C4A6', rough=0.2, paint=0.03, scale=5)
jade = M('ceramic_jade', '#7FB59A', rough=0.25, paint=0.04, scale=5)
jade_w = M('ceramic_jade_white', '#DCE3CF', rough=0.25, paint=0.04, scale=5)
bronze = M('metal_bronze_patina', '#7A5A2E', rough=0.45, paint=0.08, scale=5)
rose_p = M('ceramic_famille_rose', '#F4EDE4', rough=0.2, paint=0.03, scale=5)
pink = M('paint_famille_pink', '#D86D86', rough=0.4, paint=0.02)
green = M('paint_famille_green', '#5E9B66', rough=0.4, paint=0.02)
book = M('fabric_book_indigo', '#2D3B5E', rough=0.8, paint=0.04)
paper = M('fabric_rice_paper', '#F1E9D6', rough=0.9, paint=0.04)
rock = M('ceramic_scholar_rock', '#5C5E63', rough=0.8, paint=0.08, scale=6)
gourd = M('wood_gourd', '#C79A4E', rough=0.5, paint=0.05, scale=4)
clay = M('ceramic_yixing_clay', '#7A3B2A', rough=0.55, paint=0.05, scale=6)

Wd, D, H = 1.0, 0.36, 1.8
T = 0.025
parts = []
# carcass
for x in (-Wd / 2, Wd / 2 - T):
    parts.append(W.bevbox('side', x, -D / 2, 0.0, x + T, D / 2, H, wood, bevel=0.004, segs=1))
parts.append(W.bevbox('top', -Wd / 2, -D / 2, H - T, Wd / 2, D / 2, H, wood, bevel=0.004, segs=1))
parts.append(W.bevbox('back', -Wd / 2 + T, D / 2 - 0.012, 0.05, Wd / 2 - T, D / 2, H - T, wood_dk, bevel=0.0, segs=1))
parts.append(W.bevbox('plinth', -Wd / 2, -D / 2, 0.0, Wd / 2, D / 2, 0.05, wood, bevel=0.004, segs=1))
# cupboard at the foot
CZ = 0.45
parts.append(W.bevbox('cup_top', -Wd / 2 + T, -D / 2, CZ - T, Wd / 2 - T, D / 2, CZ, wood, bevel=0.003, segs=1))
parts.append(W.bevbox('cup_mid', -0.0125, -D / 2 + 0.01, 0.05, 0.0125, D / 2, CZ - T, wood, bevel=0.002, segs=1))
for s in (-1, 1):
    x0, x1 = (-Wd / 2 + T, -0.0125) if s < 0 else (0.0125, Wd / 2 - T)
    dr = [W.bevbox('door', x0 + 0.002, -D / 2, 0.055, x1 - 0.002, -D / 2 + 0.018, CZ - T - 0.003, wood, bevel=0.003, segs=1)]
    dr += [W.bevbox('door_panel', x0 + 0.04, -D / 2 - 0.004, 0.1, x1 - 0.04, -D / 2 + 0.001, CZ - T - 0.05, wood_dk, bevel=0.003, segs=2)]
    hx = x1 - 0.03 if s < 0 else x0 + 0.03
    dr.append(W.flat('plate', (hx, -D / 2 - 0.0005, 0.26), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.025, 0.04, brass)], c))
    dr.append(tk.arc('pull', (hx, -D / 2 - 0.006, 0.255), 0.014, 180, 360, 0.002, brass, c, plane='xz', steps=10, segs=5))
    K.part('door_%s' % ('left' if s < 0 else 'right'), dr, kind='door', hinge=(x0 if s < 0 else x1, -D / 2, 0.0), angle=100)
    K.inside('cupboard_%s' % ('left' if s < 0 else 'right'), (x0 + 0.02, -D / 2 + 0.03, 0.06), (x1 - 0.02, D / 2 - 0.02, CZ - T - 0.01), part='door_%s' % ('left' if s < 0 else 'right'))
# staggered compartments above: boards (x0, x1, z) and uprights (x, z0, z1)
X0, X1 = -Wd / 2 + T, Wd / 2 - T
boards = [(X0, -0.1, 0.78), (-0.1, X1, 0.7), (X0, 0.15, 1.15), (0.15, X1, 1.05), (X0, -0.2, 1.45), (-0.2, X1, 1.4)]
ups = [(-0.1, CZ, 0.78), (-0.1, 0.7, 0.78), (0.15, 0.7, 1.15), (-0.2, 1.15, 1.45), (0.25, 1.4, H - T), (0.15, 1.05, 1.15)]
for x0, x1, z in boards:
    parts.append(W.bevbox('board', x0, -D / 2 + 0.01, z - 0.02, x1, D / 2 - 0.012, z, wood, bevel=0.002, segs=1))
for x, z0, z1 in ups:
    parts.append(W.bevbox('upright', x - 0.0125, -D / 2 + 0.01, z0, x + 0.0125, D / 2 - 0.012, z1, wood, bevel=0.002, segs=1))
# cusped arch fronts on three compartments
for (x0, x1, zt) in ((X0, -0.2, H - T), (0.15, X1, 1.4 - 0.02), (-0.1, X1, 1.05 - 0.02)):
    cx = (x0 + x1) / 2
    w = x1 - x0
    sp = [W.bevbox('spandrel', x0, -D / 2 + 0.005, zt - 0.05, x1, -D / 2 + 0.02, zt, wood, bevel=0.002, segs=1)]
    for k in range(3):
        u = (k + 0.5) / 3
        sp.append(tk.blob('cusp', (x0 + u * w, -D / 2 + 0.012, zt - 0.05), (w / 7, 0.008, 0.016), wood, c, segs=10, rings=5))
    parts += sp
# carved cresting along the top
parts.append(W.bevbox('cresting_bar', -Wd / 2, -D / 2 + 0.01, H, Wd / 2, -D / 2 + 0.03, H + 0.012, wood, bevel=0.002, segs=1))
for k in range(9):
    x = -Wd / 2 + 0.06 + k * (Wd - 0.12) / 8
    parts.append(tk.arc('cresting', (x, -D / 2 + 0.02, H + 0.012), 0.045, 0, 180, 0.007, wood, c, plane='xz', steps=12, segs=5))
    parts.append(tk.blob('cresting_bud', (x, -D / 2 + 0.02, H + 0.062), (0.012, 0.008, 0.012), wood, c, segs=8, rings=5))
# the treasures
def stand(x, y, z, r=0.05):
    return tk.lathe('stand', [(0.0, 0.0), (r, 0.0), (r + 0.004, 0.006), (r - 0.006, 0.016), (0.0, 0.016)], (x, y, z), wood_dk, c, segs=24, resample=2)
# blue-and-white vase (left middle, tall compartment)
vx, vz = -0.3, 0.78
vp = [(0.0, 0.0), (0.04, 0.0), (0.075, 0.06), (0.07, 0.15), (0.03, 0.23), (0.025, 0.27), (0.035, 0.29), (0.0, 0.29)]
parts.append(stand(vx, 0.0, vz, 0.05))
parts.append(tk.lathe('vase', vp, (vx, 0.0, vz + 0.016), bw, c, segs=28, resample=4))
vr = W.radius_fn([(r, z + vz + 0.016) for r, z in vp])
for k in range(6):
    parts.append(W.on_turned('vase_flower', vr, (vx, 0.0, 0), -math.pi / 2 + (k - 2.5) * 0.5, vz + 0.016 + 0.1, W.flower_flat(0, 0, 0.018, cobalt, cobalt, n=6) + [('disc', 0.02, 0.02, 0.012, 0.004, cobalt)]))
# celadon bowl on stand
parts.append(stand(0.3, 0.0, 0.7, 0.06))
parts.append(tk.lathe('bowl', [(0.0, 0.0), (0.03, 0.0), (0.07, 0.04), (0.08, 0.06), (0.074, 0.06), (0.0, 0.01)], (0.3, 0.0, 0.716), celadon, c, segs=28, resample=3))
# jade bi disc on a stand, upright
parts.append(W.bevbox('bi_stand', 0.02, -0.03, 1.15, 0.12, 0.03, 1.17, wood_dk, bevel=0.003, segs=1))
parts.append(tk.lathe('bi', [(0.025, -0.006), (0.075, -0.006), (0.075, 0.006), (0.025, 0.006)], (0.07, 0.0, 1.25), jade, c, segs=36, axis='y', resample=0, closed=True))
for k in range(16):
    a = 2 * math.pi * k / 16
    parts.append(tk.blob('bi_dot', (0.07 + math.cos(a) * 0.05, -0.0065, 1.25 + math.sin(a) * 0.05), (0.004, 0.001, 0.004), jade_w, c, segs=6, rings=3))
# bronze tripod
tx, tz = -0.3, 1.15
parts.append(tk.lathe('tripod', [(0.0, 0.03), (0.035, 0.03), (0.045, 0.06), (0.04, 0.085), (0.042, 0.09), (0.0, 0.09)], (tx, 0.0, tz), bronze, c, segs=24, resample=3))
for k in range(3):
    a = 2 * math.pi * k / 3
    parts.append(tk.rod('tripod_leg', (tx + math.cos(a) * 0.03, math.sin(a) * 0.03, tz + 0.04), (tx + math.cos(a) * 0.035, math.sin(a) * 0.035, tz), 0.006, bronze, c, segs=6))
# famille-rose plate on stand, upright
parts.append(W.bevbox('plate_stand', 0.29, -0.02, 1.05, 0.39, 0.04, 1.065, wood_dk, bevel=0.002, segs=1))
parts.append(tk.lathe('plate', [(0.0, -0.002), (0.12, -0.002), (0.12, 0.004), (0.0, 0.004)], (0.34, 0.02, 1.18), rose_p, c, segs=36, axis='y', resample=0))
psh = [('ring', 0, 0, 0.105, 0.01, pink)] + W.flower_flat(0, 0.0, 0.04, pink, M('paint_famille_yellow', '#E9C45A'), n=7) + [('disc', 0.05, -0.04, 0.025, 0.008, green), ('disc', -0.05, -0.045, 0.025, 0.008, green)]
pf = W.flat('plate_paint', (0.34, 0.02 - 0.0022, 1.18), (1, 0, 0), (0, 0, 1), psh, c)
parts.append(pf)
# stack of books and a scholar's rock
for k in range(4):
    parts.append(W.bevbox('book', -0.44 + 0.004 * k, -0.11, 1.45 + k * 0.022, -0.24 - 0.003 * k, 0.05, 1.45 + (k + 1) * 0.022 - 0.002, book, bevel=0.002, segs=1))
    parts.append(W.flat('pages', (-0.34, -0.1102, 1.45 + k * 0.022 + 0.01), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.19, 0.016, paper)], c))
rk = [(0.0, 0.0), (0.05, 0.0), (0.06, 0.04), (0.035, 0.08), (0.05, 0.12), (0.03, 0.16), (0.0, 0.17)]
parts.append(stand(0.0, 0.0, 1.4, 0.06))
parts.append(tk.lathe('rock', rk, (0.0, 0.0, 1.416), rock, c, segs=9, resample=2))
for k in range(4):
    parts.append(tk.blob('rock_hole', (0.0 + 0.02 * math.cos(k * 1.7), -0.03 - 0.01 * (k % 2), 1.45 + k * 0.03), (0.01, 0.01, 0.008), M('ceramic_rock_hole', '#2B2C30', rough=0.9), c, segs=6, rings=4))
# gourd, teapot, jade horse
parts.append(tk.lathe('gourd', [(0.0, 0.0), (0.03, 0.0), (0.045, 0.035), (0.03, 0.07), (0.018, 0.08), (0.028, 0.1), (0.02, 0.125), (0.004, 0.13), (0.003, 0.15), (0.0, 0.15)], (0.32, 0.0, 1.4), gourd, c, segs=20, resample=3))
parts.append(tk.lathe('teapot', [(0.0, 0.0), (0.035, 0.0), (0.045, 0.02), (0.042, 0.045), (0.025, 0.055), (0.0, 0.058)], (-0.4, -0.02, 0.45), clay, c, segs=24, resample=3))
parts.append(K.sweep('spout', [(-0.4, -0.06, 0.47), (-0.4, -0.085, 0.49), (-0.4, -0.092, 0.505)], [0.009, 0.006, 0.005], [0.009, 0.006, 0.005], clay, c, n=10, resample=3))
hz = 0.78
parts.append(tk.blob('horse_body', (0.15, 0.0, hz + 0.05), (0.05, 0.025, 0.022), jade, c, segs=12, rings=8))
parts.append(tk.blob('horse_neck', (0.2, 0.0, hz + 0.08), (0.016, 0.014, 0.03), jade, c, segs=10, rings=6))
parts.append(tk.blob('horse_head', (0.215, 0.0, hz + 0.105), (0.022, 0.01, 0.01), jade, c, segs=10, rings=6))
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.rod('horse_leg', (0.15 + sx * 0.035, sy * 0.012, hz + 0.04), (0.15 + sx * 0.04, sy * 0.012, hz), 0.006, jade, c, segs=6))
tk.join(parts, 'duobaoge_shelf')
K.finish()
