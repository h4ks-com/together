"""Living room furniture and dressing (everything except the sofa). Re-runnable."""
import bpy, math, random, tk

M = tk.mat
furn = tk.col('Furniture')
liv = tk.col('F_Living', furn)
for n in ('TV_Unit', 'Rug_Living', 'CoffeeTable', 'Armchair', 'FloorLamp', 'Bookcase', 'RecordCabinet',
          'BarCounter', 'Plant_Big', 'Balcony_Door', 'CeilingLamp_Living', 'Frames_Living'):
    tk.clear(n)

caramel = M('wood_caramel', '#CC9367', scale=2)
tvwood = M('wood_tvunit', '#BE8862', scale=2)
honeyw = M('wood_honey', '#DA9970', scale=2)
white = M('paint_white', '#F6F0E8', paint=0.03)
oat = M('fabric_oatmeal', '#DDD2C6', paint=0.06, scale=5)
olive = M('fabric_olive', '#B0B681', paint=0.07, scale=5)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
apricot = M('fabric_apricot', '#F0B686', paint=0.06, scale=6)
blackp = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
greyp = M('plastic_grey', '#8E8A93', rough=0.7, paint=0.03)
screen = M('tv_screen', '#15131C', rough=0.25, paint=0)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
bulb = M('lamp_bulb', '#FFF3D6', paint=0, emit='#FFD9A0', emit_strength=12)
glass = M('glass_window', '#DDEFF5', rough=0.1, paint=0, emit='#FFF1DC', emit_strength=1.2)
leaf = M('plant_leaf', '#6FA36B', paint=0.1, scale=8)
leaf2 = M('plant_leaf_dark', '#4F8A5F', paint=0.1, scale=8)
terracotta = M('pot_terracotta', '#D98A62', paint=0.06)
soil = M('soil', '#5A4038', paint=0.05)
curtain = M('fabric_curtain', '#FBE9DC', paint=0.04, scale=4)
vinyl = M('vinyl', '#1E1B22', rough=0.35, paint=0)
BOOKS = [M('book_%d' % i, h, paint=0.04) for i, h in enumerate(
    ['#EE5577', '#F0B686', '#99BB77', '#66BBAA', '#F2DCC4', '#C9A0DC', '#FFCCCC', '#7FA6D9', '#E8C36A', '#B56B6B'])]

