"""Kitchen, hard goods remodelled with turned forms: pedestal dining table, five spindle-back chairs, pendants, and
crockery (mugs, jars, teapot, kettle, bowl, plates) turned on the lathe with real wall thickness. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
V = tk.Vector
tk.clear('Slice_Kitchen_Hard')
c = tk.col('Slice_Kitchen_Hard', tk.col('Furniture'))
OLD = ['DiningTable', 'DiningTable_Mat', 'Kitchen_Pendant_1', 'Kitchen_Pendant_2', 'Kitchen_Pendant_1_Shade', 'Kitchen_Pendant_2_Shade',
       'FruitBowl', 'Teapot', 'Kettle', 'HangingMugs', 'PopcornBowl', 'SnackBowl', 'KeyDish_old']
OLD += ['DiningChair_%d' % i for i in range(1, 6)] + ['Jar_%d' % i for i in range(1, 4)] + ['Plate_%d' % i for i in range(1, 5)]
for o in list(bpy.data.objects):
    if o.name in OLD or o.name.startswith('Mug_') or o.name.startswith('Cup_'):
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

honey = M('wood_honey', '#DA9970', scale=2)
caramel = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
gingham = M('fabric_gingham', '#F7B7B0', paint=0.05, scale=7)
pinkc = M('paint_pink', '#FFCCCC', paint=0.04)
peach = M('paint_peach', '#FFAAAA', paint=0.04)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
teal = M('enamel_teal', '#66BBAA', rough=0.45, paint=0.03)
tea = M('tea', '#C97B4A', rough=0.3, paint=0.02)
paper = M('paper', '#FFFDF6', paint=0.01)
palew = M('wood_pale', '#E8C9A8', scale=2)
CER = [M('ceramic_%d' % i, h, rough=0.4, paint=0.03) for i, h in enumerate(['#FFD9DE', '#F6F0E8', '#BFE0D0', '#FBE3A8', '#D9C2EE'])]
FRUIT = [M('fruit_%d' % i, h, paint=0.05) for i, h in enumerate(['#F2545B', '#FFB84D', '#F7E26B', '#9BCB6B'])]
FLOWERS = [M('flower_%d' % i, h, paint=0.05) for i, h in enumerate(['#FF8899', '#FFD27A', '#F6F0E8', '#C9A0DC', '#FF6F6F'])]


def place(ob, x, y, z=0.0, rz=0.0):
    """Things are modelled at the origin, then set down where they belong."""
    if rz:
        tk.rot(ob, rz=rz, pivot=(0, 0, 0))
    for v in ob.data.vertices:
        v.co += V((x, y, z))
    ob.data.update()
    return ob


# ---------------- dining table: round top, turned pedestal, spreading foot ----------------
DX, DY = 2.55, 2.4
p = [tk.lathe('top', [(0.0, 0.716), (0.64, 0.716), (0.672, 0.722), (0.686, 0.738), (0.68, 0.754), (0.66, 0.762), (0.0, 0.762)], (DX, DY, 0), honey, c, segs=72),
     tk.lathe('apron', [(0.0, 0.66), (0.5, 0.66), (0.52, 0.68), (0.52, 0.716), (0.0, 0.716)], (DX, DY, 0), caramel, c, segs=56, resample=0),
     tk.lathe('pedestal', [(0.0, 0.03), (0.3, 0.03), (0.33, 0.045), (0.32, 0.07), (0.2, 0.1), (0.1, 0.14), (0.07, 0.2), (0.085, 0.3), (0.11, 0.38), (0.085, 0.46),
                           (0.062, 0.52), (0.075, 0.56), (0.07, 0.6), (0.12, 0.64), (0.16, 0.66), (0.0, 0.66)], (DX, DY, 0), caramel, c, segs=40)]
for k in range(4):
    a = math.radians(45 + 90 * k)
    p.append(tk.blob('glide', (DX + 0.27 * math.cos(a), DY + 0.27 * math.sin(a), 0.018), (0.035, 0.035, 0.018), dark, c, segs=12, rings=8))
tk.join(p, 'DiningTable')
tk.lathe('DiningTable_Mat', [(0.0, 0.7625), (0.3, 0.7625), (0.305, 0.765), (0.0, 0.7665)], (DX, DY, 0), gingham, c, segs=48, resample=0)


# ---------------- spindle-back chairs ----------------
def chair(name, ang, pad_mat):
    leg = [(0.0, 0.0), (0.014, 0.0), (0.017, 0.012), (0.014, 0.03), (0.018, 0.2), (0.024, 0.225), (0.02, 0.24), (0.024, 0.36), (0.026, 0.42), (0.0, 0.43)]
    q = [tk.lathe('seat', [(0.0, 0.415), (0.19, 0.415), (0.215, 0.422), (0.222, 0.438), (0.214, 0.452), (0.0, 0.455)], (0, 0, 0), caramel, c, segs=40),
         tk.lathe('pad', [(0.0, 0.452), (0.195, 0.452), (0.204, 0.468), (0.196, 0.492), (0.15, 0.51), (0.0, 0.516)], (0, 0, 0), pad_mat, c, segs=40)]
    for k in range(4):
        a = math.radians(45 + 90 * k)
        lx, ly = 0.15 * math.cos(a), 0.15 * math.sin(a)
        l = tk.lathe('leg', leg, (lx, ly, 0), caramel, c, segs=16)
        tk.rot(l, rx=6 * math.sin(a), ry=-6 * math.cos(a), pivot=(lx, ly, 0.43))
        q.append(l)
    # stretchers between the legs
    for (a0, a1) in ((45, 135), (225, 315), (135, 225), (315, 405)):
        pa = V((0.165 * math.cos(math.radians(a0)), 0.165 * math.sin(math.radians(a0)), 0.17))
        pb = V((0.165 * math.cos(math.radians(a1)), 0.165 * math.sin(math.radians(a1)), 0.17))
        q.append(tk.tube_path('stretcher', [pa, (pa + pb) / 2, pb], [0.009, 0.012, 0.009], caramel, c, segs=10))
    # bent top rail carried on turned spindles; the back is on the +y side
    rail = []
    for i in range(13):
        a = math.radians(20 + 140 * i / 12)
        rail.append(V((0.2 * math.cos(a), 0.2 * math.sin(a) + 0.02, 0.9 - 0.02 * abs(i - 6) / 6)))
    q.append(tk.tube_path('toprail', rail, [0.012 + 0.006 * math.sin(math.pi * i / 12) for i in range(13)], caramel, c, segs=12))
    for i in (0, 2, 4, 6, 8, 10, 12):
        top = rail[i]
        a = math.radians(20 + 140 * i / 12)
        base = V((0.185 * math.cos(a), 0.185 * math.sin(a), 0.452))
        mid = (top + base) / 2
        thick = 0.011 if i in (0, 12) else 0.007
        q.append(tk.tube_path('spindle', [base, mid, top], [thick, thick * 1.35, thick * 0.85], caramel, c, segs=10))
    o = tk.join(q, name)
    a = math.radians(ang)
    return place(o, DX + 1.0 * math.cos(a), DY + 1.0 * math.sin(a), 0, rz=ang - 90)


for i, (ang, m) in enumerate(zip((18, 90, 162, 234, 306), (pinkc, peach, creamf, pinkc, peach))):
    chair('DiningChair_%d' % (i + 1), ang, m)

# ---------------- pendants ----------------
for i, (x, y, z, r) in enumerate(((DX, DY, 1.75, 0.27), (4.1, 4.0, 2.05, 0.18))):
    p = [tk.lathe('rose', [(0.0, 3.0), (0.06, 3.0), (0.064, 2.99), (0.04, 2.968), (0.01, 2.96), (0.0, 2.96)], (x, y, 0), brass, c, segs=24, resample=0),
         tk.cyl('cord', x, y, z + 0.18, 2.965, 0.005, 0.005, dark, c, segs=8),
         tk.lathe('cap', [(0.0, z + 0.2), (0.02, z + 0.2), (0.035, z + 0.17), (0.05, z + 0.135), (0.0, z + 0.13)], (x, y, 0), brass, c, segs=24)]
    tk.join(p, 'Kitchen_Pendant_%d' % (i + 1))
    tk.lathe('Kitchen_Pendant_%d_Shade' % (i + 1), [(0.045, z + 0.14), (0.09, z + 0.11), (r * 0.72, z + 0.02), (r, z - 0.07), (r * 1.02, z - 0.085), (r * 0.99, z - 0.09),
                                                      (r * 0.96, z - 0.075), (r * 0.69, z + 0.012), (0.08, z + 0.1), (0.04, z + 0.128)], (x, y, 0), shade, c, segs=48, closed=True)


# ---------------- crockery, thrown on the wheel ----------------
def mug(name, x, y, z, m, rz=0, full=True, s=1.0):
    q = [tk.lathe('mug', [(0.0, 0.0), (0.03 * s, 0.0), (0.035 * s, 0.005), (0.037 * s, 0.03), (0.038 * s, 0.084), (0.0365 * s, 0.088), (0.0345 * s, 0.084),
                          (0.0335 * s, 0.03), (0.031 * s, 0.01), (0.0, 0.009)], (0, 0, 0), m, c, segs=28),
         tk.tube_path('handle', tk.densify([(0.036 * s, 0, 0.07), (0.058 * s, 0, 0.072), (0.066 * s, 0, 0.048), (0.056 * s, 0, 0.022), (0.036 * s, 0, 0.02)], 5), 0.006 * s, m, c, segs=8)]
    if full:
        q.append(tk.lathe('tea', [(0.0, 0.072), (0.0338 * s, 0.072)], (0, 0, 0), tea, c, segs=24, resample=0))
    return place(tk.join(q, name), x, y, z, rz)


def jar(name, x, y, z, hgt, m):
    q = [tk.lathe('jar', [(0.0, 0.0), (0.045, 0.0), (0.052, 0.008), (0.054, hgt * 0.5), (0.052, hgt - 0.02), (0.044, hgt - 0.006), (0.044, hgt), (0.0, hgt)], (0, 0, 0), m, c, segs=28),
         tk.lathe('lid', [(0.0, hgt), (0.05, hgt), (0.052, hgt + 0.006), (0.05, hgt + 0.02), (0.02, hgt + 0.026), (0.012, hgt + 0.04), (0.016, hgt + 0.05), (0.0, hgt + 0.054)], (0, 0, 0), palew, c, segs=24)]
    return place(tk.join(q, name), x, y, z)


def teapot(name, x, y, z, m, rz, kettle=False):
    body = [(0.0, 0.0), (0.05, 0.0), (0.06, 0.006), (0.085, 0.04), (0.092, 0.075), (0.08, 0.115), (0.055, 0.135), (0.042, 0.14), (0.0, 0.14)]
    q = [tk.lathe('body', body, (0, 0, 0), m, c, segs=36),
         tk.lathe('lid', [(0.0, 0.138), (0.044, 0.138), (0.046, 0.144), (0.03, 0.156), (0.012, 0.16), (0.01, 0.172), (0.016, 0.182), (0.0, 0.186)], (0, 0, 0), m if not kettle else steel, c, segs=24),
         tk.tube_path('spout', tk.densify([(0.075, 0, 0.05), (0.115, 0, 0.07), (0.135, 0, 0.115), (0.15, 0, 0.135)], 5), [0.02 - 0.0006 * i for i in range(16)], m, c, segs=12)]
    if kettle:   # arched handle over the top
        q.append(tk.tube_path('handle', tk.densify([(-0.06, 0, 0.125), (-0.055, 0, 0.2), (0.0, 0, 0.235), (0.055, 0, 0.2), (0.06, 0, 0.125)], 6), 0.007, dark, c, segs=10))
    else:        # ear handle opposite the spout
        q.append(tk.tube_path('handle', tk.densify([(-0.085, 0, 0.11), (-0.13, 0, 0.112), (-0.145, 0, 0.075), (-0.125, 0, 0.04), (-0.088, 0, 0.04)], 6), 0.008, m, c, segs=10))
    return place(tk.join(q, name), x, y, z, rz)


def bowl(name, x, y, z, r, m):
    o = tk.lathe(name, [(0.0, 0.006), (r * 0.42, 0.006), (r * 0.5, 0.0), (r * 0.55, 0.006), (r * 0.85, r * 0.3), (r, r * 0.52), (r * 1.01, r * 0.56), (r * 0.97, r * 0.56),
                        (r * 0.8, r * 0.3), (r * 0.5, r * 0.09), (0.0, r * 0.075)], (0, 0, 0), m, c, segs=36)
    return place(o, x, y, z)


T = 0.422       # coffee table
DT = 0.7665     # dining table (on the mat)
CT = 0.94       # kitchen counters
mug('Mug_Coffee_1', 4.02, 7.48, T, CER[0], rz=40)
mug('Mug_Coffee_2', 3.5, 7.95, T, CER[2], rz=200, full=False)
mug('Mug_Bar_1', 3.45, 4.62, 1.06, CER[3], rz=120)
mug('Mug_Bar_2', 3.62, 4.5, 1.06, CER[0], rz=20, full=False)
mug('Cup_Dining_1', 2.25, 2.25, DT, CER[0], rz=160, s=0.9)
mug('Cup_Dining_2', 2.9, 2.6, DT, CER[0], rz=-30, s=0.9)
mug('Mug_LowTable_1', 9.85, 6.13, 0.35, CER[4], rz=60)
mug('Mug_LowTable_2', 9.65, 5.75, 0.35, CER[0], rz=-100)
mug('Mug_Desk', 12.5, 6.75, 0.76, CER[0], rz=150)
teapot('Teapot', 2.2, 2.62, DT, CER[0], 200)
teapot('Kettle', 1.8, 0.36, CT, teal, 120, kettle=True)
for i, (hgt, m) in enumerate(((0.2, CER[3]), (0.16, CER[2]), (0.13, CER[0]))):
    jar('Jar_%d' % (i + 1), 3.55 + 0.13 * i, 0.3, CT, hgt, m)

# fruit bowl, popcorn and snack bowls
random.seed(8)
b = bowl('FruitBowl', DX, DY, DT, 0.17, CER[1])
q = []
for i in range(6):
    a = math.radians(60 * i)
    q.append(tk.blob('fruit', (DX + 0.075 * math.cos(a), DY + 0.075 * math.sin(a), DT + 0.085), (0.046, 0.046, 0.043), FRUIT[i % 4], c, segs=20, rings=14))
    q.append(tk.cyl('stalk', DX + 0.075 * math.cos(a), DY + 0.075 * math.sin(a), DT + 0.122, DT + 0.14, 0.003, 0.002, caramel, c, segs=6))
q.append(tk.blob('fruit', (DX, DY, DT + 0.14), (0.046, 0.046, 0.043), FRUIT[0], c, segs=20, rings=14))
tk.join(q, 'FruitBowl_Fruit')
bowl('PopcornBowl', 3.95, 7.72, T, 0.11, CER[3])
q = []
random.seed(14)
for i in range(16):
    px, py = 3.95 + random.uniform(-0.07, 0.07), 7.72 + random.uniform(-0.07, 0.07)
    q.append(tk.blob('popcorn', (px, py, T + 0.045 + random.uniform(0, 0.03)), (0.016, 0.016, 0.014), paper, c, rx=random.uniform(0, 90), segs=8, rings=6))
    q.append(tk.blob('popcorn', (px + 0.01, py + 0.006, T + 0.05 + random.uniform(0, 0.03)), (0.012, 0.012, 0.012), paper, c, segs=8, rings=6))
tk.join(q, 'PopcornBowl_Popcorn')
bowl('SnackBowl', 9.85, 5.83, 0.35, 0.085, CER[3])
q = []
random.seed(4)
for i in range(12):
    q.append(tk.blob('snack', (9.85 + random.uniform(-0.05, 0.05), 5.83 + random.uniform(-0.05, 0.05), 0.385 + random.uniform(0, 0.015)), (0.016, 0.016, 0.012), FLOWERS[i % 5], c, segs=10, rings=6))
tk.join(q, 'SnackBowl_Snacks')

# plates in the rack, each one turned with a foot ring and a rim
for i in range(4):
    pl = tk.lathe('Plate_%d' % (i + 1), [(0.0, 0.004), (0.045, 0.004), (0.05, 0.0), (0.056, 0.004), (0.085, 0.008), (0.104, 0.016), (0.106, 0.019), (0.102, 0.02),
                                         (0.083, 0.013), (0.05, 0.01), (0.0, 0.01)], (0, 0, 0), CER[1 if i % 2 else 0], c, segs=36)
    tk.rot(pl, ry=78, pivot=(0, 0, 0))
    place(pl, 3.4 + 0.035 * i, 0.4, CT + 0.108)

# mugs hanging under the wall cabinet
q = [tk.box('rail', 0.72, 0.085, 1.38, 1.88, 0.1, 1.42, caramel, c, bevel=0.008)]
tk.join(q, 'HangingMugs_Rail')
for i in range(5):
    x = 0.86 + 0.22 * i
    hk = tk.tube_path('HangingMugs_Hook_%d' % i, tk.densify([(x, 0.1, 1.4), (x, 0.13, 1.39), (x, 0.145, 1.365), (x, 0.13, 1.345)], 4), 0.003, brass, c, segs=6)
    m_ = mug('Mug_Hung_%d' % (i + 1), 0, 0, 0, CER[i], full=False)
    tk.rot(m_, ry=-90, pivot=(0, 0, 0))      # hung by its handle: the handle points up
    place(m_, x, 0.135, 1.345 - 0.066, rz=0)
print('kitchen hard goods done')
