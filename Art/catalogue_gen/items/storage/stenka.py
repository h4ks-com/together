import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('stenka')
M = tk.mat
c = tk.col('item')
random.seed(103)

# A stenka: the 1970s-80s Soviet (often Czech or Yugoslav-made) wall unit in polished walnut-veneered
# chipboard: three sections side by side, each with cupboards below; the middle one an open niche with a
# drop-down bar flap and, above, glass doors on a mirrored, lit cabinet full of cut crystal (vases, glasses, a
# salad bowl) and a tea service; the left section a tall wardrobe; the right section shelves with books (a
# matching set of collected works) behind sliding glass. Gold-coloured handles and a slim plinth.
ven = M('wood_walnut_veneer_polished', '#5A3420', rough=0.18, paint=0.05, scale=4)
ven_lt = M('wood_walnut_veneer_light', '#7A4A2C', rough=0.2, paint=0.04, scale=4)
gold = M('metal_handle_gold', '#C9A04A', rough=0.3, paint=0.04)
glass = M('glass_cabinet', '#CFE0DC', rough=0.05, paint=0.02, scale=5)
mirror = M('metal_mirror_back', '#9AA6A8', rough=0.1, paint=0.03, scale=5)
crys = M('glass_crystal', '#E3EEF0', rough=0.03, paint=0.02, scale=5)
por = M('ceramic_porcelain_white', '#F4F2EC', rough=0.15, paint=0.03, scale=5)
cob = M('paint_cobalt_net', '#21418F', rough=0.3, paint=0.02)
lamp = M('lamp_cabinet_light', '#FFE9C0', rough=0.5, emit='#FFE9C0', emit_strength=1.5)
book_cols = ['#2E3E6E', '#6E1E1E', '#2E5A3A', '#5A3A1E']
books = [M('fabric_book_%d' % i, h, rough=0.7, paint=0.04) for i, h in enumerate(book_cols)]
bgold = M('paint_book_gilt', '#D7A944', rough=0.4, paint=0.03)

SW = 0.85      # section width
D = 0.45
H = 2.2
X0 = -1.5 * SW
parts = []
for k in range(3):
    x0 = X0 + k * SW
    x1 = x0 + SW
    parts.append(W.bevbox('carcass_side', x0, -D / 2, 0.06, x0 + 0.02, D / 2, H, ven, bevel=0.002, segs=1))
    parts.append(W.bevbox('carcass_top', x0, -D / 2, H - 0.02, x1, D / 2, H, ven, bevel=0.002, segs=1))
    parts.append(W.bevbox('carcass_back', x0, D / 2 - 0.006, 0.06, x1, D / 2, H, ven_lt, bevel=0.0, segs=1))
    parts.append(W.bevbox('plinth', x0 + 0.02, -D / 2 + 0.04, 0.0, x1 - 0.02, D / 2 - 0.02, 0.06, M('wood_plinth_dark', '#2A1A10', rough=0.5), bevel=0.002, segs=1))
    # cupboard doors at the foot
    for s in (0, 1):
        dx0 = x0 + 0.022 + s * (SW - 0.024) / 2
        dx1 = dx0 + (SW - 0.024) / 2 - 0.004
        d = [W.bevbox('low_door', dx0, -D / 2 - 0.018, 0.065, dx1, -D / 2, 0.6, ven, bevel=0.003, segs=1)]
        hx = dx1 - 0.03 if s == 0 else dx0 + 0.03
        d.append(W.bevbox('handle', hx - 0.005, -D / 2 - 0.03, 0.42, hx + 0.005, -D / 2 - 0.018, 0.54, gold, bevel=0.002, segs=1))
        name = 'door_%d_%s' % (k + 1, 'left' if s == 0 else 'right')
        K.part(name, d, kind='door', hinge=(dx0 if s == 0 else dx1, -D / 2, 0), angle=100)
        K.inside('cupboard_%d_%s' % (k + 1, 'left' if s == 0 else 'right'), (dx0 + 0.01, -D / 2 + 0.03, 0.07), (dx1 - 0.01, D / 2 - 0.03, 0.58), part=name)
    parts.append(W.bevbox('shelf_low', x0 + 0.02, -D / 2, 0.6, x1, D / 2, 0.62, ven, bevel=0.002, segs=1))
