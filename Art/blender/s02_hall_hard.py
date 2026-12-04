"""Hall slice, hard goods: shoe cabinet with louvred doors, turned lamp, round mirror, umbrella stand with umbrellas,
coir doormat, sneakers and flats, key dish. Turned parts are lathed from profiles; shoes are lofted lasts. Re-runnable."""
import bpy, math, random, tk

M = tk.mat
V = tk.Vector
tk.clear('Slice_Hall_Hard')
c = tk.col('Slice_Hall_Hard', tk.col('Furniture'))
for n in ('ShoeCabinet', 'Hall_TableLamp', 'Hall_TableLamp_Shade', 'Hall_Mirror_Frame', 'Hall_Mirror_Glass', 'UmbrellaStand', 'Umbrella',
          'Doormat', 'Shoe_L', 'Shoe_R', 'Shoe2_L', 'Shoe2_R', 'KeyHooks'):
    o = bpy.data.objects.get(n)
    if o:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

honey = M('wood_honey', '#DA9970', scale=2)
caramel = M('wood_caramel', '#CC9367', scale=2)
cabw = M('paint_cabinet', '#F4EADB', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
rubber = M('rubber_white', '#F7F2EA', rough=0.6, paint=0.02)
canvas_r = M('shoe_canvas_rose', '#F08A9B', paint=0.05, scale=9)
canvas_n = M('shoe_canvas_navy', '#4D5E94', paint=0.05, scale=9)
lace = M('shoe_lace', '#FFFDF6', paint=0.01)
insole = M('shoe_insole', '#E9D9C4', paint=0.03)
leather = M('shoe_leather', '#8A5A44', rough=0.5, paint=0.05)
ceramic = M('ceramic_mint', '#A6C5C3', rough=0.35, paint=0.03)
ceramic_w = M('ceramic_cream', '#F6EFE2', rough=0.35, paint=0.03)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)
coir = M('mat_coir', '#C9A26B', paint=0.1, scale=30)
coir_d = M('mat_coir_dark', '#8E6B43', paint=0.1, scale=30)
umb_r = M('umbrella_rose', '#F08A9B', paint=0.04, scale=6)
umb_t = M('umbrella_teal', '#5FA8A0', paint=0.04, scale=6)
red = M('ink_8', '#EE5577', paint=0.03)

WALL = 6.08

# ---------------- shoe cabinet: framed carcass, two louvred doors, turned legs, cup pulls ----------------
X0, X1, Y0, Y1, Z0, Z1 = WALL, WALL + 0.36, 0.5, 1.7, 0.16, 0.9
p = [tk.box('carcass', X0, Y0, Z0, X1, Y1, Z1, honey, c, bevel=0.022, segs=4),
     tk.box('top', X0, Y0 - 0.03, Z1, X1 + 0.03, Y1 + 0.03, Z1 + 0.034, caramel, c, bevel=0.016, segs=5),
     tk.box('plinth', X0, Y0 + 0.012, Z0 - 0.03, X1 - 0.01, Y1 - 0.012, Z0, caramel, c, bevel=0.01, segs=3)]
leg_profile = [(0.0, 0.0), (0.017, 0.0), (0.02, 0.012), (0.016, 0.03), (0.024, 0.07), (0.03, 0.105), (0.026, 0.118), (0.032, 0.13), (0.0, 0.13)]
for x in (X0 + 0.05, X1 - 0.05):
    for y in (Y0 + 0.06, Y1 - 0.06):
        p.append(tk.lathe('leg', leg_profile, (x, y, 0), caramel, c, segs=20))
