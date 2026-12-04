"""Kitchen-diner furniture and dressing. Room spans x 0..6, y 0..4.5. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
furn = tk.col('Furniture')
kit = tk.col('F_Kitchen', furn)
for n in ('Kitchen_Counters', 'Fridge', 'Dining', 'Kitchen_Windows', 'Kitchen_Pantry', 'Kitchen_Lamps'):
    tk.clear(n)

caramel = M('wood_caramel', '#CC9367', scale=2)
honeyw = M('wood_honey', '#DA9970', scale=2)
cabc = M('cab_cream', '#F4E7D3', paint=0.03)
cabw = M('cab_caramel', '#D7BB9E', paint=0.04)
white = M('paint_white', '#F6F0E8', paint=0.03)
mint = M('enamel_mint', '#A6C5C3', rough=0.45, paint=0.03)
teal = M('enamel_teal', '#66BBAA', rough=0.45, paint=0.03)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
pinkc = M('paint_pink', '#FFCCCC', paint=0.04)
peach = M('paint_peach', '#FFAAAA', paint=0.04)
apricot = M('fabric_apricot', '#F0B686', paint=0.06, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
gingham = M('fabric_gingham', '#F7B7B0', paint=0.05, scale=7)
glass = M('glass_window', '#DDEFF5', rough=0.1, paint=0, emit='#FFF1DC', emit_strength=1.2)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
tilew = M('tile_splash', '#FBF3E6', rough=0.4, paint=0.03, scale=14)

# ---------------- counters ----------------
c = tk.col('Kitchen_Counters', kit)
CH = 0.9


def shaker(face, a, b, d, z0, z1):
    """Raised frame on a cabinet door (frame-and-panel look). a..b along the run, d = the door's outer face."""
    w, t = 0.045, 0.006
    out = []
    for (u0, u1, za, zb) in ((a, b, z0, z0 + w), (a, b, z1 - w, z1), (a, a + w, z0, z1), (b - w, b, z0, z1)):
        if face == '+y':
            out.append(tk.box('frame', u0, d, za, u1, d + t, zb, cabc, c, bevel=0.002, segs=1))
        elif face == '-y':
            out.append(tk.box('frame', u0, d - t, za, u1, d, zb, cabc, c, bevel=0.002, segs=1))
        else:
            out.append(tk.box('frame', d, u0, za, d + t, u1, zb, cabc, c, bevel=0.002, segs=1))
    return out


def cab_run(name, x0, x1, y0, y1, face, doors, top=True, z0=0.1, z1=CH, door_mat=cabc, top_mat=honeyw):
    """Run of cabinets. face: '+y', '-y' or '+x' = the side the doors are on. doors = list of widths (fractions)."""
    p = [tk.box('carcass', x0, y0, z0, x1, y1, z1, cabw, c, bevel=0.028, segs=3)]
    if z0 > 0.05 and z0 < 0.2:
        p.append(tk.box('kick', x0 + 0.03, y0 + 0.03, 0, x1 - 0.03, y1 - 0.03, z0, dark, c))
    along = (x1 - x0) if face in ('+y', '-y') else (y1 - y0)
    u = 0.0
    tot = sum(doors)
    for i, w in enumerate(doors):
        w = along * w / tot
        a, b = u + 0.012, u + w - 0.012
        zc = (z0 + z1) / 2
        if face == '+y':
            p.append(tk.box('door', x0 + a, y1, z0 + 0.02, x0 + b, y1 + 0.02, z1 - 0.03, door_mat, c, bevel=0.009))
            p += shaker('+y', x0 + a, x0 + b, y1 + 0.02, z0 + 0.02, z1 - 0.03)
            p.append(tk.blob('knob', (x0 + (b if i % 2 == 0 else a) - (0.05 if i % 2 == 0 else -0.05), y1 + 0.03, z1 - 0.12), (0.026, 0.018, 0.026), brass, c, segs=10, rings=6))
        elif face == '-y':
            p.append(tk.box('door', x0 + a, y0 - 0.02, z0 + 0.02, x0 + b, y0, z1 - 0.03, door_mat, c, bevel=0.009))
            p += shaker('-y', x0 + a, x0 + b, y0 - 0.02, z0 + 0.02, z1 - 0.03)
            p.append(tk.blob('knob', (x0 + (b if i % 2 == 0 else a) - (0.05 if i % 2 == 0 else -0.05), y0 - 0.03, z1 - 0.12), (0.026, 0.018, 0.026), brass, c, segs=10, rings=6))
        else:
            p.append(tk.box('door', x1, y0 + a, z0 + 0.02, x1 + 0.02, y0 + b, z1 - 0.03, door_mat, c, bevel=0.009))
            p += shaker('+x', y0 + a, y0 + b, x1 + 0.02, z0 + 0.02, z1 - 0.03)
            p.append(tk.blob('knob', (x1 + 0.03, y0 + (b if i % 2 == 0 else a) - (0.05 if i % 2 == 0 else -0.05), z1 - 0.12), (0.018, 0.026, 0.026), brass, c, segs=10, rings=6))
        u += w
    if top:
        e = 0.025
        p.append(tk.box('worktop', x0 - (0 if face != '-y' else 0), y0 - (e if face == '-y' else 0), z1,
                        x1 + (e if face == '+x' else 0), y1 + (e if face == '+y' else 0), z1 + 0.04, top_mat, c, bevel=0.012))
    return tk.join(p, name)