parts.append(W.bevbox('carcass_side', X0 + 3 * SW - 0.02, -D / 2, 0.06, X0 + 3 * SW, D / 2, H, ven, bevel=0.002, segs=1))
# left: tall wardrobe door
lx0, lx1 = X0 + 0.022, X0 + SW - 0.002
d = [W.bevbox('wardrobe_door', lx0, -D / 2 - 0.018, 0.625, lx1, -D / 2, H - 0.025, ven, bevel=0.003, segs=1)]
d.append(W.bevbox('handle', lx1 - 0.035, -D / 2 - 0.03, 1.2, lx1 - 0.025, -D / 2 - 0.018, 1.45, gold, bevel=0.002, segs=1))
d.append(W.flat('veneer_figure', ((lx0 + lx1) / 2, -D / 2 - 0.0183, 1.4), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.25 - 0.03 * i, 0.6 - 0.07 * i, ven_lt if i % 2 == 0 else ven) for i in range(6)], c))
K.part('wardrobe_door', d, kind='door', hinge=(lx0, -D / 2, 0), angle=100)
K.inside('wardrobe', (lx0 + 0.02, -D / 2 + 0.03, 0.64), (lx1 - 0.02, D / 2 - 0.03, H - 0.04), part='wardrobe_door')
# middle: bar flap, then the lit crystal cabinet
mx0, mx1 = X0 + SW + 0.02, X0 + 2 * SW
parts.append(W.bevbox('mid_shelf', mx0, -D / 2, 1.05, mx1, D / 2, 1.07, ven, bevel=0.002, segs=1))
fl = [W.bevbox('bar_flap', mx0 + 0.002, -D / 2 - 0.018, 0.625, mx1 - 0.002, -D / 2, 1.045, ven, bevel=0.003, segs=1)]
fl.append(W.bevbox('flap_handle', (mx0 + mx1) / 2 - 0.08, -D / 2 - 0.03, 1.0, (mx0 + mx1) / 2 + 0.08, -D / 2 - 0.018, 1.012, gold, bevel=0.002, segs=1))
K.part('bar_flap', fl, kind='flap', hinge=(0, -D / 2, 0.625), angle=90)
K.inside('bar', (mx0 + 0.02, -D / 2 + 0.03, 0.63), (mx1 - 0.02, D / 2 - 0.03, 1.04), part='bar_flap')
parts.append(W.bevbox('cabinet_mirror', mx0, D / 2 - 0.009, 1.07, mx1, D / 2 - 0.006, H - 0.02, mirror, bevel=0.0, segs=1))
parts.append(W.bevbox('cabinet_light', mx0 + 0.05, -0.05, H - 0.03, mx1 - 0.05, 0.05, H - 0.022, lamp, bevel=0.0, segs=1))
CS = [1.07, 1.45, 1.8]
for z in CS[1:]:
    parts.append(W.bevbox('glass_shelf', mx0, -D / 2 + 0.03, z - 0.006, mx1, D / 2 - 0.01, z, glass, bevel=0.001, segs=1))
for k in range(len(CS)):
    K.inside('crystal_shelf_%d' % (k + 1), (mx0 + 0.02, -D / 2 + 0.05, CS[k] + 0.002), (mx1 - 0.02, D / 2 - 0.03, (CS + [H - 0.03])[k + 1] - 0.02), part='glass_door_left' if k == 0 else None)
cx = (mx0 + mx1) / 2
# crystal on the shelves
parts.append(tk.lathe('crystal_vase', [(0.0, 0.0), (0.04, 0.0), (0.045, 0.01), (0.03, 0.05), (0.05, 0.2), (0.06, 0.28), (0.056, 0.28), (0.0, 0.02)], (cx - 0.15, 0.0, CS[0]), crys, c, segs=16, resample=2, pleats=(8, 0.06)))
parts.append(tk.lathe('salad_bowl', [(0.0, 0.0), (0.05, 0.0), (0.09, 0.04), (0.12, 0.08), (0.115, 0.08), (0.0, 0.02)], (cx + 0.12, 0.0, CS[0]), crys, c, segs=24, resample=2, pleats=(12, 0.05)))
for k in range(6):
    x = mx0 + 0.08 + k * 0.12
    parts.append(tk.lathe('wine_glass', [(0.0, 0.0), (0.028, 0.0), (0.004, 0.008), (0.004, 0.07), (0.025, 0.09), (0.03, 0.13), (0.028, 0.13), (0.0, 0.075)], (x, 0.03, CS[1]), crys, c, segs=12, resample=2, pleats=(6, 0.05)))
