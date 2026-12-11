import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('cristaleira')
M = tk.mat
c = tk.col('item')

# A cristaleira, grandma's glass-fronted cabinet: a tall 1950s piece in dark imbuia with a moulded cornice and
# turned feet, two glazed doors above (bevelled glass, slim muntins making small panes) with mirrored back and
# glass shelves holding the good crockery: a gold-rimmed porcelain tea service, a stack of plates on edge, cut-
# glass goblets and a fruit bowl; below, two solid panelled doors and a drawer, with brass key escutcheons.
wood = M('wood_imbuia', '#4A2E1E', rough=0.35, paint=0.06, scale=4)
wood_dk = M('wood_imbuia_dark', '#2E1A10', rough=0.4, paint=0.05, scale=4)
glass = M('glass_cabinet', '#CFE0DC', rough=0.05, paint=0.02, scale=5)
mirror = M('metal_mirror_back', '#9AA6A8', rough=0.1, paint=0.03, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
por = M('ceramic_porcelain_white', '#F4F2EC', rough=0.15, paint=0.03, scale=5)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
crys = M('glass_crystal', '#E3EEF0', rough=0.03, paint=0.02, scale=5)
flower = M('paint_porcelain_rose', '#D86D86', rough=0.4, paint=0.02)

Wd, D, H = 1.0, 0.42, 1.8
T = 0.022
parts = []
for x in (-Wd / 2, Wd / 2 - T):
    parts.append(W.bevbox('side', x, -D / 2, 0.08, x + T, D / 2, H - 0.06, wood, bevel=0.003, segs=1))
parts.append(W.bevbox('back', -Wd / 2 + T, D / 2 - 0.01, 0.08, Wd / 2 - T, D / 2, H - 0.06, wood_dk, bevel=0.0, segs=1))
parts.append(W.bevbox('mirror', -Wd / 2 + T, D / 2 - 0.012, 0.9, Wd / 2 - T, D / 2 - 0.01, H - 0.08, mirror, bevel=0.0, segs=1))
parts.append(W.bevbox('bottom', -Wd / 2, -D / 2, 0.08, Wd / 2, D / 2, 0.1, wood, bevel=0.003, segs=1))
parts.append(W.bevbox('waist', -Wd / 2 - 0.01, -D / 2 - 0.01, 0.86, Wd / 2 + 0.01, D / 2, 0.9, wood, bevel=0.005, segs=2))
# cornice
for k, (inset, z0, z1) in enumerate(((0.0, H - 0.06, H - 0.04), (-0.015, H - 0.04, H - 0.02), (-0.03, H - 0.02, H))):
    parts.append(W.bevbox('cornice', -Wd / 2 + inset, -D / 2 + inset, z0, Wd / 2 - inset, D / 2, z1, wood, bevel=0.005, segs=2))
# turned feet
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.lathe('foot', [(0.0, 0.0), (0.02, 0.0), (0.03, 0.03), (0.022, 0.06), (0.03, 0.08), (0.0, 0.08)], (sx * (Wd / 2 - 0.05), sy * (D / 2 - 0.05), 0.0), wood, c, segs=16, resample=3))
# glass shelves and their contents
SH = [1.18, 1.48]
for z in SH:
    parts.append(W.bevbox('glass_shelf', -Wd / 2 + T, -D / 2 + 0.03, z - 0.006, Wd / 2 - T, D / 2 - 0.012, z, glass, bevel=0.001, segs=1))
for k, z in enumerate([0.9] + SH):
    K.inside('shelf_%d' % (k + 1), (-Wd / 2 + T + 0.02, -D / 2 + 0.05, z + 0.002), (Wd / 2 - T - 0.02, D / 2 - 0.03, (SH + [H - 0.06])[k] - 0.02), part='door_upper_left' if k == 0 else None)