# south wall run (sink under the south window), stove gap at x 4.0..4.62
cab_run('Counter_S_left', 0.7, 4.0, 0.08, 0.68, '+y', [1, 1, 1.2, 1.2, 1, 1])
cab_run('Counter_S_right', 4.62, 5.18, 0.08, 0.68, '+y', [1])
# west wall low cabinets under the window
cab_run('Counter_W', 0.08, 0.6, 0.95, 3.45, '+x', [1, 1, 1, 1], z1=0.82)
# under the hatch, kitchen side (the worktop is the bar counter itself)
cab_run('Counter_Hatch', 2.82, 5.38, 4.0, 4.42, '-y', [1, 1, 1, 1], top=False, z1=1.01)
# wall cabinets
cab_run('WallCab_L', 0.7, 1.9, 0.08, 0.42, '+y', [1, 1], top=False, z0=1.5, z1=2.25)
cab_run('WallCab_R', 4.7, 5.18, 0.08, 0.42, '+y', [1], top=False, z0=1.5, z1=2.25)
# tiled splashback strip
tk.box('Splashback', 0.7, 0.08, 0.94, 5.18, 0.095, 1.5, tilew, c)

# sink + tap
p = [tk.box('basin', 2.35, 0.2, 0.86, 3.25, 0.58, 0.945, steel, c, bevel=0.02),
     tk.box('basin_in', 2.4, 0.25, 0.9, 3.2, 0.53, 0.947, dark, c),
     tk.cyl('tap', 2.8, 0.16, 0.94, 1.2, 0.016, 0.014, steel, c, segs=12)]
sp = tk.cyl('spout', 2.8, 0.16, 1.18, 1.36, 0.012, 0.012, steel, c, segs=10)
tk.rot(sp, rx=-75, pivot=(2.8, 0.16, 1.18))
p.append(sp)
for dx in (-0.09, 0.09):
    p.append(tk.blob('handle', (2.8 + dx, 0.16, 0.975), (0.025, 0.025, 0.03), white, c, segs=10, rings=6))
tk.join(p, 'Sink')

# stove + hood
p = [tk.box('stove', 4.01, 0.08, 0, 4.61, 0.7, 0.93, white, c, bevel=0.02),
     tk.box('oven_glass', 4.08, 0.7, 0.2, 4.54, 0.708, 0.62, dark, c, bevel=0.003, segs=1),
     tk.box('oven_handle', 4.1, 0.71, 0.68, 4.52, 0.735, 0.705, steel, c, bevel=0.008),
     tk.box('hob', 4.03, 0.1, 0.93, 4.59, 0.68, 0.94, dark, c)]
for dx in (0.15, 0.45):
    for dy in (0.17, 0.44):
        p.append(tk.cyl('burner', 4.01 + dx, 0.08 + dy, 0.94, 0.955, 0.085, 0.085, steel, c, segs=20))
for i in range(4):
    p.append(tk.cyl('dial', 4.12 + 0.12 * i, 0.72, 0.8, 0.83, 0.02, 0.02, peach, c, segs=12))
tk.join(p, 'Stove')
p = [tk.box('hood', 3.98, 0.08, 1.6, 4.64, 0.6, 1.72, mint, c, bevel=0.02),
     tk.box('flue', 4.16, 0.08, 1.72, 4.46, 0.36, 3.0, mint, c, bevel=0.015)]
tk.join(p, 'Hood')

# ---------------- fridge (south-east corner) ----------------
c = tk.col('Fridge', kit)
FX0, FX1, FY0, FY1 = 5.22, 5.9, 0.1, 0.76
p = [tk.soft('body', FX0, FY0, 0.03, FX1, FY1, 1.92, mint, c, r=0.055, cuts=6),
     tk.box('feet', FX0 + 0.05, FY0 + 0.05, 0, FX1 - 0.05, FY1 - 0.05, 0.04, dark, c)]
