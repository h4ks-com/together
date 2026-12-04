"""Her bedroom. Room spans x 8..13, y 4.5..10.5, ceiling 4.2. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
furn = tk.col('Furniture')
bed = tk.col('F_Bedroom', furn)
for n in ('BedNook', 'Bedroom_Desk', 'Dresser', 'FloorNook', 'Bedroom_Storage', 'Bedroom_Windows', 'Bedroom_Lamps',
          'Bedroom_Plush', 'Bedroom_Mirror'):
    tk.clear(n)

whitep = M('paint_whitepink', '#ECDEDC', paint=0.03)
offw = M('paint_offwhite', '#E9DBD2', paint=0.03)
white = M('paint_white', '#F6F0E8', paint=0.03)
linen = M('fabric_linen_white', '#FFF9F5', paint=0.03, scale=5)
duvet = M('fabric_duvet_pink', '#FFC2CB', paint=0.05, scale=4)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
blush = M('fabric_blush', '#E1C7CC', paint=0.05, scale=5)
lilac = M('fabric_lilac', '#D9C2EE', paint=0.05, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
sheer = M('fabric_sheer', '#FFF4F2', paint=0.02, scale=4)
caramel = M('wood_caramel', '#CC9367', scale=2)
palew = M('wood_pale', '#E8C9A8', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
pcwhite = M('plastic_white', '#F4F1F4', rough=0.5, paint=0.02)
screen = M('pc_screen', '#1B1830', rough=0.25, paint=0, emit='#9FB8FF', emit_strength=1.5)
glass = M('glass_window', '#DDEFF5', rough=0.1, paint=0, emit='#FFF1DC', emit_strength=1.2)
sky = M('glass_skylight', '#EAF6FF', rough=0.1, paint=0, emit='#FFF6EA', emit_strength=2.0)
shade = M('lamp_shade_pink', '#FFE3DF', paint=0.03, emit='#FFC9A8', emit_strength=2.5)
fairy = M('fairy_light', '#FFF2D0', paint=0, emit='#FFD27A', emit_strength=14)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)
mirror.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = 1.0
bear = M('plush_bear', '#AA7744', paint=0.06, scale=9)
bearl = M('plush_bear_light', '#E9CFA8', paint=0.05, scale=9)
bunny = M('plush_bunny', '#FBEFF2', paint=0.04, scale=9)
BOOKS = [M('book_%d' % i, h, paint=0.04) for i, h in enumerate(
    ['#EE5577', '#F0B686', '#99BB77', '#66BBAA', '#F2DCC4', '#C9A0DC', '#FFCCCC', '#7FA6D9', '#E8C36A', '#B56B6B'])]

# ---------------- bed nook under the bay window ----------------
c = tk.col('BedNook', bed)
BX0, BX1, BY0, BY1 = 9.3, 11.42, 8.85, 10.4      # bed lies along the north wall, head at the west end
p = [tk.soft('base', BX0, BY0, 0.06, BX1, BY1, 0.3, whitep, c, r=0.05, cuts=5),
     tk.soft('headboard', BX0 - 0.02, BY0 - 0.02, 0.1, BX0 + 0.14, BY1, 1.12, blush, c, r=0.075, puff=0.02),
     tk.soft('footboard', BX1 - 0.1, BY0 - 0.02, 0.1, BX1 + 0.02, BY1, 0.62, whitep, c, r=0.055)]
for x in (BX0 + 0.1, BX1 - 0.1):
    for y in (BY0 + 0.1, BY1 - 0.1):
        p.append(tk.cyl('foot', x, y, 0, 0.08, 0.03, 0.04, caramel, c, segs=12))
tk.join(p, 'Bed_Frame')
tk.soft('Bed_Mattress', BX0 + 0.13, BY0 + 0.02, 0.28, BX1 - 0.1, BY1 - 0.02, 0.5, linen, c, r=0.07, puff=0.01)
p = [tk.soft('duvet', BX0 + 0.75, BY0 - 0.03, 0.44, BX1 - 0.08, BY1 - 0.01, 0.6, duvet, c, r=0.075, puff=0.045, cuts=12),
     tk.soft('fold', BX0 + 0.68, BY0 - 0.03, 0.5, BX0 + 0.98, BY1 - 0.01, 0.63, linen, c, r=0.06, puff=0.02)]
tk.join(p, 'Bed_Duvet')
pl = tk.soft('Bed_Pillow_1', BX0 + 0.17, BY0 + 0.1, 0.5, BX0 + 0.62, BY0 + 0.78, 0.66, linen, c, r=0.075, puff=0.05)
tk.rot(pl, ry=-14)
pl = tk.soft('Bed_Pillow_2', BX0 + 0.17, BY0 + 0.8, 0.5, BX0 + 0.62, BY1 - 0.07, 0.66, linen, c, r=0.075, puff=0.05)
tk.rot(pl, ry=-14)
pl = tk.soft('Bed_Cushion_Heart', BX0 + 0.5, BY0 + 0.55, 0.56, BX0 + 0.64, BY0 + 0.97, 0.94, rose, c, r=0.065, puff=0.07, cuts=7)
tk.rot(pl, ry=-24)
# window seat ledge between bed and wall is the deep sill itself
tk.box('BaySill', 9.14, 10.2, 0.44, 11.86, 10.42, 0.5, palew, c, bevel=0.015)
# towers either side frame the alcove
p = [tk.box('carcass', 8.08, 9.72, 0.06, 9.22, 10.42, 2.6, offw, c, bevel=0.045),
     tk.box('kick', 8.1, 9.75, 0, 9.2, 10.4, 0.06, caramel, c),
     tk.box('cap', 8.08, 9.68, 2.6, 9.25, 10.42, 2.66, palew, c, bevel=0.015)]
tk.join(p, 'Wardrobe')
for i in range(2):   # doors separate: they can open
    x0 = 8.1 + 0.555 * i
    q = [tk.box('door', x0, 9.7, 0.1, x0 + 0.545, 9.72, 2.57, whitep, c, bevel=0.01),
         tk.box('panel', x0 + 0.07, 9.692, 0.3, x0 + 0.475, 9.7, 2.35, offw, c, bevel=0.006, segs=2),
         tk.blob('knob', (x0 + (0.5 if i == 0 else 0.045), 9.68, 1.2), (0.028, 0.02, 0.028), brass, c, segs=10, rings=6)]
    tk.join(q, 'Wardrobe_Door_%d' % (i + 1))
TX0, TX1, TY0 = 11.5, 12.92, 9.95
p = [tk.box('side', TX0, TY0, 0, TX0 + 0.03, 10.42, 2.6, offw, c, bevel=0.008),
     tk.box('side', TX1 - 0.03, TY0, 0, TX1, 10.42, 2.6, offw, c, bevel=0.008),
     tk.box('back', TX0, 10.4, 0, TX1, 10.42, 2.6, whitep, c),
     tk.box('cap', TX0 - 0.03, TY0 - 0.04, 2.6, TX1, 10.42, 2.66, palew, c, bevel=0.015),
     tk.box('base', TX0, TY0 - 0.02, 0, TX1, 10.42, 0.62, offw, c, bevel=0.012)]
for i in range(2):
    x0 = TX0 + 0.04 + 0.675 * i
    p.append(tk.box('drawer', x0, TY0 - 0.04, 0.08, x0 + 0.66, TY0 - 0.02, 0.58, whitep, c, bevel=0.01))
    p.append(tk.blob('knob', (x0 + 0.33, TY0 - 0.05, 0.36), (0.028, 0.02, 0.028), brass, c, segs=10, rings=6))
random.seed(21)
books = []
for z in (0.62, 1.05, 1.48, 1.9, 2.28):
    p.append(tk.box('shelf', TX0, TY0, z, TX1, 10.42, z + 0.028, offw, c, bevel=0.006))
    if z > 2.2:
        continue
    x = TX0 + 0.05
    stop = random.uniform(TX0 + 0.5, TX1 - 0.25)
    while x < stop:
        w = random.uniform(0.022, 0.045)
        h = random.uniform(0.19, 0.3)
        books.append(tk.box('book', x, 10.4 - random.uniform(0.16, 0.21), z + 0.028, x + w, 10.4, z + 0.028 + h, random.choice(BOOKS), c, bevel=0.004, segs=2))
        x += w + 0.003
tk.join(p, 'ShelfTower')
tk.join(books, 'ShelfTower_Books')
# valance across the alcove + sheer curtains gathered at the sides + fairy lights
p = [tk.box('valance', 9.22, 9.68, 2.5, 11.5, 9.74, 2.66, palew, c, bevel=0.015)]
tk.join(p, 'BedNook_Valance')
tk.drape('BedNook_Sheer_L', 9.24, 9.7, 9.56, 9.7, 0.05, 2.5, sheer, c, folds=5, amp=0.035, n=40)
tk.drape('BedNook_Sheer_R', 11.16, 9.7, 11.48, 9.7, 0.05, 2.5, sheer, c, folds=5, amp=0.035, n=40)


def fairy_string(name, pts, n, sag):
    """Fairy lights hung in swags between the given points. Bulbs are one object, the wire another."""
    bulbs, wire = [], []
    for (a, b) in zip(pts[:-1], pts[1:]):
        prev = None
        for i in range(n + 1):
            t = i / n
            x = a[0] + (b[0] - a[0]) * t
            y = a[1] + (b[1] - a[1]) * t
            z = a[2] + (b[2] - a[2]) * t - sag * 4 * t * (1 - t)
            if prev:
                wire.append(tk.rod('w', prev, (x, y, z), 0.003, dark, c, segs=5))
            if 0 < i < n or (a is pts[0] and i == 0):
                bulbs.append(tk.blob('b', (x, y, z - 0.02), (0.014, 0.014, 0.02), fairy, c, segs=8, rings=6))
            prev = (x, y, z)
    tk.join(wire, name + '_Wire')
    return tk.join(bulbs, name + '_Bulbs')


fairy_string('FairyLights_Nook', [(9.25, 9.66, 2.5), (9.8, 9.66, 2.5), (10.36, 9.66, 2.5), (10.92, 9.66, 2.5), (11.48, 9.66, 2.5)], 7, 0.16)
fairy_string('FairyLights_Wall', [(8.1, 4.62, 2.7), (9.4, 4.62, 2.75), (10.7, 4.62, 2.7), (12.0, 4.62, 2.75), (12.9, 4.62, 2.7)], 9, 0.22)

# ---------------- desk + PC (east wall, under the east window) ----------------
c = tk.col('Bedroom_Desk', bed)
p = [tk.box('top', 12.25, 6.3, 0.72, 12.92, 8.1, 0.76, whitep, c, bevel=0.014),
     tk.box('drawers', 12.3, 6.34, 0.1, 12.9, 6.84, 0.72, whitep, c, bevel=0.012),
     tk.box('leg', 12.3, 8.02, 0, 12.34, 8.06, 0.72, palew, c, bevel=0.006),
     tk.box('leg', 12.86, 8.02, 0, 12.9, 8.06, 0.72, palew, c, bevel=0.006)]
for i in range(3):
    z = 0.14 + 0.19 * i
    p.append(tk.box('drawer', 12.28, 6.36, z, 12.3, 6.82, z + 0.17, offw, c, bevel=0.008))
    p.append(tk.blob('knob', (12.27, 6.59, z + 0.085), (0.018, 0.026, 0.026), brass, c, segs=10, rings=6))
tk.join(p, 'Desk')
p = [tk.box('stand', 12.6, 7.14, 0.76, 12.76, 7.36, 0.775, pcwhite, c, bevel=0.006),
     tk.box('neck', 12.69, 7.22, 0.775, 12.72, 7.28, 0.93, pcwhite, c, bevel=0.006),
     tk.box('bezel', 12.66, 6.9, 0.88, 12.695, 7.6, 1.3, pcwhite, c, bevel=0.012)]
tk.join(p, 'PC_Monitor')
tk.box('PC_Screen', 12.657, 6.925, 0.905, 12.66, 7.575, 1.275, screen, c)
p = [tk.box('tower', 12.5, 7.72, 0.76, 12.88, 7.94, 1.2, pcwhite, c, bevel=0.018),
     tk.box('glow', 12.497, 7.76, 0.8, 12.5, 7.78, 1.16, rose, c),
     tk.box('keyboard', 12.36, 7.0, 0.76, 12.5, 7.44, 0.778, pcwhite, c, bevel=0.006),
     tk.blob('mouse', (12.43, 7.56, 0.775), (0.05, 0.032, 0.02), rose, c, segs=12, rings=8),
     tk.box('mousemat', 12.34, 7.47, 0.76, 12.52, 7.66, 0.763, lilac, c)]
tk.join(p, 'PC_Tower_Keyboard')
# desk lamp
p = [tk.cyl('base', 12.72, 6.5, 0.76, 0.78, 0.07, 0.06, rose, c, segs=20, bevel=0.005),
     tk.cyl('stem', 12.72, 6.5, 0.78, 1.08, 0.008, 0.008, brass, c, segs=8)]
tk.join(p, 'DeskLamp')
tk.cyl('DeskLamp_Shade', 12.72, 6.5, 1.04, 1.2, 0.1, 0.06, shade, c, segs=24)
# desk chair (rounded, on a star base)
CX, CY = 11.75, 7.2
p = [tk.soft('seat', CX - 0.23, CY - 0.23, 0.42, CX + 0.23, CY + 0.23, 0.52, rose, c, r=0.049, puff=0.025, cuts=7),
     tk.soft('back', CX - 0.27, CY - 0.2, 0.56, CX - 0.19, CY + 0.2, 1.0, rose, c, r=0.039, puff=0.02, cuts=7),
     tk.cyl('column', CX, CY, 0.1, 0.43, 0.025, 0.025, pcwhite, c, segs=12),
     tk.box('spine', CX - 0.25, CY - 0.03, 0.44, CX - 0.21, CY + 0.03, 0.62, pcwhite, c, bevel=0.01)]
for k in range(5):
    a = math.radians(72 * k + 18)
    arm = tk.box('star', CX, CY - 0.02, 0.07, CX + 0.28, CY + 0.02, 0.1, pcwhite, c, bevel=0.008)
    tk.rot(arm, rz=math.degrees(a), pivot=(CX, CY, 0.08))
    p.append(arm)
    p.append(tk.blob('castor', (CX + 0.27 * math.cos(a), CY + 0.27 * math.sin(a), 0.035), (0.035, 0.035, 0.035), dark, c, segs=10, rings=6))
ch = tk.join(p, 'DeskChair')
tk.rot(ch, rz=-160, pivot=(CX, CY, 0))

# ---------------- dressing table (south wall) ----------------
c = tk.col('Dresser', bed)
p = [tk.box('top', 11.15, 4.58, 0.7, 12.45, 5.08, 0.74, whitep, c, bevel=0.014),
     tk.box('drawer', 11.2, 4.62, 0.56, 12.4, 5.06, 0.7, offw, c, bevel=0.01)]
for x in (11.22, 12.38):
    for y in (4.64, 5.02):
        p.append(tk.cyl('leg', x, y, 0, 0.57, 0.016, 0.024, palew, c, segs=10))
for x in (11.5, 12.1):
    p.append(tk.blob('knob', (x, 5.07, 0.63), (0.026, 0.018, 0.026), brass, c, segs=10, rings=6))
tk.join(p, 'DressingTable')
fr = tk.cyl('DressingMirror_Frame', 0, 0, 0, 0.03, 0.36, 0.36, palew, c, segs=48, bevel=0.01)
gl = tk.cyl('DressingMirror_Glass', 0, 0, 0.03, 0.033, 0.32, 0.32, mirror, c, segs=48)
for o in (fr, gl):
    tk.rot(o, rx=-90, pivot=(0, 0, 0))
    for v in o.data.vertices:
        v.co.x += 11.8
        v.co.y += 4.585
        v.co.z += 1.25
    o.data.update()
tk.box('DressingMirror_Stem', 11.77, 4.59, 0.74, 11.83, 4.62, 0.95, palew, c, bevel=0.006)
p = [tk.soft('seat', 11.6, 5.3, 0.38, 12.0, 5.66, 0.48, rose, c, r=0.049, puff=0.025, cuts=6)]
for x in (11.65, 11.95):
    for y in (5.35, 5.61):
        p.append(tk.cyl('leg', x, y, 0, 0.39, 0.014, 0.02, palew, c, segs=10))
tk.join(p, 'DressingStool')

# ---------------- floor nook: round rug, low game table, floor cushions ----------------
c = tk.col('FloorNook', bed)
NX, NY = 9.55, 5.95
p = [tk.cyl('rug', NX, NY, 0, 0.018, 1.1, 1.1, rose, c, segs=64),
     tk.cyl('rug_in', NX, NY, 0.018, 0.02, 0.95, 0.95, duvet, c, segs=64),
     tk.cyl('rug_dot', NX, NY, 0.02, 0.022, 0.55, 0.55, rose, c, segs=48)]
tk.join(p, 'Rug_FloorNook')
p = [tk.soft('top', NX - 0.5, NY - 0.33, 0.3, NX + 0.5, NY + 0.33, 0.35, palew, c, r=0.024, cuts=6)]
for dx in (-0.4, 0.4):
    for dy in (-0.24, 0.24):
        p.append(tk.cyl('leg', NX + dx, NY + dy, 0.02, 0.31, 0.02, 0.03, palew, c, segs=12))
tk.join(p, 'LowTable')
for i, (dx, dy, m) in enumerate(((0, -0.72, lilac), (0, 0.72, creamf), (-0.85, 0, duvet), (0.85, 0, lilac))):
    o = tk.soft('FloorCushion_%d' % (i + 1), NX + dx - 0.25, NY + dy - 0.25, 0.02, NX + dx + 0.25, NY + dy + 0.25, 0.13, m, c, r=0.054, puff=0.04, cuts=7)
    tk.rot(o, rz=(11, -8, 6, -13)[i])
# rug beside the bed
p = [tk.soft('rug', 9.5, 7.35, 0, 11.5, 8.6, 0.018, blush, c, r=0.009, cuts=3),
     tk.box('in', 9.62, 7.47, 0.0185, 11.38, 8.48, 0.02, linen, c)]
tk.join(p, 'Rug_Bedside')

# ---------------- chest of drawers (west wall, north of the door) ----------------
c = tk.col('Bedroom_Storage', bed)
p = [tk.box('carcass', 8.08, 8.3, 0.1, 8.58, 9.45, 0.95, whitep, c, bevel=0.04),
     tk.box('top', 8.08, 8.27, 0.95, 8.6, 9.48, 0.985, palew, c, bevel=0.012)]
for y in (8.36, 9.39):
    for x in (8.14, 8.52):
        p.append(tk.cyl('leg', x, y, 0, 0.11, 0.018, 0.028, palew, c, segs=10))
for i in range(3):
    z = 0.14 + 0.27 * i
    p.append(tk.box('drawer', 8.58, 8.33, z, 8.6, 9.42, z + 0.25, offw, c, bevel=0.009))
    for y in (8.6, 9.15):
        p.append(tk.blob('knob', (8.61, y, z + 0.125), (0.018, 0.026, 0.026), brass, c, segs=10, rings=6))
tk.join(p, 'ChestOfDrawers')

# ---------------- windows, skylight ----------------
c = tk.col('Bedroom_Windows', bed)
tk.window('Bedroom_BayWindow', 'N', 10.46, 9.2, 11.8, 0.5, 2.5, white, glass, c, mullions=2)
tk.window('Bedroom_Window_E', 'E', 12.96, 6.5, 7.9, 0.8, 2.4, white, glass, c, mullions=1, sill=palew)
tk.drape('Bedroom_Curtain_E1', 12.84, 6.38, 12.84, 6.78, 0.75, 2.5, duvet, c, folds=4, amp=0.03, n=32)
tk.drape('Bedroom_Curtain_E2', 12.84, 7.62, 12.84, 8.02, 0.75, 2.5, duvet, c, folds=4, amp=0.03, n=32)
tk.box('Bedroom_CurtainRod_E', 12.83, 6.3, 2.5, 12.85, 8.1, 2.52, brass, c, bevel=0.006)
p = [tk.box('f', 9.7, 6.7, 3.54, 11.5, 6.78, 3.6, white, c, bevel=0.01), tk.box('f', 9.7, 8.22, 3.54, 11.5, 8.3, 3.6, white, c, bevel=0.01),
     tk.box('f', 9.7, 6.7, 3.54, 9.78, 8.3, 3.6, white, c, bevel=0.01), tk.box('f', 11.42, 6.7, 3.54, 11.5, 8.3, 3.6, white, c, bevel=0.01),
     tk.box('m', 10.58, 6.7, 3.55, 10.62, 8.3, 3.6, white, c)]
tk.join(p, 'Skylight_Frame')
tk.box('Skylight_Glass', 9.78, 6.78, 3.585, 11.42, 8.22, 3.595, sky, c)

# ---------------- pendants on long drops ----------------
c = tk.col('Bedroom_Lamps', bed)
for i, (x, y, z) in enumerate(((NX, NY, 2.2), (12.0, 5.6, 2.5))):
    p = [tk.cyl('rose', x, y, 3.57, 3.6, 0.06, 0.06, brass, c, segs=20),
         tk.cyl('cord', x, y, z + 0.2, 3.57, 0.006, 0.006, dark, c, segs=8)]
    tk.join(p, 'Bedroom_Pendant_%d' % (i + 1))
    tk.blob('Bedroom_Pendant_%d_Shade' % (i + 1), (x, y, z), (0.24, 0.24, 0.22), shade, c, segs=28, rings=14)

# ---------------- plushies ----------------
c = tk.col('Bedroom_Plush', bed)


def plush(name, x, y, z, s, body, accent, ears='round', rz=0):
    q = [tk.blob('body', (x, y, z + 0.11 * s), (0.1 * s, 0.09 * s, 0.12 * s), body, c),
         tk.blob('head', (x, y - 0.01 * s, z + 0.29 * s), (0.095 * s, 0.09 * s, 0.085 * s), body, c),
         tk.blob('snout', (x, y - 0.085 * s, z + 0.27 * s), (0.04 * s, 0.03 * s, 0.03 * s), accent, c, segs=10, rings=6),
         tk.blob('nose', (x, y - 0.112 * s, z + 0.28 * s), (0.012 * s, 0.008 * s, 0.009 * s), dark, c, segs=8, rings=5),
         tk.blob('belly', (x, y - 0.062 * s, z + 0.11 * s), (0.06 * s, 0.035 * s, 0.075 * s), accent, c, segs=12, rings=8)]
    for sx in (-1, 1):
        q.append(tk.blob('eye', (x + sx * 0.038 * s, y - 0.082 * s, z + 0.31 * s), (0.01 * s, 0.007 * s, 0.012 * s), dark, c, segs=8, rings=5))
        if ears == 'round':
            q.append(tk.blob('ear', (x + sx * 0.07 * s, y, z + 0.365 * s), (0.035 * s, 0.02 * s, 0.035 * s), body, c, segs=10, rings=6))
        else:
            q.append(tk.blob('ear', (x + sx * 0.04 * s, y + 0.01 * s, z + 0.44 * s), (0.022 * s, 0.016 * s, 0.09 * s), body, c, ry=sx * 10, segs=10, rings=8))
        q.append(tk.blob('arm', (x + sx * 0.1 * s, y - 0.03 * s, z + 0.15 * s), (0.035 * s, 0.035 * s, 0.07 * s), body, c, ry=sx * -28, segs=10, rings=6))
        q.append(tk.blob('leg', (x + sx * 0.06 * s, y - 0.09 * s, z + 0.035 * s), (0.04 * s, 0.07 * s, 0.038 * s), body, c, rz=sx * 14, segs=10, rings=6))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


plush('Plush_Bear', 10.9, 10.3, 0.5, 1.25, bear, bearl, rz=165)
plush('Plush_Bunny', 10.45, 10.31, 0.5, 1.0, bunny, duvet, ears='long', rz=195)
plush('Plush_Bear_Small', 9.75, 10.31, 0.5, 0.7, bearl, linen, rz=170)
plush('Plush_Bunny_Shelf', 12.3, 10.2, 1.93, 0.75, lilac, linen, ears='long', rz=180)

# ---------------- standing mirror ----------------
c = tk.col('Bedroom_Mirror', bed)
MX, MY = 10.45, 4.75
p = [tk.soft('frame', MX - 0.3, MY - 0.02, 0.12, MX + 0.3, MY + 0.02, 1.82, palew, c, r=0.019, cuts=5),
     tk.box('foot', MX - 0.3, MY - 0.2, 0, MX - 0.26, MY + 0.2, 0.04, palew, c, bevel=0.01),
     tk.box('foot', MX + 0.26, MY - 0.2, 0, MX + 0.3, MY + 0.2, 0.04, palew, c, bevel=0.01),
     tk.box('post', MX - 0.3, MY - 0.02, 0, MX - 0.26, MY + 0.02, 0.2, palew, c), tk.box('post', MX + 0.26, MY - 0.02, 0, MX + 0.3, MY + 0.02, 0.2, palew, c)]
fr = tk.join(p, 'StandingMirror')
gl = tk.box('StandingMirror_Glass', MX - 0.25, MY + 0.02, 0.18, MX + 0.25, MY + 0.023, 1.76, mirror, c)
tk.group_rot([fr, gl], 0, (MX, MY, 0))
print('bedroom done')
