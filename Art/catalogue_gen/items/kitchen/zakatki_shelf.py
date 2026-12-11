import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('zakatki_shelf')
M = tk.mat
c = tk.col('item')
random.seed(127)

# Zakatki: a simple painted shelf unit in the pantry full of the summer's preserves: three-litre jars of
# pickled cucumbers with dill and garlic, jars of red tomatoes, smaller jars of jam (strawberry, blackcurrant,
# apricot) with cloth tied over the lids, lecho, and mushrooms; every jar with its tin seaming lid and a paper
# label with the year written on it. Each jar can be taken.
paint = M('paint_shelf_white', '#E9E4D8', rough=0.5, paint=0.06, scale=5)
glass = M('glass_jar', '#D9E7E4', rough=0.05, paint=0.02, scale=5)
tin = M('metal_tin_lid', '#C9C6B8', rough=0.3, paint=0.04)
brine = M('glass_brine', '#C8CF9A', rough=0.05, paint=0.02)
cuke = M('plant_pickle', '#5E7A2E', rough=0.4, paint=0.06, scale=6)
dill = M('plant_dill', '#7A8A3A', rough=0.6, paint=0.04)
garlic = M('plant_garlic', '#EDE6D2', rough=0.5, paint=0.03)
tom = M('plant_tomato_pickled', '#C8302A', rough=0.3, paint=0.04, scale=6)
tom_brine = M('glass_brine_red', '#D88A6A', rough=0.05, paint=0.02)
jams = [M('paint_jam_strawberry', '#9E1A2A', rough=0.15, paint=0.02), M('paint_jam_blackcurrant', '#3A1428', rough=0.15, paint=0.02), M('paint_jam_apricot', '#E08A2A', rough=0.15, paint=0.02)]
lecho = M('paint_lecho', '#D8502A', rough=0.3, paint=0.03)
mush = M('plant_mushroom_pickled', '#8A6440', rough=0.4, paint=0.04)
cloth = [M('fabric_jam_cloth_check', '#C8202A', rough=0.8, paint=0.04), M('fabric_jam_cloth_blue', '#2E4E9E', rough=0.8, paint=0.04)]
label = M('paper_label', '#F1EBD8', rough=0.8, paint=0.04)
ink = M('paint_ink_blue', '#2A3A7E', rough=0.6, paint=0.02)

Wd, D, H = 0.9, 0.32, 1.6
T = 0.022
parts = []
for x in (-Wd / 2, Wd / 2 - T):
    parts.append(W.bevbox('side', x, -D / 2, 0.0, x + T, D / 2, H, paint, bevel=0.003, segs=1))
SH = [0.06, 0.45, 0.85, 1.22, H - T]
for z in SH:
    parts.append(W.bevbox('shelf', -Wd / 2 + T, -D / 2, z - T, Wd / 2 - T, D / 2, z, paint, bevel=0.002, segs=1))
parts.append(W.bevbox('back', -Wd / 2 + T, D / 2 - 0.008, 0.0, Wd / 2 - T, D / 2, H, paint, bevel=0.0, segs=1))
def jar(name, x, y, z, r, h, fill, contents, lid='tin', year=None):
    out = [tk.lathe(name, [(0.0, 0.0), (r - 0.005, 0.0), (r, 0.006), (r, h * 0.8), (r * 0.82, h * 0.9), (r * 0.8, h)], (x, y, z), glass, c, segs=20, resample=2)]
    out.append(tk.lathe(name + '_fill', [(0.0, 0.003), (r - 0.004, 0.003), (r - 0.003, h * 0.78), (r * 0.8, h * 0.88), (0.0, h * 0.88)], (x, y, z), fill, c, segs=16, resample=0))
    out += contents
    if lid == 'tin':
        out.append(tk.lathe(name + '_lid', [(0.0, 0.0), (r * 0.82, 0.0), (r * 0.84, 0.01), (0.0, 0.012)], (x, y, z + h), tin, c, segs=20, resample=0))
    else:
        out.append(tk.lathe(name + '_cloth', [(0.0, 0.025), (r * 0.9, 0.018), (r * 0.95, 0.0), (r * 0.98, -0.03), (r * 0.86, -0.03)], (x, y, z + h), lid, c, segs=12, resample=2, pleats=(6, 0.08)))
        out.append(tk.arc(name + '_string', (x, y, z + h - 0.01), r * 0.83, 0, 360, 0.0015, M('fabric_string_white', '#EDE8DC'), c, plane='xy', steps=16, segs=3))
    lab = [('rect', 0, 0, r * 1.1, h * 0.22, label)]
    out.append(W.flat(name + '_label', (x, y - r - 0.0008, z + h * 0.45), (1, 0, 0), (0, 0, 1), lab, c))
    if year:
        out.append(W.glyphs(name + '_year', year, (x, y - r - 0.0012, z + h * 0.43), (1, 0, 0), (0, 0, 1), min(0.022, h * 0.12), ink, depth=0.0, font='serif'))
    return out