def cup(x, y, z):
    out = [tk.lathe('teacup', [(0.0, 0.0), (0.02, 0.0), (0.035, 0.03), (0.038, 0.05), (0.035, 0.05), (0.0, 0.01)], (x, y, z + 0.006), por, c, segs=20, resample=3)]
    out.append(tk.lathe('saucer', [(0.0, 0.0), (0.06, 0.0), (0.07, 0.008), (0.0, 0.004)], (x, y, z), por, c, segs=20, resample=0))
    out.append(tk.arc('cup_rim', (x, y, z + 0.056), 0.0375, 0, 360, 0.0012, gold, c, plane='xy', steps=20, segs=3))
    out.append(tk.arc('cup_handle', (x + 0.04, y, z + 0.035), 0.012, -90, 90, 0.003, por, c, plane='xz', steps=8, segs=4))
    return out
for k in range(4):
    parts += cup(-0.33 + k * 0.17, -0.05, 0.9)
# teapot and sugar bowl
tp = [(0.0, 0.0), (0.05, 0.0), (0.07, 0.04), (0.068, 0.09), (0.045, 0.12), (0.0, 0.125)]
parts.append(tk.lathe('teapot', tp, (-0.2, 0.05, SH[0]), por, c, segs=24, resample=3))
parts.append(K.sweep('teapot_spout', [(-0.26, 0.05, SH[0] + 0.05), (-0.3, 0.05, SH[0] + 0.09), (-0.31, 0.05, SH[0] + 0.12)], [0.014, 0.009, 0.006], [0.014, 0.009, 0.006], por, c, n=10, resample=3))
parts.append(tk.arc('teapot_handle', (-0.13, 0.05, SH[0] + 0.07), 0.03, -80, 80, 0.006, por, c, plane='xz', steps=10, segs=6))
for k in range(4):
    parts.append(W.on_turned('rose', W.radius_fn(tp), (-0.2, 0.05, SH[0]), -math.pi / 2 + (k - 1.5) * 0.6, 0.065, W.flower_flat(0, 0, 0.012, flower, gold, n=5)))
parts.append(tk.arc('teapot_gold', (-0.2, 0.05, SH[0] + 0.12), 0.047, 0, 360, 0.0015, gold, c, plane='xy', steps=24, segs=3))
# plates standing on edge at the back
for k in range(5):
    x = 0.08 + k * 0.07
    parts.append(tk.lathe('plate', [(0.0, 0.0), (0.11, 0.0), (0.12, 0.01), (0.0, 0.006)], (x, D / 2 - 0.05, SH[0] + 0.12), por, c, segs=32, axis='y', resample=0))
    parts.append(W.flat('plate_paint', (x, D / 2 - 0.0512, SH[0] + 0.12), (1, 0, 0), (0, 0, 1), [('ring', 0, 0, 0.11, 0.004, gold)] + W.flower_flat(0, 0, 0.03, flower, gold, n=6), c))
parts.append(W.bevbox('plate_rail', -Wd / 2 + T, D / 2 - 0.09, SH[0], Wd / 2 - T, D / 2 - 0.08, SH[0] + 0.03, wood, bevel=0.002, segs=1))
# crystal goblets and a fruit bowl on the top shelf
for k in range(5):
    x = -0.38 + k * 0.1
    parts.append(tk.lathe('goblet', [(0.0, 0.0), (0.03, 0.0), (0.031, 0.004), (0.004, 0.01), (0.004, 0.08), (0.02, 0.09), (0.035, 0.13), (0.034, 0.16), (0.031, 0.16), (0.0, 0.095)], (x, 0.0, SH[1]), crys, c, segs=16, resample=2, pleats=(8, 0.04)))