tk.join(p, 'Fridge')
tk.soft('Fridge_Door_Top', FX0 + 0.01, FY1 - 0.02, 1.33, FX1 - 0.01, FY1 + 0.05, 1.91, mint, c, r=0.03, cuts=5)
tk.soft('Fridge_Door_Bottom', FX0 + 0.01, FY1 - 0.02, 0.06, FX1 - 0.01, FY1 + 0.05, 1.31, mint, c, r=0.03, cuts=5)
p = [tk.box('h1', FX0 + 0.06, FY1 + 0.05, 1.4, FX0 + 0.09, FY1 + 0.085, 1.7, teal, c, bevel=0.01),
     tk.box('h2', FX0 + 0.06, FY1 + 0.05, 0.9, FX0 + 0.09, FY1 + 0.085, 1.24, teal, c, bevel=0.01),
     tk.blob('magnet1', (FX0 + 0.45, FY1 + 0.052, 1.62), (0.03, 0.006, 0.03), peach, c, segs=10, rings=6),
     tk.blob('magnet2', (FX0 + 0.36, FY1 + 0.052, 1.5), (0.025, 0.006, 0.025), brass, c, segs=10, rings=6),
     tk.box('note', FX0 + 0.4, FY1 + 0.051, 1.38, FX0 + 0.54, FY1 + 0.053, 1.52, white, c)]
tk.join(p, 'Fridge_Trim')

# ---------------- dining set: round table for five ----------------
c = tk.col('Dining', kit)
DX, DY = 2.55, 2.4
p = [tk.cyl('rug', DX, DY, 0, 0.016, 1.55, 1.55, apricot, c, segs=64),
     tk.cyl('rug_in', DX, DY, 0.016, 0.018, 1.38, 1.38, creamf, c, segs=64)]
tk.join(p, 'Rug_Dining')
p = [tk.cyl('top', DX, DY, 0.72, 0.76, 0.68, 0.68, honeyw, c, segs=56, bevel=0.014),
     tk.cyl('apron', DX, DY, 0.65, 0.72, 0.56, 0.56, caramel, c, segs=40),
     tk.cyl('column', DX, DY, 0.08, 0.66, 0.09, 0.06, caramel, c, segs=20),
     tk.cyl('foot', DX, DY, 0, 0.08, 0.34, 0.2, caramel, c, segs=32, bevel=0.012)]
tk.join(p, 'DiningTable')
p = [tk.cyl('runner', DX, DY, 0.761, 0.764, 0.3, 0.3, gingham, c, segs=40)]
tk.join(p, 'DiningTable_Mat')


def chair(name, ang, seat_mat):
    """Chair facing the table centre from angle `ang` (degrees)."""
    a = math.radians(ang)
    cx, cy = DX + 1.0 * math.cos(a), DY + 1.0 * math.sin(a)
    q = [tk.soft('seat', cx - 0.22, cy - 0.22, 0.42, cx + 0.22, cy + 0.22, 0.54, seat_mat, c, r=0.055, puff=0.035, cuts=7),
         tk.box('frame', cx - 0.2, cy - 0.2, 0.39, cx + 0.2, cy + 0.2, 0.43, caramel, c, bevel=0.012)]
    for dx in (-0.17, 0.17):
        q.append(tk.cyl('leg_f', cx + dx, cy - 0.17, 0, 0.4, 0.024, 0.034, caramel, c, segs=12))
        post = tk.cyl('leg_b', cx + dx, cy + 0.18, 0, 0.9, 0.024, 0.03, caramel, c, segs=12)
        q.append(post)
    q.append(tk.soft('backrest', cx - 0.22, cy + 0.135, 0.6, cx + 0.22, cy + 0.225, 0.98, seat_mat, c, r=0.044, puff=0.02, cuts=7))
    q.append(tk.box('rail', cx - 0.17, cy + 0.165, 0.56, cx + 0.17, cy + 0.195, 0.6, caramel, c, bevel=0.008))
    o = tk.join(q, name)
    tk.rot(o, rz=ang - 90, pivot=(cx, cy, 0))   # built with its back toward +y; turn the back away from the table
    return o


for i, (ang, m) in enumerate(zip((18, 90, 162, 234, 306), (pinkc, peach, creamf, pinkc, peach))):
    chair('DiningChair_%d' % (i + 1), ang, m)

