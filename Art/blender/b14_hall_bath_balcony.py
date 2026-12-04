"""Doors and openings, hall, bathroom, balcony. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
furn = tk.col('Furniture')
for n in ('Doors', 'F_Hall', 'F_Bathroom', 'F_Balcony'):
    tk.clear(n)

white = M('paint_white', '#F6F0E8', paint=0.03)
caramel = M('wood_caramel', '#CC9367', scale=2)
honeyw = M('wood_honey', '#DA9970', scale=2)
palew = M('wood_pale', '#E8C9A8', scale=2)
doorw = M('door_cream', '#F3E3CC', paint=0.03)
doorp = M('door_blush', '#F6D6D4', paint=0.03)
frontw = M('door_front', '#B9795A', paint=0.05, scale=2)
lockedw = M('door_locked', '#7A4A55', paint=0.06, scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
apricot = M('fabric_apricot', '#F0B686', paint=0.06, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
lilac = M('fabric_lilac', '#D9C2EE', paint=0.05, scale=6)
coat = M('fabric_coat', '#C98B7A', paint=0.06, scale=5)
towel = M('fabric_towel', '#FFD9DE', paint=0.05, scale=8)
enamel = M('enamel_white', '#FBFAF7', rough=0.3, paint=0.02)
mint = M('enamel_mint', '#A6C5C3', rough=0.45, paint=0.03)
water = M('water', '#BFE6EA', rough=0.1, paint=0.02)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)
duck = M('rubber_duck', '#FFD34D', rough=0.4, paint=0.03)
orange = M('duck_beak', '#FF8A3D', rough=0.4, paint=0)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
fairy = M('fairy_light', '#FFF2D0', paint=0, emit='#FFD27A', emit_strength=14)
glass = M('glass_window', '#DDEFF5', rough=0.1, paint=0, emit='#FFF1DC', emit_strength=1.2)
deck = M('wood_deck', '#C99A72', paint=0.06, scale=2)
rail = M('rail_white', '#F3EEE8', paint=0.03)
leaf = M('plant_leaf', '#6FA36B', paint=0.1, scale=8)
leaf2 = M('plant_leaf_dark', '#4F8A5F', paint=0.1, scale=8)
terracotta = M('pot_terracotta', '#D98A62', paint=0.06)
soil = M('soil', '#5A4038', paint=0.05)
FLOWERS = [M('flower_%d' % i, h, paint=0.05) for i, h in enumerate(['#FF8899', '#FFD27A', '#F6F0E8', '#C9A0DC', '#FF6F6F'])]
BOTTLES = [M('bottle_%d' % i, h, rough=0.4, paint=0.03) for i, h in enumerate(['#FFB7C5', '#B7E0D2', '#FBE3A8', '#C9B8F0', '#F6F0E8'])]

# ---------------- doors + cased openings ----------------
c = tk.col('Doors', furn)
tk.door('Door_Bedroom', 'x', 8.0, 7.0, 8.0, 2.15, white, doorp, brass, c, hinge='a')
tk.door('Door_Bathroom', 'x', 8.0, 2.6, 3.5, 2.1, white, doorw, brass, c, hinge='b')
tk.door('Door_Locked', 'x', 8.0, 0.3, 1.2, 2.1, lockedw, lockedw, brass, c, hinge='a', panels=3)
tk.door('Door_Front', 'y', 0.04, 6.5, 7.5, 2.15, white, frontw, brass, c, hinge='a', panels=2, wall=0.1)
# keyhole plate + heart charm on the locked door (hall side)
p = [tk.box('plate', 7.968, 1.085, 0.82, 7.974, 1.135, 0.94, brass, c, bevel=0.004, segs=1),
     tk.blob('hole', (7.966, 1.11, 0.87), (0.004, 0.008, 0.012), dark, c, segs=8, rings=5),
     tk.rod('ribbon', (7.93, 1.11, 1.0), (7.935, 1.11, 0.86), 0.003, rose, c)]
for sx in (-1, 1):
    p.append(tk.blob('heart', (7.935, 1.11 + sx * 0.013, 0.845), (0.006, 0.017, 0.02), rose, c, rx=sx * 28, segs=10, rings=6))
tk.join(p, 'Door_Locked_Charm')
tk.casing('Arch_Kitchen', 'y', 4.5, 0.6, 2.2, 0, 2.4, white, c)
tk.casing('Arch_Hall', 'y', 4.5, 6.2, 7.8, 0, 2.4, white, c)
tk.casing('Hatch_Casing', 'y', 4.5, 2.8, 5.4, 1.05, 2.3, white, c)

# ---------------- hall (x 6..8, y 0..4.5) ----------------
c = tk.col('F_Hall', furn)
p = [tk.soft('mat', 6.45, 0.25, 0, 7.55, 0.95, 0.02, apricot, c, r=0.009, cuts=3),
     tk.box('mat_in', 6.55, 0.35, 0.0205, 7.45, 0.85, 0.022, creamf, c)]
tk.join(p, 'Doormat')
p = [tk.soft('runner', 6.6, 1.5, 0, 7.4, 4.1, 0.016, rose, c, r=0.007, cuts=3),
     tk.box('in', 6.7, 1.6, 0.0165, 7.3, 4.0, 0.018, creamf, c)]
tk.join(p, 'Hall_Runner')
# shoe cabinet with a lamp and key bowl
p = [tk.box('carcass', 6.08, 0.5, 0.1, 6.42, 1.7, 0.88, honeyw, c, bevel=0.018),
     tk.box('top', 6.08, 0.47, 0.88, 6.44, 1.73, 0.915, caramel, c, bevel=0.012)]
for i in range(2):
    y0 = 0.53 + 0.585 * i
    p.append(tk.box('flap', 6.42, y0, 0.14, 6.438, y0 + 0.565, 0.85, white, c, bevel=0.008))
    p.append(tk.box('pull', 6.438, y0 + 0.2, 0.74, 6.452, y0 + 0.36, 0.76, brass, c, bevel=0.005))
for y in (0.56, 1.64):
    for x in (6.13, 6.37):
        p.append(tk.cyl('leg', x, y, 0, 0.11, 0.018, 0.028, caramel, c, segs=10))
p.append(tk.cyl('bowl', 6.25, 1.45, 0.915, 0.95, 0.05, 0.085, FLOWERS[2], c, segs=20))
tk.join(p, 'ShoeCabinet')
p = [tk.cyl('base', 6.25, 0.72, 0.915, 0.94, 0.06, 0.05, brass, c, segs=20), tk.cyl('stem', 6.25, 0.72, 0.94, 1.14, 0.01, 0.01, brass, c, segs=8)]
tk.join(p, 'Hall_TableLamp')
tk.cyl('Hall_TableLamp_Shade', 6.25, 0.72, 1.1, 1.3, 0.12, 0.075, shade, c, segs=24)
# round wall mirror above the cabinet
fr = tk.cyl('Hall_Mirror_Frame', 0, 0, 0, 0.03, 0.3, 0.3, caramel, c, segs=48, bevel=0.01)
gl = tk.cyl('Hall_Mirror_Glass', 0, 0, 0.03, 0.033, 0.26, 0.26, mirror, c, segs=48)
for o in (fr, gl):
    tk.rot(o, ry=90, pivot=(0, 0, 0))
    for v in o.data.vertices:
        v.co.x += 6.08
        v.co.y += 1.15
        v.co.z += 1.55
    o.data.update()
# coat rail with a coat, a scarf and a bag
p = [tk.box('rail', 6.08, 2.0, 1.68, 6.11, 3.2, 1.78, caramel, c, bevel=0.01)]
for i in range(5):
    y = 2.12 + 0.24 * i
    p.append(tk.rod('peg', (6.11, y, 1.73), (6.19, y, 1.76), 0.012, caramel, c))
    p.append(tk.blob('pegtip', (6.19, y, 1.76), (0.018, 0.018, 0.018), caramel, c, segs=8, rings=6))
tk.join(p, 'CoatRail')
ct = tk.soft('Coat', 6.11, 2.2, 0.75, 6.25, 2.72, 1.72, coat, c, r=0.065, puff=0.02)
p = [tk.soft('scarf', 6.12, 2.78, 1.15, 6.2, 2.9, 1.76, sage, c, r=0.035, cuts=5),
     tk.soft('scarf2', 6.12, 2.87, 1.3, 6.2, 2.97, 1.76, sage, c, r=0.035, cuts=5)]
tk.join(p, 'Scarf')
p = [tk.soft('bag', 6.12, 3.02, 1.05, 6.24, 3.3, 1.36, FLOWERS[3], c, r=0.05, puff=0.02, cuts=6),
     tk.rod('strap', (6.16, 3.06, 1.34), (6.16, 3.08, 1.74), 0.006, FLOWERS[3], c), tk.rod('strap', (6.16, 3.26, 1.34), (6.16, 3.1, 1.74), 0.006, FLOWERS[3], c)]
tk.join(p, 'Bag')
# umbrella stand
p = [tk.cyl('stand', 6.25, 3.6, 0, 0.5, 0.11, 0.13, mint, c, segs=24, bevel=0.008)]
tk.join(p, 'UmbrellaStand')
u = [tk.cyl('canopy', 6.25, 3.6, 0.12, 0.8, 0.02, 0.045, rose, c, segs=12),
     tk.cyl('shaft', 6.25, 3.6, 0.8, 0.98, 0.007, 0.007, dark, c, segs=8),
     tk.blob('handle', (6.25, 3.6, 0.99), (0.02, 0.02, 0.03), caramel, c, segs=10, rings=6)]
um = tk.join(u, 'Umbrella')
tk.rot(um, rx=7, ry=5, pivot=(6.25, 3.6, 0.1))
# shoes on the mat


def shoe(name, x, y, rz, m):
    q = [tk.blob('sole', (x, y, 0.035), (0.045, 0.115, 0.018), white, c, segs=12, rings=6),
         tk.blob('toe', (x, y + 0.045, 0.06), (0.043, 0.065, 0.035), m, c, segs=12, rings=8),
         tk.blob('heel', (x, y - 0.055, 0.07), (0.04, 0.05, 0.05), m, c, segs=12, rings=8)]
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, 0))
    return o


shoe('Shoe_L', 6.65, 0.55, -6, rose)
shoe('Shoe_R', 6.77, 0.56, 5, rose)
shoe('Shoe2_L', 7.2, 0.5, 12, FLOWERS[2])
shoe('Shoe2_R', 7.33, 0.54, -4, FLOWERS[2])
p = [tk.cyl('rose', 7.0, 2.3, 2.77, 2.8, 0.1, 0.1, brass, c, segs=24)]
tk.join(p, 'Hall_CeilingLamp')
tk.blob('Hall_CeilingLamp_Shade', (7.0, 2.3, 2.7), (0.2, 0.2, 0.09), shade, c, segs=28, rings=12)

# ---------------- bathroom (x 8..13, y 1.5..4.5, h 2.6) ----------------
c = tk.col('F_Bathroom', furn)
# bathtub along the north wall, east end
tub = tk.soft('Bathtub', 11.05, 3.55, 0.0, 12.9, 4.42, 0.58, enamel, c, r=0.14, cuts=10)
cutter = tk.soft('cut', 11.15, 3.65, 0.12, 12.8, 4.32, 0.9, enamel, c, r=0.13, cuts=8)
tk.cut(tub, cutter)
for p_ in tub.data.polygons:
    p_.use_smooth = True
tk.soft('Bathtub_Water', 11.16, 3.66, 0.3, 12.79, 4.31, 0.46, water, c, r=0.07, cuts=4)
p = [tk.cyl('tap', 11.1, 3.98, 0.58, 0.74, 0.018, 0.016, steel, c, segs=12)]
sp = tk.cyl('spout', 11.1, 3.98, 0.72, 0.88, 0.014, 0.014, steel, c, segs=10)
tk.rot(sp, ry=80, pivot=(11.1, 3.98, 0.72))
p.append(sp)
for dy in (-0.1, 0.1):
    p.append(tk.blob('h', (11.1, 3.98 + dy, 0.61), (0.025, 0.025, 0.03), enamel, c, segs=10, rings=6))
tk.join(p, 'Bathtub_Tap')
# rubber duck on the tub edge
dx_, dy_ = 12.2, 3.62
p = [tk.blob('body', (dx_, dy_, 0.625), (0.055, 0.04, 0.04), duck, c), tk.blob('head', (dx_ + 0.035, dy_, 0.685), (0.03, 0.03, 0.03), duck, c),
     tk.blob('beak', (dx_ + 0.066, dy_, 0.68), (0.016, 0.014, 0.008), orange, c, segs=8, rings=5), tk.blob('tail', (dx_ - 0.05, dy_, 0.645), (0.02, 0.018, 0.015), duck, c, ry=-30, segs=8, rings=5)]
for sy in (-1, 1):
    p.append(tk.blob('eye', (dx_ + 0.052, dy_ + sy * 0.016, 0.695), (0.005, 0.004, 0.006), dark, c, segs=6, rings=4))
dk = tk.join(p, 'RubberDuck')
tk.rot(dk, rz=-140, pivot=(dx_, dy_, 0.6))
# shower curtain on a rail in front of the tub (gathered at the west end)
tk.rod('ShowerRail', (11.0, 3.5, 2.05), (12.92, 3.5, 2.05), 0.012, steel, c)
tk.drape('ShowerCurtain', 11.02, 3.5, 11.6, 3.5, 0.25, 2.04, lilac, c, folds=7, amp=0.035, n=56)
# vanity + mirror (south wall)
p = [tk.box('cab', 9.2, 1.58, 0.14, 10.3, 2.05, 0.8, mint, c, bevel=0.018),
     tk.box('top', 9.17, 1.58, 0.8, 10.33, 2.08, 0.84, enamel, c, bevel=0.012),
     tk.soft('basin', 9.5, 1.66, 0.82, 10.0, 2.0, 0.93, enamel, c, r=0.054, cuts=6)]
for i in range(2):
    x0 = 9.23 + 0.535 * i
    p.append(tk.box('door', x0, 2.05, 0.17, x0 + 0.52, 2.068, 0.77, enamel, c, bevel=0.008))
    p.append(tk.blob('knob', (x0 + (0.46 if i == 0 else 0.06), 2.08, 0.6), (0.015, 0.012, 0.015), brass, c, segs=10, rings=6))
for x in (9.26, 10.24):
    for y in (1.64, 1.99):
        p.append(tk.cyl('leg', x, y, 0, 0.15, 0.018, 0.026, palew, c, segs=10))
p.append(tk.cyl('tap', 9.75, 1.64, 0.84, 1.02, 0.014, 0.012, steel, c, segs=10))
sp = tk.cyl('spout', 9.75, 1.64, 1.0, 1.12, 0.011, 0.011, steel, c, segs=8)
tk.rot(sp, rx=-80, pivot=(9.75, 1.64, 1.0))
p.append(sp)
van = tk.join(p, 'Vanity')
bc = tk.blob('cut', (9.75, 1.83, 0.95), (0.21, 0.14, 0.09), enamel, c)
tk.cut(van, bc)
p = [tk.soft('frame', 9.35, 1.58, 1.15, 10.15, 1.61, 1.95, palew, c, r=0.014, cuts=5)]
tk.join(p, 'Bath_Mirror_Frame')
tk.box('Bath_Mirror_Glass', 9.4, 1.61, 1.2, 10.1, 1.613, 1.9, mirror, c)
random.seed(5)
p = [tk.box('shelf', 10.45, 1.58, 1.25, 11.05, 1.72, 1.275, palew, c, bevel=0.008)]
for i in range(5):
    x = 10.52 + 0.115 * i
    hh = random.uniform(0.09, 0.17)
    p.append(tk.cyl('bottle', x, 1.65, 1.275, 1.275 + hh, 0.03, 0.026, BOTTLES[i], c, segs=14, bevel=0.006))
    p.append(tk.cyl('cap', x, 1.65, 1.275 + hh, 1.275 + hh + 0.03, 0.014, 0.014, enamel, c, segs=10))
tk.join(p, 'Bath_Shelf')
p = [tk.cyl('cup', 10.15, 1.72, 0.84, 0.94, 0.032, 0.036, BOTTLES[0], c, segs=14),
     tk.rod('brush1', (10.15, 1.72, 0.86), (10.17, 1.74, 1.03), 0.005, FLOWERS[0], c), tk.rod('brush2', (10.15, 1.72, 0.86), (10.12, 1.71, 1.03), 0.005, BOTTLES[1], c),
     tk.soft('soap', 9.27, 1.86, 0.84, 9.36, 1.92, 0.865, BOTTLES[3], c, r=0.012, cuts=4)]
tk.join(p, 'Vanity_Bits')
# toilet (south wall)
TX = 11.55
p = [tk.soft('cistern', TX - 0.2, 1.58, 0.42, TX + 0.2, 1.78, 0.86, enamel, c, r=0.045, cuts=6),
     tk.soft('bowl', TX - 0.19, 1.74, 0.0, TX + 0.19, 2.28, 0.4, enamel, c, r=0.16, cuts=8),
     tk.soft('seat', TX - 0.2, 1.76, 0.39, TX + 0.2, 2.3, 0.43, enamel, c, r=0.019, cuts=6),
     tk.box('flush', TX - 0.03, 1.66, 0.86, TX + 0.03, 1.72, 0.875, steel, c, bevel=0.005)]
tk.join(p, 'Toilet')
p = [tk.rod('holder', (TX + 0.42, 1.58, 0.72), (TX + 0.42, 1.68, 0.72), 0.008, steel, c)]
roll = tk.cyl('roll', 0, 0, -0.055, 0.055, 0.05, 0.05, enamel, c, segs=20)
tk.rot(roll, ry=90, pivot=(0, 0, 0))
for v in roll.data.vertices:
    v.co += tk.Vector((TX + 0.42, 1.68, 0.72))
p.append(roll)
tk.join(p, 'ToiletRoll')
# washing machine + laundry baskets (west end of the north wall)
p = [tk.soft('body', 8.12, 3.78, 0.03, 8.76, 4.4, 0.88, enamel, c, r=0.039, cuts=6),
     tk.box('panel', 8.16, 3.765, 0.74, 8.72, 3.78, 0.85, mint, c, bevel=0.006)]
ring = tk.cyl('door', 0, 0, 0, 0.03, 0.19, 0.19, steel, c, segs=36, bevel=0.008)
gls = tk.cyl('glass', 0, 0, 0.03, 0.04, 0.14, 0.14, dark, c, segs=30)
for o in (ring, gls):
    tk.rot(o, rx=90, pivot=(0, 0, 0))
    for v in o.data.vertices:
        v.co += tk.Vector((8.44, 3.78, 0.42))
    p.append(o)
for i in range(3):
    p.append(tk.cyl('dial', 8.26 + 0.11 * i, 3.76, 0.78, 0.81, 0.018, 0.018, rose, c, segs=10))
tk.join(p, 'WashingMachine')
for i, (x, y, m) in enumerate(((9.15, 4.1, rose), (9.62, 4.14, BOTTLES[1]))):
    o = tk.cyl('LaundryBasket_%d' % (i + 1), x, y, 0, 0.42, 0.16, 0.21, m, c, segs=24, bevel=0.008)
    ct_ = tk.cyl('cut', x, y, 0.04, 0.6, 0.145, 0.195, m, c, segs=24)
    tk.cut(o, ct_)
    tk.soft('Laundry_%d' % (i + 1), x - 0.14, y - 0.14, 0.2, x + 0.14, y + 0.14, 0.46, (towel, creamf)[i], c, r=0.1, puff=0.03, cuts=6)
# towel rail (north wall) with towels, bath mat, ceiling lamp, window
p = [tk.rod('rail', (9.95, 4.36, 1.2), (10.85, 4.36, 1.2), 0.012, steel, c), tk.rod('b', (9.98, 4.42, 1.2), (9.98, 4.36, 1.2), 0.01, steel, c),
     tk.rod('b', (10.82, 4.42, 1.2), (10.82, 4.36, 1.2), 0.01, steel, c)]
tk.join(p, 'TowelRail')
tk.soft('Towel_1', 10.02, 4.33, 0.7, 10.36, 4.39, 1.22, towel, c, r=0.029, cuts=6)
tk.soft('Towel_2', 10.44, 4.33, 0.82, 10.78, 4.39, 1.22, BOTTLES[1], c, r=0.029, cuts=6)
p = [tk.soft('mat', 11.3, 2.85, 0, 12.3, 3.4, 0.025, towel, c, r=0.012, cuts=4)]
tk.join(p, 'BathMat')
tk.blob('Bath_CeilingLamp_Shade', (10.5, 3.0, 2.53), (0.22, 0.22, 0.08), shade, c, segs=28, rings=12)
tk.window('Bath_Window', 'E', 12.96, 2.5, 3.4, 1.5, 2.2, white, glass, c, mullions=0, transom=False, sill=enamel)

# ---------------- balcony (x 0..13, y 10.5..12.3) ----------------
c = tk.col('F_Balcony', furn)
planks = []
y = 10.5
i = 0
while y < 12.3 - 1e-6:
    planks.append(tk.box('plank', 0, y + 0.004, -0.1, 13, min(y + 0.146, 12.3), 0.0, deck, c, bevel=0.004, segs=1))
    y += 0.15
tk.join(planks, 'Balcony_Deck')
p = [tk.box('toprail', -0.03, 12.24, 1.02, 13.03, 12.33, 1.07, rail, c, bevel=0.015),
     tk.box('toprail', -0.03, 10.5, 1.02, 0.06, 12.33, 1.07, rail, c, bevel=0.015),
     tk.box('toprail', 12.94, 10.5, 1.02, 13.03, 12.33, 1.07, rail, c, bevel=0.015),
     tk.box('botrail', 0, 12.26, 0.08, 13, 12.31, 0.12, rail, c, bevel=0.008)]
x = 0.0
while x <= 13.001:
    big = abs((x / 1.625) - round(x / 1.625)) < 1e-6
    if big:
        p.append(tk.box('post', x - 0.04, 12.245, 0, x + 0.04, 12.325, 1.03, rail, c, bevel=0.01))
    else:
        p.append(tk.box('bal', x - 0.012, 12.273, 0.1, x + 0.012, 12.297, 1.03, rail, c))
    x = round(x + 0.125, 4)
for yy in (10.9, 11.3, 11.7, 12.1):
    for xx in (0.015, 12.985):
        p.append(tk.box('bal', xx - 0.012, yy - 0.012, 0, xx + 0.012, yy + 0.012, 1.03, rail, c))
tk.join(p, 'Balcony_Railing')
# planter boxes with flowers on the rail
random.seed(9)
for k, x0 in enumerate((1.2, 4.6, 8.2, 10.9)):
    p = [tk.box('box', x0, 12.0, 0.82, x0 + 1.3, 12.24, 1.02, terracotta, c, bevel=0.015),
         tk.box('soil', x0 + 0.03, 12.03, 1.0, x0 + 1.27, 12.21, 1.025, soil, c)]
    for j in range(16):
        fx = x0 + random.uniform(0.1, 1.2)
        fy = 12.12 + random.uniform(-0.07, 0.07)
        fh = random.uniform(0.1, 0.24)
        p.append(tk.blob('lf', (fx, fy, 1.03 + fh * 0.5), (0.055, 0.04, fh * 0.55), leaf if j % 2 else leaf2, c, rx=random.uniform(-20, 20), ry=random.uniform(-20, 20), segs=16, rings=10))
        if j % 2 == 0:
            p.append(tk.blob('fl', (fx, fy, 1.05 + fh), (0.04, 0.04, 0.03), FLOWERS[(k + j) % 5], c, segs=16, rings=10))
    tk.join(p, 'Planter_%d' % (k + 1))
# bench with cushions against the living-room wall
p = [tk.box('seat', 5.35, 10.56, 0.38, 7.55, 11.06, 0.43, palew, c, bevel=0.015),
     tk.box('back', 5.35, 10.56, 0.6, 7.55, 10.6, 0.92, palew, c, bevel=0.012)]
for x in (5.42, 6.45, 7.48):
    p.append(tk.box('leg', x - 0.03, 10.58, 0, x + 0.03, 11.02, 0.38, palew, c, bevel=0.01))
    p.append(tk.box('stile', x - 0.03, 10.56, 0.4, x + 0.03, 10.6, 0.9, palew, c, bevel=0.008))
tk.join(p, 'Balcony_Bench')
tk.soft('Balcony_BenchCushion', 5.4, 10.6, 0.43, 7.5, 11.05, 0.52, creamf, c, r=0.044, puff=0.02)
o = tk.soft('Balcony_Pillow_1', 5.55, 10.62, 0.52, 5.95, 10.74, 0.9, rose, c, r=0.055, puff=0.06, cuts=7)
tk.rot(o, rx=-14)
o = tk.soft('Balcony_Pillow_2', 6.95, 10.62, 0.52, 7.35, 10.74, 0.9, sage, c, r=0.055, puff=0.06, cuts=7)
tk.rot(o, rx=-14)
# small bistro table + two stools
BX, BY = 9.6, 11.35
p = [tk.cyl('top', BX, BY, 0.68, 0.71, 0.33, 0.33, rail, c, segs=40, bevel=0.01), tk.cyl('col', BX, BY, 0.03, 0.68, 0.022, 0.022, rail, c, segs=12),
     tk.cyl('foot', BX, BY, 0, 0.03, 0.2, 0.18, rail, c, segs=28, bevel=0.008)]
tk.join(p, 'Balcony_Table')
for i, dx in enumerate((-0.62, 0.62)):
    p = [tk.soft('seat', BX + dx - 0.17, BY - 0.17, 0.42, BX + dx + 0.17, BY + 0.17, 0.48, (rose, lilac)[i], c, r=0.029, puff=0.02, cuts=6)]
    for k in range(4):
        a = math.radians(45 + 90 * k)
        p.append(tk.cyl('leg', BX + dx + 0.13 * math.cos(a), BY + 0.13 * math.sin(a), 0, 0.43, 0.014, 0.018, rail, c, segs=8))
    tk.join(p, 'Balcony_Stool_%d' % (i + 1))
# potted plants
for k, (x, y, s) in enumerate(((0.45, 10.95, 1.0), (12.5, 10.95, 1.15), (8.4, 10.85, 0.8))):
    random.seed(30 + k)
    p = [tk.cyl('pot', x, y, 0, 0.3 * s, 0.13 * s, 0.18 * s, terracotta, c, segs=24, bevel=0.008), tk.cyl('soil', x, y, 0.3 * s, 0.31 * s, 0.165 * s, 0.165 * s, soil, c, segs=24)]
    for j in range(14):
        a = math.radians(j * 137.5)
        rr = 0.05 + 0.014 * j
        hh = (0.9 - 0.035 * j) * s
        p.append(tk.blob('lf', (x + rr * s * math.cos(a), y + rr * s * math.sin(a), 0.3 * s + hh * 0.5), (0.05 * s, 0.03 * s, hh * 0.5), leaf if j % 3 else leaf2, c,
                         rx=-math.sin(a) * (6 + j * 2.3), ry=math.cos(a) * (6 + j * 2.3), segs=8, rings=6))
    tk.join(p, 'Balcony_Plant_%d' % (k + 1))
# string lights between two poles
for x in (0.06, 12.94):
    tk.box('pole', x - 0.02, 12.26, 1.05, x + 0.02, 12.3, 2.55, rail, c)
pts = [(0.06, 12.28, 2.5), (3.28, 12.28, 2.5), (6.5, 12.28, 2.5), (9.72, 12.28, 2.5), (12.94, 12.28, 2.5)]
bulbs, wire = [], []
for (a, b) in zip(pts[:-1], pts[1:]):
    prev = None
    for i in range(11):
        t = i / 10
        q = (a[0] + (b[0] - a[0]) * t, a[1], a[2] - 0.3 * 4 * t * (1 - t))
        if prev:
            wire.append(tk.rod('w', prev, q, 0.004, dark, c, segs=5))
        if 0 < i < 10:
            bulbs.append(tk.blob('b', (q[0], q[1], q[2] - 0.04), (0.03, 0.03, 0.04), fairy, c, segs=8, rings=6))
        prev = q
tk.join(wire, 'Balcony_Lights_Wire')
tk.join(bulbs, 'Balcony_Lights_Bulbs')
print('hall/bath/balcony done')