n = 0
# bottom shelf: two big jars of cucumbers, one of tomatoes
for k, x in enumerate((-0.3, -0.05, 0.22)):
    r, h = 0.085, 0.3
    z = SH[0]
    cont = []
    if k < 2:
        for j in range(9):
            a = 2 * math.pi * j / 9
            cont.append(tk.lathe('cuke', [(0.0, 0.0), (0.014, 0.01), (0.016, 0.12), (0.0, 0.135)], (x + math.cos(a) * 0.05, -0.0 + math.sin(a) * 0.05, z + 0.02 + (j % 2) * 0.12), cuke, c, segs=8, resample=2))
        cont.append(K.sweep('dill', [(x, -0.03, z + 0.05), (x + 0.02, -0.04, z + 0.15), (x - 0.01, -0.035, z + 0.25)], [0.02, 0.03, 0.02], [0.002] * 3, dill, c, n=4, resample=2))
        cont.append(tk.blob('garlic', (x - 0.03, -0.06, z + 0.1), (0.008, 0.006, 0.012), garlic, c, segs=6, rings=4))
        fill = brine
    else:
        for j in range(10):
            cont.append(tk.blob('tomato', (x + random.uniform(-0.04, 0.04), random.uniform(-0.04, 0.04), z + 0.04 + j * 0.022), (0.028, 0.028, 0.024), tom, c, segs=10, rings=6))
        fill = tom_brine
    n += 1
    K.piece('jar_%d' % n, jar('jar', x, 0.0, z, r, h, fill, cont, year='2026'))
# middle shelves: jam jars with cloth covers, lecho, mushrooms
for si, z in enumerate((SH[1], SH[2])):
    for k in range(5):
        x = -0.34 + k * 0.17
        r, h = 0.045, 0.13
        kind = (k + si) % 5
        if kind < 3:
            lidm = cloth[(k + si) % 2]
            fill = jams[kind]
            cont = []
        elif kind == 3:
            lidm = 'tin'
            fill = lecho
            cont = []
        else:
            lidm = 'tin'
            fill = brine
            cont = [tk.blob('mushroom', (x + random.uniform(-0.02, 0.02), random.uniform(-0.02, 0.02), z + 0.02 + j * 0.02), (0.012, 0.012, 0.008), mush, c, segs=8, rings=5) for j in range(5)]
        n += 1
        K.piece('jar_%d' % n, jar('jar', x, -0.03, z, r, h, fill, cont, lid=lidm, year=str(2024 + (k % 3))))
# top shelf: more cucumbers, smaller
for k, x in enumerate((-0.25, 0.0, 0.25)):
    r, h = 0.06, 0.22
    n += 1
    K.piece('jar_%d' % n, jar('jar', x, 0.0, SH[3], r, h, brine, [tk.lathe('cuke', [(0.0, 0.0), (0.012, 0.01), (0.013, 0.09), (0.0, 0.1)], (x + 0.02 * math.cos(j * 2.1), 0.02 * math.sin(j * 2.1), SH[3] + 0.02 + 0.09 * (j % 2)), cuke, c, segs=8, resample=2) for j in range(6)], year='2025'))
tk.join(parts, 'zakatki_shelf')
K.finish()