tk.join(p, 'ShoeCabinet')
for i in range(2):   # doors are their own objects so they can open
    a = Y0 + 0.02 + 0.585 * i
    b = a + 0.575
    fx = X1
    q = []
    st = 0.055    # stile / rail width
    for (y0, y1, z0, z1) in ((a, b, Z0 + 0.02, Z0 + 0.02 + st), (a, b, Z1 - 0.025 - st, Z1 - 0.025), (a, a + st, Z0 + 0.02, Z1 - 0.025), (b - st, b, Z0 + 0.02, Z1 - 0.025)):
        q.append(tk.box('frame', fx, y0, z0, fx + 0.022, y1, z1, cabw, c, bevel=0.006, segs=3))
    q.append(tk.box('backing', fx, a + st, Z0 + 0.02 + st, fx + 0.006, b - st, Z1 - 0.025 - st, cabw, c))
    nsl = 11
    span = (Z1 - 0.025 - st) - (Z0 + 0.02 + st)
    for k in range(nsl):   # louvre slats, each tilted like a real shutter
        zc = Z0 + 0.02 + st + span * (k + 0.5) / nsl
        s = tk.box('slat', fx + 0.004, a + st - 0.004, zc - 0.021, fx + 0.012, b - st + 0.004, zc + 0.021, cabw, c, bevel=0.0035, segs=2)
        tk.rot(s, ry=-32, pivot=(fx + 0.008, a, zc))
        q.append(s)
    hy = (b - 0.03) if i == 0 else (a + 0.03)
    q.append(tk.lathe('pull', [(0.0, 0.0), (0.012, 0.0), (0.008, 0.012), (0.012, 0.022), (0.02, 0.028), (0.018, 0.036), (0.0, 0.04)], (fx + 0.022, hy, Z1 - 0.16), brass, c, segs=20, axis='x'))
    d = tk.join(q, 'ShoeCabinet_Door_%d' % (i + 1))
    tk.set_origin(d, (fx, a if i == 0 else b, Z0))

# ---------------- table lamp: turned ceramic body, brass neck, pleated shade ----------------
LX, LY, LZ = WALL + 0.19, 0.72, Z1 + 0.034
p = [tk.lathe('body', [(0.0, 0.0), (0.05, 0.0), (0.056, 0.008), (0.05, 0.02), (0.07, 0.07), (0.076, 0.11), (0.06, 0.16), (0.03, 0.2), (0.024, 0.215), (0.0, 0.215)], (LX, LY, LZ), ceramic, c, segs=36),
     tk.lathe('neck', [(0.0, 0.0), (0.026, 0.0), (0.02, 0.012), (0.012, 0.02), (0.01, 0.075), (0.016, 0.082), (0.0, 0.085)], (LX, LY, LZ + 0.213), brass, c, segs=20)]
tk.join(p, 'Hall_TableLamp')
tk.lathe('Hall_TableLamp_Shade', [(0.105, 0.0), (0.108, 0.006), (0.075, 0.17), (0.072, 0.176), (0.068, 0.17), (0.1, 0.006)], (LX, LY, LZ + 0.25), shade, c, segs=72, pleats=(24, 0.045), smooth_angle=80, resample=0)

# ---------------- round mirror in a turned wooden frame ----------------
tk.lathe('Hall_Mirror_Frame', [(0.265, 0.0), (0.33, 0.0), (0.335, 0.012), (0.322, 0.03), (0.3, 0.036), (0.28, 0.03), (0.268, 0.016)], (WALL, 1.1, 1.52), caramel, c, segs=64, axis='x', closed=True)
tk.lathe('Hall_Mirror_Glass', [(0.0, 0.012), (0.272, 0.012)], (WALL, 1.1, 1.52), mirror, c, segs=64, axis='x', resample=0)

# ---------------- key dish with a bunch of keys ----------------
DX, DY = WALL + 0.2, 1.42
p = [tk.lathe('dish', [(0.0, 0.004), (0.035, 0.004), (0.07, 0.016), (0.085, 0.036), (0.09, 0.04), (0.086, 0.044), (0.066, 0.024), (0.035, 0.012), (0.0, 0.012)], (DX, DY, LZ), ceramic_w, c, segs=36)]
tk.join(p, 'KeyDish')
q = [tk.arc('ring', (DX, DY, LZ + 0.02), 0.022, 0, 360, 0.002, steel, c, plane='xy', steps=20, segs=6)]
for k, ang in enumerate((20, 70, 130)):
    a = math.radians(ang)
    ky = tk.box('key', DX + 0.02, DY - 0.006, LZ + 0.018, DX + 0.075, DY + 0.006, LZ + 0.021, brass, c, bevel=0.001, segs=1)
    kb = tk.cyl('bow', DX + 0.024, DY, LZ + 0.018, LZ + 0.021, 0.012, 0.012, brass, c, segs=14)
    for o in (ky, kb):
        tk.rot(o, rz=ang, pivot=(DX, DY, LZ))
        q.append(o)
q.append(tk.soft('fob', DX - 0.05, DY - 0.02, LZ + 0.016, DX - 0.012, DY + 0.014, LZ + 0.032, red, c, r=0.007, cuts=4))
tk.join(q, 'Keys')

