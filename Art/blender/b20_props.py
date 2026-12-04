"""Small lived-in props on every surface. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
furn = tk.col('Furniture')
tk.clear('Props')
c = tk.col('Props', furn)

white = M('paint_white', '#F6F0E8', paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
grey = M('plastic_grey', '#8E8A93', rough=0.7, paint=0.03)
pcw = M('plastic_white', '#F4F1F4', rough=0.5, paint=0.02)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
caramel = M('wood_caramel', '#CC9367', scale=2)
palew = M('wood_pale', '#E8C9A8', scale=2)
leaf = M('plant_leaf', '#6FA36B', paint=0.1, scale=8)
leaf2 = M('plant_leaf_dark', '#4F8A5F', paint=0.1, scale=8)
terracotta = M('pot_terracotta', '#D98A62', paint=0.06)
soil = M('soil', '#5A4038', paint=0.05)
tea = M('tea', '#C97B4A', rough=0.3, paint=0.02)
mint = M('enamel_mint', '#A6C5C3', rough=0.45, paint=0.03)
teal = M('enamel_teal', '#66BBAA', rough=0.45, paint=0.03)
shade = M('lamp_shade_pink', '#FFE3DF', paint=0.03, emit='#FFC9A8', emit_strength=2.5)
CER = [M('ceramic_%d' % i, h, rough=0.4, paint=0.03) for i, h in enumerate(['#FFD9DE', '#F6F0E8', '#BFE0D0', '#FBE3A8', '#D9C2EE'])]
FLOWERS = [M('flower_%d' % i, h, paint=0.05) for i, h in enumerate(['#FF8899', '#FFD27A', '#F6F0E8', '#C9A0DC', '#FF6F6F'])]
BOOKS = [M('book_%d' % i, h, paint=0.04) for i, h in enumerate(
    ['#EE5577', '#F0B686', '#99BB77', '#66BBAA', '#F2DCC4', '#C9A0DC', '#FFCCCC', '#7FA6D9', '#E8C36A', '#B56B6B'])]
FRUIT = [M('fruit_%d' % i, h, paint=0.05) for i, h in enumerate(['#F2545B', '#FFB84D', '#F7E26B', '#9BCB6B'])]
ART = [M('art_%d' % i, h, paint=0.12, scale=9) for i, h in enumerate(['#F7C6B4', '#BFE0D0', '#FBE3A8', '#E9C2E0', '#C6DAF2'])]
card_back = M('card_back', '#EE5577', paint=0.02)
card_face = M('card_face', '#FFFDF8', paint=0)


def mug(name, x, y, z, m, rz=0, full=True):
    q = [tk.cyl('mug', x, y, z, z + 0.085, 0.034, 0.038, m, c, segs=18, bevel=0.004)]
    h = tk.cyl('handle', 0, 0, -0.006, 0.006, 0.026, 0.026, m, c, segs=14)
    tk.rot(h, rx=90, pivot=(0, 0, 0))
    for v in h.data.vertices:
        v.co += tk.Vector((x + 0.042, y, z + 0.045))
    q.append(h)
    if full:
        q.append(tk.cyl('tea', x, y, z + 0.07, z + 0.078, 0.033, 0.033, tea, c, segs=16))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


def potplant(name, x, y, z, s=1.0, seed=0, pot=None, flower=None):
    random.seed(seed)
    q = [tk.cyl('pot', x, y, z, z + 0.09 * s, 0.045 * s, 0.06 * s, pot or terracotta, c, segs=16, bevel=0.004),
         tk.cyl('soil', x, y, z + 0.085 * s, z + 0.092 * s, 0.054 * s, 0.054 * s, soil, c, segs=14)]
    for j in range(9):
        a = math.radians(j * 137.5)
        rr = (0.015 + 0.007 * j) * s
        hh = (0.2 - 0.012 * j) * s
        q.append(tk.blob('lf', (x + rr * math.cos(a), y + rr * math.sin(a), z + 0.09 * s + hh * 0.5), (0.028 * s, 0.016 * s, hh * 0.5),
                         leaf if j % 3 else leaf2, c, rx=-math.sin(a) * (8 + j * 4), ry=math.cos(a) * (8 + j * 4), segs=8, rings=6))
        if flower and j % 3 == 0:
            q.append(tk.blob('fl', (x + rr * 1.6 * math.cos(a), y + rr * 1.6 * math.sin(a), z + 0.1 * s + hh), (0.022 * s, 0.022 * s, 0.018 * s), flower, c, segs=8, rings=6))
    return tk.join(q, name)


def vase(name, x, y, z, m, blooms):
    q = [tk.blob('belly', (x, y, z + 0.07), (0.05, 0.05, 0.07), m, c), tk.cyl('neck', x, y, z + 0.11, z + 0.2, 0.022, 0.03, m, c, segs=14)]
    random.seed(hash(name) % 1000)
    for j in range(5):
        a = math.radians(72 * j + 20)
        tip = (x + 0.07 * math.cos(a), y + 0.07 * math.sin(a), z + 0.36 + random.uniform(-0.04, 0.05))
        q.append(tk.rod('stem', (x, y, z + 0.18), tip, 0.004, leaf2, c, segs=5))
        for k in range(5):
            pa = math.radians(72 * k)
            q.append(tk.blob('petal', (tip[0] + 0.028 * math.cos(pa), tip[1] + 0.028 * math.sin(pa), tip[2]), (0.024, 0.024, 0.012), blooms[j % len(blooms)], c, segs=10, rings=6))
        q.append(tk.blob('core', (tip[0], tip[1], tip[2] + 0.018), (0.014, 0.014, 0.012), FLOWERS[1], c, segs=8, rings=5))
    return tk.join(q, name)


def stack(name, x, y, z, n, seed, rz=0):
    random.seed(seed)
    q = []
    zz = z
    for i in range(n):
        w, d, h = random.uniform(0.15, 0.2), random.uniform(0.2, 0.26), random.uniform(0.022, 0.04)
        b = tk.box('bk', x - w / 2, y - d / 2, zz, x + w / 2, y + d / 2, zz + h, random.choice(BOOKS), c, bevel=0.004, segs=2)
        tk.rot(b, rz=random.uniform(-12, 12), pivot=(x, y, zz))
        q.append(b)
        zz += h
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


def gamepad(name, x, y, z, m, rz):
    q = [tk.soft('body', x - 0.075, y - 0.04, z, x + 0.075, y + 0.04, z + 0.03, m, c, r=0.014, cuts=5),
         tk.blob('gripL', (x - 0.06, y - 0.035, z + 0.014), (0.026, 0.04, 0.018), m, c, segs=10, rings=6),
         tk.blob('gripR', (x + 0.06, y - 0.035, z + 0.014), (0.026, 0.04, 0.018), m, c, segs=10, rings=6),
         tk.cyl('stickL', x - 0.035, y + 0.005, z + 0.03, z + 0.042, 0.011, 0.011, dark, c, segs=10),
         tk.cyl('stickR', x + 0.02, y - 0.012, z + 0.03, z + 0.042, 0.011, 0.011, dark, c, segs=10)]
    for i, (dx, dy) in enumerate(((0.045, 0.02), (0.058, 0.008), (0.045, -0.004), (0.032, 0.008))):
        q.append(tk.cyl('btn', x + dx, y + dy, z + 0.03, z + 0.034, 0.006, 0.006, FLOWERS[i], c, segs=8))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


def frame_stand(name, x, y, z, w, h, art, fm, rz):
    q = [tk.box('f', x - w / 2, y - 0.008, z, x + w / 2, y + 0.008, z + h, fm, c, bevel=0.005, segs=2),
         tk.box('a', x - w / 2 + 0.018, y - 0.0095, z + 0.018, x + w / 2 - 0.018, y - 0.008, z + h - 0.018, art, c)]
    o = tk.join(q, name)
    tk.rot(o, rx=-10, pivot=(x, y, z))
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


# ---------------- living room ----------------
T = 0.42   # coffee table top
gamepad('Gamepad_1', 3.55, 7.52, T, pcw, 70)
gamepad('Gamepad_2', 3.95, 7.98, T, rose, 110)
mug('Mug_Coffee_1', 4.02, 7.48, T, CER[0], rz=40)
mug('Mug_Coffee_2', 3.5, 7.95, T, CER[2], rz=200, full=False)
stack('Books_CoffeeTable', 3.75, 7.7, 0.165, 3, 4, rz=25)
# the TV remote: its own object, picked up in game
q = [tk.soft('body', 3.74, 7.74, T, 3.79, 7.92, T + 0.022, pcw, c, r=0.01, cuts=4),
     tk.cyl('power', 3.765, 7.9, T + 0.022, T + 0.026, 0.008, 0.008, FLOWERS[4], c, segs=10),
     tk.cyl('ring', 3.765, 7.85, T + 0.022, T + 0.025, 0.017, 0.017, grey, c, segs=16),
     tk.cyl('ok', 3.765, 7.85, T + 0.025, T + 0.027, 0.007, 0.007, pcw, c, segs=10)]
for i in range(6):
    q.append(tk.cyl('b', 3.753 + 0.024 * (i % 2), 7.81 - 0.02 * (i // 2), T + 0.022, T + 0.025, 0.006, 0.006, grey, c, segs=8))
rm = tk.join(q, 'TV_Remote')
tk.rot(rm, rz=-28, pivot=(3.765, 7.83, T))
tk.set_origin(rm, (3.765, 7.83, T))
vase('Vase_TVUnit', 0.33, 6.62, 0.56, CER[1], [FLOWERS[0], FLOWERS[3], FLOWERS[2]])
potplant('Plant_TVUnit', 0.33, 8.78, 0.56, 1.2, seed=2, pot=CER[2])
potplant('Plant_TVShelf', 0.21, 6.92, 1.99, 0.9, seed=3, pot=CER[0])
frame_stand('Frame_TVShelf', 0.22, 7.4, 1.99, 0.16, 0.2, ART[1], palew, -90)
stack('Books_TVShelf', 0.21, 8.35, 1.99, 4, 9, rz=90)
tk.blob('Ornament_TVShelf', (0.21, 7.95, 2.04), (0.05, 0.05, 0.05), CER[4], c)
mug('Mug_Bar_1', 3.45, 4.62, 1.06, CER[3], rz=120)
mug('Mug_Bar_2', 3.62, 4.5, 1.06, CER[0], rz=20, full=False)
potplant('Plant_Bar', 5.15, 4.55, 1.06, 1.1, seed=5, pot=mint, flower=FLOWERS[0])
stack('Books_Armchair', 6.3, 9.3, 0.0, 4, 12, rz=15)

# ---------------- kitchen ----------------
DT = 0.764   # dining table top
q = [tk.cyl('bowl', 2.55, 2.4, DT, DT + 0.07, 0.1, 0.17, CER[1], c, segs=28, bevel=0.005)]
random.seed(8)
for i in range(6):
    a = math.radians(60 * i)
    q.append(tk.blob('fruit', (2.55 + 0.07 * math.cos(a), 2.4 + 0.07 * math.sin(a), DT + 0.085), (0.045, 0.045, 0.042), FRUIT[i % 4], c, segs=12, rings=8))
q.append(tk.blob('fruit', (2.55, 2.4, DT + 0.14), (0.045, 0.045, 0.042), FRUIT[0], c, segs=12, rings=8))
tk.join(q, 'FruitBowl')


def teapot(name, x, y, z, m, rz):
    q = [tk.blob('body', (x, y, z + 0.07), (0.085, 0.085, 0.07), m, c),
         tk.cyl('lid', x, y, z + 0.13, z + 0.145, 0.045, 0.035, m, c, segs=16),
         tk.blob('knob', (x, y, z + 0.155), (0.014, 0.014, 0.014), brass, c, segs=8, rings=6),
         tk.rod('spout', (x + 0.07, y, z + 0.06), (x + 0.15, y, z + 0.12), 0.014, m, c)]
    h = tk.cyl('handle', 0, 0, -0.008, 0.008, 0.045, 0.045, m, c, segs=16)
    tk.rot(h, rx=90, pivot=(0, 0, 0))
    for v in h.data.vertices:
        v.co += tk.Vector((x - 0.09, y, z + 0.075))
    q.append(h)
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


teapot('Teapot', 2.2, 2.62, DT, CER[0], 200)
mug('Cup_Dining_1', 2.25, 2.25, DT, CER[0], rz=160)
mug('Cup_Dining_2', 2.9, 2.6, DT, CER[0], rz=-30)
CT = 0.94
q = [tk.soft('board', 1.1, 0.25, CT, 1.5, 0.52, CT + 0.02, palew, c, r=0.009, cuts=4),
     tk.blob('tomato', (1.2, 0.4, CT + 0.05), (0.035, 0.035, 0.032), FRUIT[0], c, segs=12, rings=8),
     tk.blob('tomato', (1.29, 0.33, CT + 0.05), (0.035, 0.035, 0.032), FRUIT[0], c, segs=12, rings=8),
     tk.box('knife', 1.36, 0.3, CT + 0.02, 1.38, 0.47, CT + 0.024, steel, c),
     tk.box('grip', 1.355, 0.2, CT + 0.02, 1.385, 0.3, CT + 0.034, dark, c, bevel=0.005)]
tk.join(q, 'ChoppingBoard')
teapot('Kettle', 1.8, 0.36, CT, teal, 120)
for i, (hgt, m) in enumerate(((0.2, CER[3]), (0.16, CER[2]), (0.13, CER[0]))):
    x = 3.55 + 0.13 * i
    q = [tk.cyl('jar', x, 0.3, CT, CT + hgt, 0.05, 0.05, m, c, segs=18, bevel=0.006), tk.cyl('lid', x, 0.3, CT + hgt, CT + hgt + 0.025, 0.053, 0.053, palew, c, segs=18, bevel=0.005)]
    tk.join(q, 'Jar_%d' % (i + 1))
potplant('Plant_Kitchen_1', 0.33, 1.25, 0.86, 1.3, seed=6, pot=CER[1], flower=FLOWERS[0])
potplant('Plant_Kitchen_2', 0.33, 3.15, 0.86, 1.1, seed=7, pot=CER[3])
q = [tk.cyl('basket', 0.34, 2.2, 0.86, 0.95, 0.1, 0.14, caramel, c, segs=20, bevel=0.006)]
for i in range(5):
    a = math.radians(72 * i)
    q.append(tk.blob('veg', (0.34 + 0.06 * math.cos(a), 2.2 + 0.06 * math.sin(a), 0.97), (0.045, 0.045, 0.04), FRUIT[(i + 1) % 4], c, segs=12, rings=8))
tk.join(q, 'VegBasket')
# plates in the drying spot by the sink
for i in range(4):
    p_ = tk.cyl('Plate_%d' % (i + 1), 0, 0, -0.006, 0.006, 0.105, 0.105, CER[1 if i % 2 else 0], c, segs=28)
    tk.rot(p_, ry=78, pivot=(0, 0, 0))
    for v in p_.data.vertices:
        v.co += tk.Vector((3.4 + 0.035 * i, 0.4, CT + 0.105))
    p_.data.update()

# ---------------- bedroom ----------------
LT = 0.35   # low table top
NX, NY = 9.55, 5.95
cards = []
for i in range(7):   # a fanned hand of cards
    cd = tk.box('card', NX - 0.3, NY - 0.045, LT + 0.001 * (i + 1), NX - 0.3 + 0.062, NY + 0.045, LT + 0.001 * (i + 1) + 0.001, card_face, c)
    tk.rot(cd, rz=-36 + 12 * i, pivot=(NX - 0.27, NY - 0.12, LT))
    cards.append(cd)
tk.join(cards, 'Cards_Hand')
q = [tk.box('deck', NX - 0.02, NY - 0.045, LT, NX + 0.042, NY + 0.045, LT + 0.022, card_face, c, bevel=0.003, segs=1),
     tk.box('deck_top', NX - 0.018, NY - 0.043, LT + 0.022, NX + 0.04, NY + 0.043, LT + 0.0225, card_back, c)]
dk = tk.join(q, 'Cards_Deck')
tk.rot(dk, rz=14, pivot=(NX, NY, LT))
mug('Mug_LowTable_1', NX + 0.3, NY + 0.18, LT, CER[4], rz=60)
mug('Mug_LowTable_2', NX + 0.1, NY - 0.2, LT, CER[0], rz=-100)
q = [tk.cyl('bowl', NX + 0.3, NY - 0.12, LT, LT + 0.05, 0.05, 0.085, CER[3], c, segs=20, bevel=0.004)]
random.seed(4)
for i in range(9):
    q.append(tk.blob('snack', (NX + 0.3 + random.uniform(-0.05, 0.05), NY - 0.12 + random.uniform(-0.05, 0.05), LT + 0.055 + random.uniform(0, 0.015)), (0.016, 0.016, 0.012), FLOWERS[i % 5], c, segs=8, rings=5))
tk.join(q, 'SnackBowl')
mug('Mug_Desk', 12.5, 6.75, 0.76, CER[0], rz=150)
q = [tk.cyl('cup', 12.8, 6.95, 0.76, 0.86, 0.035, 0.04, CER[4], c, segs=14)]
for i, m in enumerate((FLOWERS[0], FLOWERS[1], teal, FLOWERS[3])):
    a = math.radians(90 * i + 30)
    q.append(tk.rod('pen', (12.8, 6.95, 0.78), (12.8 + 0.03 * math.cos(a), 6.95 + 0.03 * math.sin(a), 0.96), 0.005, m, c, segs=6))
tk.join(q, 'PenCup')
for i, (m, dy) in enumerate(((FLOWERS[1], 0.0), (FLOWERS[0], 0.09))):
    tk.box('StickyNotes_%d' % (i + 1), 12.36, 6.5 + dy, 0.76, 12.43, 6.57 + dy, 0.772, m, c)
# dressing table bits
for i, (hgt, m) in enumerate(((0.11, CER[0]), (0.08, CER[4]), (0.13, CER[3]))):
    x = 11.3 + 0.1 * i
    q = [tk.cyl('bottle', x, 4.72, 0.74, 0.74 + hgt, 0.025, 0.03, m, c, segs=14, bevel=0.005), tk.blob('cap', (x, 4.72, 0.74 + hgt + 0.015), (0.014, 0.014, 0.018), brass, c, segs=8, rings=6)]
    tk.join(q, 'Perfume_%d' % (i + 1))
q = [tk.soft('box', 12.15, 4.68, 0.74, 12.35, 4.84, 0.82, rose, c, r=0.019, cuts=5), tk.blob('clasp', (12.25, 4.845, 0.79), (0.012, 0.006, 0.012), brass, c, segs=8, rings=5)]
tk.join(q, 'JewelleryBox')
# chest of drawers top
vase('Vase_Roses', 8.33, 8.55, 0.985, CER[1], [FLOWERS[4], FLOWERS[0]])
frame_stand('Frame_Chest', 8.3, 9.25, 0.985, 0.15, 0.19, ART[3], palew, -75)
q = [tk.cyl('base', 8.33, 8.92, 0.985, 1.0, 0.05, 0.045, CER[0], c, segs=18), tk.blob('body', (8.33, 8.92, 1.05), (0.04, 0.04, 0.055), CER[0], c)]
tk.join(q, 'ChestLamp')
tk.cyl('ChestLamp_Shade', 8.33, 8.92, 1.1, 1.26, 0.1, 0.065, shade, c, segs=24)
stack('Books_Bedside', 9.15, 8.75, 0.0, 5, 15, rz=-10)
print('props done')