# ---------------- TV unit + TV (west wall, centred on the sofa) ----------------
c = tk.col('TV_Unit', liv)
CY = 7.7
p = []
p.append(tk.box('carcass', 0.09, CY - 1.3, 0.12, 0.56, CY + 1.3, 0.52, tvwood, c, bevel=0.025))
p.append(tk.box('top', 0.08, CY - 1.34, 0.52, 0.58, CY + 1.34, 0.56, caramel, c, bevel=0.015))
for i in range(4):
    p.append(tk.cyl('leg', 0.16 + 0.34 * (i % 2), CY - 1.18 + 2.36 * (i // 2), 0, 0.13, 0.022, 0.035, caramel, c, segs=12))
# two doors + an open cubby in the middle
for s in (-1, 1):
    y0 = CY + s * 0.47 if s > 0 else CY - 1.25
    p.append(tk.box('door', 0.555, y0, 0.16, 0.575, y0 + 0.78, 0.48, white, c, bevel=0.012))
    p.append(tk.blob('knob', (0.585, y0 + (0.1 if s > 0 else 0.68), 0.33), (0.02, 0.028, 0.028), brass, c, segs=10, rings=6))
p.append(tk.box('cubby', 0.3, CY - 0.44, 0.17, 0.565, CY + 0.44, 0.47, blackp, c))
p.append(tk.box('console', 0.34, CY - 0.2, 0.2, 0.54, CY + 0.2, 0.26, white, c, bevel=0.012))
p.append(tk.box('console_stripe', 0.541, CY - 0.16, 0.222, 0.545, CY + 0.02, 0.236, rose, c))
tk.join(p, 'TV_Unit')
p = []
p.append(tk.box('foot', 0.22, CY - 0.28, 0.56, 0.42, CY + 0.28, 0.58, blackp, c, bevel=0.008))
p.append(tk.box('neck', 0.29, CY - 0.05, 0.58, 0.33, CY + 0.05, 0.68, blackp, c, bevel=0.008))
p.append(tk.box('bezel', 0.28, CY - 0.78, 0.66, 0.335, CY + 0.78, 1.57, blackp, c, bevel=0.012))
tk.join(p, 'TV_Body')
# 16:9 screen quad, 1.50 x 0.84, facing east. Separate object: Unity paints the web page onto it.
scr = tk.box('TV_Screen', 0.336, CY - 0.75, 0.695, 0.338, CY + 0.75, 1.54, screen, c)
# floating shelf above the TV
p = [tk.box('shelf', 0.08, CY - 1.0, 1.95, 0.34, CY + 1.0, 1.99, caramel, c, bevel=0.012)]
for y in (CY - 0.8, CY + 0.8):
    p.append(tk.box('bracket', 0.08, y - 0.015, 1.85, 0.3, y + 0.015, 1.95, caramel, c, bevel=0.006))
tk.join(p, 'TV_Shelf')

# ---------------- rug ----------------
c = tk.col('Rug_Living', liv)
p = [tk.soft('rug', 1.15, 6.25, 0.0, 4.45, 9.15, 0.018, creamf, c, r=0.009, cuts=3),
     tk.box('rug_band', 1.3, 6.4, 0.0185, 4.3, 9.0, 0.0195, rose, c),
     tk.box('rug_inner', 1.38, 6.48, 0.0195, 4.22, 8.92, 0.0205, creamf, c)]
tk.join(p, 'Rug_Living')

# ---------------- round coffee table ----------------
c = tk.col('CoffeeTable', liv)
TX, TY = 3.75, 7.7
p = [tk.cyl('top', TX, TY, 0.38, 0.42, 0.5, 0.5, honeyw, c, segs=48, bevel=0.012),
     tk.cyl('shelf', TX, TY, 0.14, 0.165, 0.36, 0.36, caramel, c, segs=40, bevel=0.008)]
for k in range(3):
    a = math.radians(90 + 120 * k)
    leg = tk.cyl('leg', TX + 0.36 * math.cos(a), TY + 0.36 * math.sin(a), 0, 0.39, 0.02, 0.03, caramel, c, segs=12)
    tk.rot(leg, rx=-7 * math.sin(a), ry=7 * math.cos(a))
    p.append(leg)
tk.join(p, 'CoffeeTable')

# ---------------- armchair (north-east reading corner) ----------------
c = tk.col('Armchair', liv)
AX, AY = 6.85, 9.7
p = [tk.soft('body', AX - 0.45, AY - 0.42, 0.14, AX + 0.45, AY + 0.45, 0.36, olive, c, r=0.09),
     tk.soft('back', AX - 0.45, AY + 0.2, 0.2, AX + 0.45, AY + 0.47, 0.92, olive, c, r=0.13, puff=0.03),
     tk.soft('arm', AX - 0.47, AY - 0.42, 0.2, AX - 0.25, AY + 0.4, 0.62, olive, c, r=0.105, puff=0.02),
     tk.soft('arm', AX + 0.25, AY - 0.42, 0.2, AX + 0.47, AY + 0.4, 0.62, olive, c, r=0.105, puff=0.02),
     tk.soft('seat', AX - 0.26, AY - 0.43, 0.33, AX + 0.26, AY + 0.22, 0.48, olive, c, r=0.07, puff=0.04)]
bc = tk.soft('backc', AX - 0.25, AY + 0.06, 0.47, AX + 0.25, AY + 0.26, 0.9, olive, c, r=0.085, puff=0.05)
tk.rot(bc, rx=10)
p.append(bc)
for dx in (-0.36, 0.36):
    for dy in (-0.33, 0.36):
        p.append(tk.cyl('leg', AX + dx, AY + dy, 0, 0.15, 0.022, 0.036, caramel, c, segs=12))
pl = tk.soft('Pillow_arm', AX - 0.17, AY + 0.0, 0.5, AX + 0.17, AY + 0.12, 0.84, apricot, c, r=0.055, puff=0.06, cuts=7)
tk.rot(pl, rx=16)
chair = tk.join(p, 'Armchair')
tk.group_rot([chair, pl], 38, (AX, AY, 0))

# ---------------- floor lamp ----------------
c = tk.col('FloorLamp', liv)
LX, LY = 7.55, 10.05
p = [tk.cyl('base', LX, LY, 0, 0.03, 0.17, 0.15, brass, c, segs=32, bevel=0.008),
     tk.cyl('pole', LX, LY, 0.03, 1.5, 0.014, 0.014, brass, c, segs=12)]
tk.join(p, 'FloorLamp')
tk.cyl('FloorLamp_Shade', LX, LY, 1.36, 1.72, 0.24, 0.16, shade, c, segs=32)
tk.blob('FloorLamp_Bulb', (LX, LY, 1.5), (0.05, 0.05, 0.065), bulb, c)

# ---------------- bookcase (east wall) ----------------
c = tk.col('Bookcase', liv)
random.seed(7)
BX0, BX1, BY0, BY1, BH = 7.58, 7.91, 8.2, 9.3, 2.05
p = [tk.box('side', BX0, BY0, 0, BX1, BY0 + 0.035, BH, caramel, c, bevel=0.008),
     tk.box('side', BX0, BY1 - 0.035, 0, BX1, BY1, BH, caramel, c, bevel=0.008),
     tk.box('back', BX1 - 0.015, BY0, 0, BX1, BY1, BH, tvwood, c),
     tk.box('topcap', BX0 - 0.015, BY0 - 0.02, BH, BX1, BY1 + 0.02, BH + 0.04, caramel, c, bevel=0.012),
     tk.box('kick', BX0 + 0.02, BY0, 0, BX1, BY1, 0.09, tvwood, c)]
levels = [0.09, 0.5, 0.9, 1.3, 1.68]
books = []
for li, z in enumerate(levels):
    p.append(tk.box('shelf', BX0, BY0, z, BX1, BY1, z + 0.03, caramel, c, bevel=0.006))
    y = BY0 + 0.05
    gap_at = random.uniform(BY0 + 0.3, BY1 - 0.45)
    while y < BY1 - 0.08:
        if abs(y - gap_at) < 0.03 and li != 2:
            y += 0.22
            continue
        w = random.uniform(0.022, 0.05)
        h = random.uniform(0.2, 0.31)
        d = random.uniform(0.16, 0.22)
        if y + w > BY1 - 0.05:
            break
        b = tk.box('book', BX1 - 0.03 - d, y, z + 0.03, BX1 - 0.03, y + w, z + 0.03 + h, random.choice(BOOKS), c, bevel=0.004, segs=2)
        if random.random() < 0.12:
            tk.rot(b, rx=random.choice((-9, 9)), pivot=(BX1 - 0.1, y + w / 2, z + 0.03))
            y += 0.02
        books.append(b)
        y += w + 0.003
tk.join(p, 'Bookcase')
tk.join(books, 'Bookcase_Books')

# ---------------- record cabinet (south wall, between hatch and hall) ----------------
c = tk.col('RecordCabinet', liv)
RX0, RX1, RY0, RY1 = 5.46, 6.14, 4.6, 5.02
p = [tk.box('carcass', RX0, RY0, 0.14, RX1, RY1, 0.72, honeyw, c, bevel=0.022),
     tk.box('open', RX0 + 0.04, RY1 - 0.3, 0.2, RX1 - 0.04, RY1 + 0.002, 0.52, tvwood, c),
     tk.box('drawer', RX0 + 0.04, RY1 - 0.005, 0.55, RX1 - 0.04, RY1 + 0.012, 0.68, white, c, bevel=0.008),
     tk.blob('knob', ((RX0 + RX1) / 2, RY1 + 0.02, 0.615), (0.018, 0.012, 0.018), brass, c, segs=10, rings=6)]
for dx in (0.07, 0.61):
    for dy in (0.07, 0.35):
        p.append(tk.cyl('leg', RX0 + dx, RY0 + dy, 0, 0.15, 0.02, 0.032, caramel, c, segs=12))
random.seed(3)
x = RX0 + 0.07
while x < RX1 - 0.1:   # record sleeves in the open shelf
    p.append(tk.box('sleeve', x, RY1 - 0.29, 0.205, x + 0.008, RY1 - 0.02, 0.5, random.choice(BOOKS), c))
    x += 0.013
tk.join(p, 'RecordCabinet')
PX, PY = (RX0 + RX1) / 2, (RY0 + RY1) / 2
p = [tk.box('deck', PX - 0.22, PY - 0.17, 0.72, PX + 0.22, PY + 0.17, 0.79, creamf, c, bevel=0.018),
     tk.cyl('arm_base', PX + 0.16, PY + 0.1, 0.79, 0.83, 0.02, 0.02, brass, c, segs=12)]
arm = tk.box('arm', PX + 0.155, PY - 0.08, 0.825, PX + 0.165, PY + 0.1, 0.835, brass, c)
tk.rot(arm, rz=-18, pivot=(PX + 0.16, PY + 0.1, 0.83))
p.append(arm)
tk.join(p, 'RecordPlayer')
p = [tk.cyl('disc', PX - 0.04, PY, 0.79, 0.798, 0.15, 0.15, vinyl, c, segs=40),
     tk.cyl('label', PX - 0.04, PY, 0.798, 0.8, 0.05, 0.05, rose, c, segs=24)]
tk.join(p, 'RecordPlayer_Disc')   # separate so Unity can spin it

# ---------------- bar counter in the hatch + three stools ----------------
c = tk.col('BarCounter', liv)
p = [tk.box('counter', 2.74, 4.2, 1.01, 5.46, 4.86, 1.06, honeyw, c, bevel=0.02),
     tk.box('apron', 2.8, 4.42, 0.93, 5.4, 4.58, 1.01, caramel, c, bevel=0.008)]
tk.join(p, 'BarCounter')
for i, x in enumerate((3.3, 4.1, 4.9)):
    y = 5.0
    p = [tk.soft('seat', x - 0.18, y - 0.18, 0.7, x + 0.18, y + 0.18, 0.78, (rose, creamf, sage)[i], c, r=0.039, puff=0.02, cuts=7),
         tk.cyl('seatbase', x, y, 0.67, 0.71, 0.17, 0.17, caramel, c, segs=28, bevel=0.008),
         tk.cyl('ring', x, y, 0.27, 0.285, 0.165, 0.165, brass, c, segs=28)]
    for k in range(4):
        a = math.radians(45 + 90 * k)
        leg = tk.cyl('leg', x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), 0, 0.69, 0.016, 0.022, caramel, c, segs=10)
        tk.rot(leg, rx=-4 * math.sin(a), ry=4 * math.cos(a))
        p.append(leg)
    tk.join(p, 'BarStool_%d' % (i + 1))

# ---------------- big floor plant (south-west corner) ----------------
c = tk.col('Plant_Big', liv)
GX, GY = 0.5, 5.15
random.seed(11)
p = [tk.cyl('pot', GX, GY, 0, 0.42, 0.17, 0.24, terracotta, c, segs=28, bevel=0.01),
     tk.cyl('rim', GX, GY, 0.4, 0.45, 0.255, 0.255, terracotta, c, segs=28, bevel=0.01),
     tk.cyl('soil', GX, GY, 0.43, 0.44, 0.23, 0.23, soil, c, segs=28)]
for k in range(11):
    a = math.radians(k * 137.5)
    hgt = 0.75 + 0.1 * k
    lean = 10 + 3.2 * k
    r = math.sin(math.radians(lean)) * hgt * 0.75
    tipx, tipy = GX + r * math.cos(a), GY + r * math.sin(a)
    tipx, tipy = max(tipx, 0.22), max(tipy, 4.72)
    stem = tk.cyl('stem', GX, GY, 0.43, 0.43 + hgt, 0.012, 0.007, leaf2, c, segs=8)
    tk.rot(stem, ry=math.degrees(math.atan2(tipx - GX, hgt)), rx=-math.degrees(math.atan2(tipy - GY, hgt)), pivot=(GX, GY, 0.43))
    p.append(stem)
    s = 0.17 + 0.012 * (10 - k)
    p.append(tk.blob('leaf', (tipx, tipy, 0.43 + hgt * 0.97), (s * 1.25, s * 0.8, 0.012), leaf if k % 3 else leaf2, c,
                     rx=random.uniform(-25, 25), ry=random.uniform(15, 40), rz=math.degrees(a), segs=14, rings=8))
tk.join(p, 'Plant_Big')

# ---------------- balcony sliding door, curtains ----------------
c = tk.col('Balcony_Door', liv)
GX0, GX1, GYc, GH = 1.0, 5.0, 10.46, 2.4
p = [tk.box('head', GX0 - 0.06, GYc - 0.07, GH - 0.02, GX1 + 0.06, GYc + 0.07, GH + 0.06, white, c, bevel=0.01),
     tk.box('sill', GX0 - 0.06, GYc - 0.08, 0, GX1 + 0.06, GYc + 0.08, 0.03, white, c, bevel=0.008)]
for x in (GX0 - 0.06, GX1):
    p.append(tk.box('jamb', x, GYc - 0.07, 0, x + 0.06, GYc + 0.07, GH, white, c, bevel=0.01))
tk.join(p, 'Balcony_DoorFrame')
for i in range(2):   # two sliding leaves; separate so the right one can slide open in Unity
    a = GX0 + i * 2.0
    yy = GYc - 0.025 + i * 0.05
    q = [tk.box('stile', a, yy - 0.02, 0.03, a + 0.06, yy + 0.02, GH - 0.02, white, c, bevel=0.006),
         tk.box('stile', a + 1.94, yy - 0.02, 0.03, a + 2.0, yy + 0.02, GH - 0.02, white, c, bevel=0.006),
         tk.box('rail', a, yy - 0.02, 0.03, a + 2.0, yy + 0.02, 0.11, white, c, bevel=0.006),
         tk.box('rail', a, yy - 0.02, GH - 0.1, a + 2.0, yy + 0.02, GH - 0.02, white, c, bevel=0.006),
         tk.box('pane', a + 0.06, yy - 0.004, 0.11, a + 1.94, yy + 0.004, GH - 0.1, glass, c)]
    tk.join(q, 'Balcony_DoorLeaf_%d' % (i + 1))
p = [tk.cyl('rod', 3.0, 10.33, 2.58, 2.6, 0.012, 0.012, brass, c, segs=10)]
rod = tk.box('rod', 0.6, 10.32, 2.585, 5.4, 10.34, 2.605, brass, c, bevel=0.006)
for x in (0.6, 5.4):
    p.append(tk.blob('finial', (x, 10.33, 2.595), (0.03, 0.03, 0.03), brass, c, segs=10, rings=6))
tk.join([rod] + p, 'Curtain_Rod')
tk.drape('Curtain_L', 0.62, 10.33, 1.45, 10.33, 0.03, 2.59, curtain, c, folds=6, amp=0.045)
tk.drape('Curtain_R', 4.55, 10.33, 5.38, 10.33, 0.03, 2.59, curtain, c, folds=6, amp=0.045)

# ---------------- ceiling lamp ----------------
c = tk.col('CeilingLamp_Living', liv)
p = [tk.cyl('rose', 4.0, 7.7, 2.97, 3.0, 0.07, 0.07, brass, c, segs=20),
     tk.cyl('cord', 4.0, 7.7, 2.62, 2.97, 0.006, 0.006, brass, c, segs=8)]
tk.join(p, 'CeilingLamp_Living')
tk.blob('CeilingLamp_Living_Shade', (4.0, 7.7, 2.5), (0.27, 0.27, 0.17), shade, c, segs=28, rings=14)

# ---------------- picture frames ----------------
c = tk.col('Frames_Living', liv)
ART = [M('art_%d' % i, h, paint=0.12, scale=9) for i, h in enumerate(['#F7C6B4', '#BFE0D0', '#FBE3A8', '#E9C2E0', '#C6DAF2'])]


def frame(name, side, u, z, w, h, art, fm):
    """Flat frame on a wall. side 'E' (x=7.92 face) or 'W' (x=0.08 face) or 'N' (y=10.42 face)."""
    t = 0.022
    if side == 'E':
        q = [tk.box('f', 7.92 - t, u - w / 2, z - h / 2, 7.92, u + w / 2, z + h / 2, fm, c, bevel=0.007),
             tk.box('a', 7.92 - t - 0.002, u - w / 2 + 0.035, z - h / 2 + 0.035, 7.92 - t, u + w / 2 - 0.035, z + h / 2 - 0.035, art, c)]
    elif side == 'W':
        q = [tk.box('f', 0.08, u - w / 2, z - h / 2, 0.08 + t, u + w / 2, z + h / 2, fm, c, bevel=0.007),
             tk.box('a', 0.08 + t, u - w / 2 + 0.035, z - h / 2 + 0.035, 0.08 + t + 0.002, u + w / 2 - 0.035, z + h / 2 - 0.035, art, c)]
    else:
        q = [tk.box('f', u - w / 2, 10.42 - t, z - h / 2, u + w / 2, 10.42, z + h / 2, fm, c, bevel=0.007),
             tk.box('a', u - w / 2 + 0.035, 10.42 - t - 0.002, z - h / 2 + 0.035, u + w / 2 - 0.035, 10.42 - t, z + h / 2 - 0.035, art, c)]
    return tk.join(q, name)


frame('Frame_E1', 'E', 5.3, 1.6, 0.5, 0.65, ART[0], caramel)
frame('Frame_E2', 'E', 5.95, 1.75, 0.36, 0.36, ART[1], white)
frame('Frame_E3', 'E', 5.93, 1.3, 0.4, 0.3, ART[2], caramel)
frame('Frame_E4', 'E', 6.5, 1.55, 0.42, 0.56, ART[3], white)
frame('Frame_W1', 'W', 5.5, 1.55, 0.6, 0.8, ART[4], caramel)
frame('Frame_W2', 'W', 9.75, 1.6, 0.55, 0.7, ART[0], white)
frame('Frame_N1', 'N', 6.2, 1.75, 0.7, 0.5, ART[2], caramel)
print('living done')