# ---------------- umbrella stand: a turned ceramic jar, two closed umbrellas leaning in it ----------------
UX, UY = WALL + 0.19, 3.9
st_ = tk.lathe('UmbrellaStand', [(0.0, 0.0), (0.1, 0.0), (0.112, 0.012), (0.105, 0.03), (0.125, 0.16), (0.135, 0.3), (0.12, 0.44), (0.112, 0.5), (0.122, 0.52), (0.128, 0.535),
                                  (0.12, 0.545), (0.104, 0.5), (0.112, 0.44), (0.126, 0.3), (0.116, 0.16), (0.096, 0.04), (0.0, 0.04)], (UX, UY, 0), ceramic, c, segs=40)


def umbrella(name, x, y, m, lean_x, lean_y, crook_dir):
    q = [tk.lathe('canopy', [(0.0, 0.06), (0.012, 0.07), (0.03, 0.16), (0.04, 0.42), (0.036, 0.62), (0.022, 0.78), (0.011, 0.84), (0.0, 0.84)], (x, y, 0), m, c, segs=64, pleats=(8, 0.16), smooth_angle=70, resample=3),
         tk.cyl('ferrule', x, y, 0.035, 0.075, 0.004, 0.007, steel, c, segs=10),
         tk.cyl('shaft', x, y, 0.84, 0.93, 0.008, 0.008, dark, c, segs=10),
         tk.arc('crook', (x + crook_dir * 0.04, y, 0.93), 0.04, 180 if crook_dir > 0 else 0, 0 if crook_dir > 0 else 180, 0.012, caramel, c, plane='xz', steps=12, segs=10)]
    o = tk.join(q, name)
    tk.rot(o, rx=lean_y, ry=lean_x, pivot=(x, y, 0.05))
    return o


umbrella('Umbrella', UX - 0.02, UY - 0.03, umb_r, 4, 3, 1)
umbrella('Umbrella_2', UX + 0.03, UY + 0.035, umb_t, -3, -4, -1)

# ---------------- coir doormat with a border and fringed ends ----------------
p = [tk.soft('mat', 6.42, 0.22, 0, 7.58, 0.98, 0.022, coir, c, r=0.01, cuts=4)]
for (a, b, d, e) in ((6.5, 0.3, 7.5, 0.33), (6.5, 0.87, 7.5, 0.9), (6.5, 0.3, 6.53, 0.9), (7.47, 0.3, 7.5, 0.9)):
    p.append(tk.box('border', a, b, 0.0222, d, e, 0.0232, coir_d, c))
for k in range(5):   # a row of small diamonds across the middle
    dmd = tk.box('diamond', 6.7 + 0.15 * k - 0.03, 0.6 - 0.03, 0.0222, 6.7 + 0.15 * k + 0.03, 0.6 + 0.03, 0.0232, coir_d, c)
    tk.rot(dmd, rz=45)
    p.append(dmd)
random.seed(2)
for side in (6.42, 7.58):
    for k in range(38):
        y = 0.24 + 0.019 * k
        out = -1 if side < 7 else 1
        p.append(tk.rod('fringe', (side, y, 0.01), (side + out * random.uniform(0.03, 0.045), y + random.uniform(-0.006, 0.006), 0.004), 0.003, coir, c, segs=4))
tk.join(p, 'Doormat')