for k in range(5):
    x = mx0 + 0.1 + k * 0.14
    parts.append(tk.lathe('teacup', [(0.0, 0.0), (0.02, 0.0), (0.035, 0.03), (0.038, 0.05), (0.035, 0.05), (0.0, 0.01)], (x, -0.02, CS[2]), por, c, segs=16, resample=2))
    for t in range(6):
        a = 2 * math.pi * t / 6
        parts.append(W.on_turned('net', W.radius_fn([(0.02, 0.0), (0.035, 0.03), (0.038, 0.05)]), (x, -0.02, CS[2]), a, 0.03, [('rect', 0, 0, 0.012, 0.0012, cob), ('rect', 0, 0, 0.0012, 0.012, cob)]))
# glass doors on the crystal cabinet
for s in (0, 1):
    gx0 = mx0 + s * (mx1 - mx0) / 2
    gx1 = gx0 + (mx1 - mx0) / 2 - 0.003
    g = [W.bevbox('glass_door', gx0 + 0.002, -D / 2 - 0.006, 1.075, gx1, -D / 2 - 0.002, H - 0.025, glass, bevel=0.0, segs=1)]
    for (a0, a1, b0, b1) in ((gx0, gx1, 1.075, 1.095), (gx0, gx1, H - 0.045, H - 0.025), (gx0, gx0 + 0.02, 1.075, H - 0.025), (gx1 - 0.02, gx1, 1.075, H - 0.025)):
        g.append(W.bevbox('glass_door_frame', a0, -D / 2 - 0.01, b0, a1, -D / 2, b1, ven, bevel=0.002, segs=1))
    hx = gx1 - 0.03 if s == 0 else gx0 + 0.03
    g.append(W.bevbox('handle', hx - 0.004, -D / 2 - 0.02, 1.5, hx + 0.004, -D / 2 - 0.01, 1.6, gold, bevel=0.002, segs=1))
    K.part('glass_door_%s' % ('left' if s == 0 else 'right'), g, kind='door', hinge=(gx0 if s == 0 else gx1, -D / 2, 0), angle=100)
# right: shelves of collected works behind sliding glass
rx0, rx1 = X0 + 2 * SW + 0.02, X0 + 3 * SW - 0.02
RS = [0.62, 1.02, 1.42, 1.82]
for z in RS[1:]:
    parts.append(W.bevbox('shelf', rx0, -D / 2, z - 0.02, rx1, D / 2, z, ven, bevel=0.002, segs=1))
for si, z in enumerate(RS):
    n = 24 if si < 3 else 18
    colm = books[si % len(books)]
    x = rx0 + 0.02
    for b in range(n):
        w = 0.028 + 0.004 * ((b * 7) % 3)
        if x + w > rx1 - 0.02:
            break
        hgt = 0.24 + 0.02 * (si % 2)
        parts.append(W.bevbox('book', x, -0.05, z, x + w - 0.002, 0.15, z + hgt, colm, bevel=0.002, segs=1))
        parts.append(W.flat('book_band', (x + w / 2 - 0.001, -0.0502, z + hgt * 0.82), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, w - 0.006, 0.006, bgold), ('rect', 0, -0.02, w - 0.006, 0.004, bgold)], c))
        x += w
for s in (0, 1):
    parts.append(W.bevbox('sliding_glass', rx0 + s * (rx1 - rx0) / 2 - 0.01 * s, -D / 2 - 0.006 - 0.008 * s, 0.63, rx0 + (s + 1) * (rx1 - rx0) / 2 + 0.01 * (1 - s), -D / 2 - 0.002 - 0.008 * s, H - 0.03, glass, bevel=0.0, segs=1))
parts.append(W.bevbox('glass_track', rx0, -D / 2 - 0.02, 0.62, rx1, -D / 2, 0.63, ven, bevel=0.001, segs=1))
tk.join(parts, 'stenka')
K.finish()