# ---------------- windows + short curtains ----------------
c = tk.col('Kitchen_Windows', kit)
tk.window('Kitchen_Window_W', 'W', 0.04, 1.2, 3.2, 1.05, 2.4, white, glass, c, mullions=1, sill=honeyw)
tk.window('Kitchen_Window_S', 'S', 0.04, 2.0, 3.6, 1.05, 2.4, white, glass, c, mullions=1, sill=honeyw)
tk.drape('Kitchen_Curtain_W1', 0.16, 1.12, 0.16, 1.62, 1.75, 2.48, gingham, c, folds=4, amp=0.03, n=32)
tk.drape('Kitchen_Curtain_W2', 0.16, 2.78, 0.16, 3.28, 1.75, 2.48, gingham, c, folds=4, amp=0.03, n=32)
tk.drape('Kitchen_Curtain_S1', 1.92, 0.16, 2.36, 0.16, 1.75, 2.48, gingham, c, folds=4, amp=0.03, n=32)
tk.drape('Kitchen_Curtain_S2', 3.24, 0.16, 3.68, 0.16, 1.75, 2.48, gingham, c, folds=4, amp=0.03, n=32)
p = [tk.box('rodW', 0.15, 1.05, 2.48, 0.17, 3.35, 2.5, brass, c, bevel=0.006),
     tk.box('rodS', 1.85, 0.15, 2.48, 3.75, 0.17, 2.5, brass, c, bevel=0.006)]
tk.join(p, 'Kitchen_CurtainRods')

# ---------------- pantry cupboard + wall clock (east wall) ----------------
c = tk.col('Kitchen_Pantry', kit)
p = [tk.box('carcass', 5.48, 1.9, 0.08, 5.92, 3.1, 2.2, cabw, c, bevel=0.015),
     tk.box('kick', 5.5, 1.93, 0, 5.92, 3.07, 0.08, dark, c),
     tk.box('cap', 5.45, 1.87, 2.2, 5.92, 3.13, 2.25, caramel, c, bevel=0.012)]
for i in range(2):
    y0 = 1.92 + 0.59 * i
    p.append(tk.box('door', 5.46, y0, 0.12, 5.48, y0 + 0.57, 2.17, cabc, c, bevel=0.009))
    p.append(tk.blob('knob', (5.45, y0 + (0.5 if i == 0 else 0.07), 1.1), (0.018, 0.026, 0.026), brass, c, segs=10, rings=6))
tk.join(p, 'Pantry')
p = [tk.cyl('rim', 0, 0, 0, 0.035, 0.17, 0.17, teal, c, segs=40, bevel=0.01),
     tk.cyl('face', 0, 0, 0.03, 0.037, 0.145, 0.145, white, c, segs=40)]
for k in range(12):
    a = math.radians(30 * k)
    p.append(tk.box('tick', 0.115 * math.cos(a) - 0.006, 0.115 * math.sin(a) - 0.006, 0.037, 0.115 * math.cos(a) + 0.006, 0.115 * math.sin(a) + 0.006, 0.04, dark, c))
clock = tk.join(p, 'WallClock')
h1 = tk.box('WallClock_HourHand', -0.007, 0, 0.04, 0.007, 0.075, 0.043, dark, c)
h2 = tk.box('WallClock_MinuteHand', -0.005, 0, 0.043, 0.005, 0.115, 0.046, dark, c)
for o in (clock, h1, h2):   # stand it up on the east wall, face toward -x; origin at the dial centre for Unity
    tk.rot(o, ry=-90, pivot=(0, 0, 0))
    for v in o.data.vertices:
        v.co.x += 5.92
        v.co.y += 3.75
        v.co.z += 2.0
    o.data.update()

# ---------------- pendant lamps ----------------
c = tk.col('Kitchen_Lamps', kit)
for i, (x, y, z) in enumerate(((DX, DY, 1.75), (4.1, 4.0, 2.05))):
    p = [tk.cyl('rose', x, y, 2.97, 3.0, 0.06, 0.06, brass, c, segs=20),
         tk.cyl('cord', x, y, z + 0.16, 2.97, 0.006, 0.006, dark, c, segs=8),
         tk.cyl('cap', x, y, z + 0.12, z + 0.18, 0.05, 0.03, brass, c, segs=16)]
    tk.join(p, 'Kitchen_Pendant_%d' % (i + 1))
    tk.cyl('Kitchen_Pendant_%d_Shade' % (i + 1), x, y, z - 0.08, z + 0.13, 0.26 if i == 0 else 0.18, 0.07, shade, c, segs=32)
print('kitchen done')