# ---------------- shoes: lofted over a last, with soles, toe caps, eyelets and laces ----------------
def sneaker(name, x, y, rz, upper, tied=True):
    L = 0.25
    # (fraction along the shoe from heel to toe, half-width, top height)
    last = [(0.0, 0.016, 0.066), (0.03, 0.031, 0.08), (0.12, 0.037, 0.094), (0.3, 0.039, 0.1), (0.48, 0.042, 0.082),
            (0.66, 0.047, 0.064), (0.82, 0.046, 0.057), (0.92, 0.04, 0.053), (0.97, 0.03, 0.049), (0.995, 0.016, 0.044), (1.0, 0.006, 0.04)]
    last = tk.densify(last, 5)
    sole = tk.loft_y('sole', [(y + f * L, x, 0.014, hw + 0.004, 0.014) for (f, hw, _) in last], rubber, c, n=28, p=3.2)
    body = tk.loft_y('upper', [(y + f * L, x, 0.026 + (h - 0.026) / 2, hw, (h - 0.026) / 2) for (f, hw, h) in last], upper, c, n=28, p=2.4)
    # foot opening
    tk.cut(body, tk.blob('cut', (x, y + 0.085, 0.118), (0.027, 0.07, 0.045), upper, c, segs=24, rings=14))
    q = [sole, body,
         tk.loft_y('toecap', [(y + f * L, x, 0.026 + (h - 0.026) / 2, hw + 0.0025, (h - 0.026) / 2 + 0.002) for (f, hw, h) in last if f >= 0.8] + [(y + 1.012 * L, x, 0.04, 0.004, 0.006)], rubber, c, n=28, p=2.4, resample=0),
         tk.loft_y('foxing', [(y + f * L, x, 0.031, hw + 0.0055, 0.006) for (f, hw, _) in last], rubber, c, n=28, p=3.2),
         tk.blob('insole', (x, y + 0.085, 0.045), (0.024, 0.066, 0.01), insole, c, segs=20, rings=8),
         tk.loft_y('tongue', [(y + 0.1, x, 0.094, 0.018, 0.004), (y + 0.118, x, 0.09, 0.023, 0.005), (y + 0.15, x, 0.078, 0.022, 0.004), (y + 0.168, x, 0.07, 0.018, 0.003)], upper, c, n=16, p=3),
         tk.soft('heeltab', x - 0.011, y - 0.003, 0.05, x + 0.011, y + 0.004, 0.088, rubber, c, r=0.003, cuts=4)]
    for k in range(4):   # eyelets and the laces crossing between them
        yy = y + 0.13 + 0.022 * k
        zz = 0.094 - 0.009 * k
        for sx in (-1, 1):
            q.append(tk.blob('eyelet', (x + sx * 0.02, yy, zz), (0.004, 0.004, 0.003), steel, c, segs=8, rings=5))
        if k < 3:
            q.append(tk.rod('lace', (x - 0.02, yy, zz + 0.002), (x + 0.02, yy + 0.022, zz - 0.007), 0.0025, lace, c, segs=5))
            q.append(tk.rod('lace', (x + 0.02, yy, zz + 0.002), (x - 0.02, yy + 0.022, zz - 0.007), 0.0025, lace, c, segs=5))
    if tied:
        for sx in (-1, 1):
            q.append(tk.arc('bow', (x + sx * 0.02, y + 0.128, 0.1), 0.017, 0, 360, 0.0025, lace, c, plane='xy', steps=28, segs=8))
            q.append(tk.rod('end', (x, y + 0.128, 0.1), (x + sx * 0.032, y + 0.1, 0.07), 0.0025, lace, c, segs=5))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y + L / 2, 0))
    return o


def flat_shoe(name, x, y, rz, m):
    L = 0.235
    last = [(0.0, 0.016, 0.05), (0.04, 0.03, 0.058), (0.2, 0.036, 0.056), (0.5, 0.04, 0.044), (0.75, 0.042, 0.042), (0.9, 0.036, 0.038), (0.97, 0.024, 0.034), (1.0, 0.008, 0.03)]
    last = tk.densify(last, 5)
    sole = tk.loft_y('sole', [(y + f * L, x, 0.007, hw + 0.002, 0.007) for (f, hw, _) in last], leather, c, n=26, p=3.0)
    body = tk.loft_y('upper', [(y + f * L, x, 0.012 + (h - 0.012) / 2, hw, (h - 0.012) / 2) for (f, hw, h) in last], m, c, n=26, p=2.3)
    tk.cut(body, tk.blob('cut', (x, y + 0.1, 0.066), (0.029, 0.085, 0.03), m, c, segs=24, rings=14))
    q = [sole, body, tk.blob('insole', (x, y + 0.1, 0.02), (0.027, 0.08, 0.006), insole, c, segs=20, rings=8),
         tk.arc('bow_l', (x - 0.012, y + 0.2, 0.04), 0.011, 0, 360, 0.003, m, c, plane='xy', steps=24, segs=8),
         tk.arc('bow_r', (x + 0.012, y + 0.2, 0.04), 0.011, 0, 360, 0.003, m, c, plane='xy', steps=24, segs=8),
         tk.blob('knot', (x, y + 0.2, 0.041), (0.006, 0.006, 0.005), m, c, segs=8, rings=6)]
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y + L / 2, 0))
    return o


Z = 0.022
for nm, x, y, rz, m, tied in (('Sneaker_L', 6.62, 0.42, -7, canvas_r, True), ('Sneaker_R', 6.75, 0.44, 5, canvas_r, True)):
    o = sneaker(nm, x, y, rz, m, tied)
    for v in o.data.vertices:
        v.co.z += Z
flat_shoe('Flat_L', 7.2, 0.4, 14, canvas_n)
o = flat_shoe('Flat_R', 7.36, 0.47, -22, canvas_n)
for nm in ('Flat_L', 'Flat_R'):
    for v in bpy.data.objects[nm].data.vertices:
        v.co.z += Z
print('hall hard goods done')