parts.append(tk.lathe('crystal_bowl', [(0.0, 0.0), (0.04, 0.0), (0.06, 0.04), (0.12, 0.08), (0.13, 0.1), (0.125, 0.1), (0.0, 0.03)], (0.25, 0.02, SH[1]), crys, c, segs=24, resample=2, pleats=(12, 0.05)))
# upper glazed doors with muntins
UZ0, UZ1 = 0.9, H - 0.06
for s in (-1, 1):
    x0, x1 = (-Wd / 2 + T, 0.0) if s < 0 else (0.0, Wd / 2 - T)
    d = []
    for (a0, a1, b0, b1) in ((x0, x1, UZ0, UZ0 + 0.045), (x0, x1, UZ1 - 0.045, UZ1), (x0, x0 + 0.045, UZ0, UZ1), (x1 - 0.045, x1, UZ0, UZ1)):
        d.append(W.bevbox('door_frame', a0, -D / 2 - 0.004, b0, a1, -D / 2 + 0.018, b1, wood, bevel=0.003, segs=1))
    d.append(W.bevbox('door_glass', x0 + 0.04, -D / 2 + 0.006, UZ0 + 0.04, x1 - 0.04, -D / 2 + 0.009, UZ1 - 0.04, glass, bevel=0.0, segs=1))
    mx = (x0 + x1) / 2
    d.append(W.bevbox('muntin', mx - 0.008, -D / 2 + 0.002, UZ0 + 0.04, mx + 0.008, -D / 2 + 0.012, UZ1 - 0.04, wood, bevel=0.002, segs=1))
    for k in range(1, 4):
        z = UZ0 + (UZ1 - UZ0) * k / 4
        d.append(W.bevbox('muntin', x0 + 0.04, -D / 2 + 0.002, z - 0.008, x1 - 0.04, -D / 2 + 0.012, z + 0.008, wood, bevel=0.002, segs=1))
    kx = x1 - 0.025 if s < 0 else x0 + 0.025
    d.append(W.flat('escutcheon', (kx, -D / 2 - 0.0045, (UZ0 + UZ1) / 2), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.009, 0.016, brass), ('disc', 0, 0.003, 0.003, 0.003, wood_dk)], c))
    K.part('door_upper_%s' % ('left' if s < 0 else 'right'), d, kind='door', hinge=(x0 if s < 0 else x1, -D / 2, 0), angle=105)
# drawer and lower doors
DZ0, DZ1 = 0.7, 0.86
dr = [W.bevbox('drawer', -Wd / 2 + T + 0.003, -D / 2 - 0.004, DZ0 + 0.004, Wd / 2 - T - 0.003, -D / 2 + 0.02, DZ1 - 0.004, wood, bevel=0.003, segs=1)]
for x in (-0.25, 0.25):
    dr.append(tk.arc('drawer_pull', (x, -D / 2 - 0.012, (DZ0 + DZ1) / 2 - 0.005), 0.02, 180, 360, 0.003, brass, c, plane='xz', steps=10, segs=5))
K.part('drawer', dr, kind='drawer', slide=(0, -0.3, 0))
K.inside('drawer', (-Wd / 2 + T + 0.03, -D / 2 + 0.04, DZ0 + 0.02), (Wd / 2 - T - 0.03, D / 2 - 0.04, DZ1 - 0.02), part='drawer')
for s in (-1, 1):
    x0, x1 = (-Wd / 2 + T, 0.0) if s < 0 else (0.0, Wd / 2 - T)
    d = [W.bevbox('lower_door', x0 + 0.002, -D / 2 - 0.004, 0.102, x1 - 0.002, -D / 2 + 0.018, DZ0 - 0.004, wood, bevel=0.003, segs=1)]
    d.append(W.bevbox('lower_panel', x0 + 0.05, -D / 2 - 0.009, 0.16, x1 - 0.05, -D / 2 - 0.003, DZ0 - 0.06, wood_dk, bevel=0.006, segs=2))
    kx = x1 - 0.025 if s < 0 else x0 + 0.025
    d.append(W.flat('escutcheon', (kx, -D / 2 - 0.0045, 0.45), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.009, 0.016, brass), ('disc', 0, 0.003, 0.003, 0.003, wood_dk)], c))
    K.part('door_lower_%s' % ('left' if s < 0 else 'right'), d, kind='door', hinge=(x0 if s < 0 else x1, -D / 2, 0), angle=105)
    K.inside('cupboard_%s' % ('left' if s < 0 else 'right'), (x0 + 0.02, -D / 2 + 0.04, 0.11), (x1 - 0.02, D / 2 - 0.03, DZ0 - 0.02), part='door_lower_%s' % ('left' if s < 0 else 'right'))
parts.append(W.bevbox('mid_stile', -0.01, -D / 2, 0.1, 0.01, -D / 2 + 0.02, DZ0, wood, bevel=0.002, segs=1))
tk.join(parts, 'cristaleira')
K.finish()
