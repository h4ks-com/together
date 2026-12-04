"""Round two: replaces the weak stand-ins the review council flagged and adds personality.
Runs after the other scripts; removes the objects it replaces. Re-runnable through build_all."""
import bpy, math, random, tk

M = tk.mat
V = tk.Vector
furn = tk.col('Furniture')
tk.clear('Round2')
c = tk.col('Round2', furn)


def drop(*names):
    for n in names:
        o = bpy.data.objects.get(n)
        if o:
            me = o.data
            bpy.data.objects.remove(o, do_unlink=True)
            if me.users == 0:
                bpy.data.meshes.remove(me)


white = M('paint_white', '#F6F0E8', paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
caramel = M('wood_caramel', '#CC9367', scale=2)
palew = M('wood_pale', '#E8C9A8', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
enamel = M('enamel_white', '#FBFAF7', rough=0.3, paint=0.02)
mint = M('enamel_mint', '#A6C5C3', rough=0.45, paint=0.03)
teal = M('enamel_teal', '#66BBAA', rough=0.45, paint=0.03)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
lilac = M('fabric_lilac', '#D9C2EE', paint=0.05, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
coatm = M('fabric_coat', '#C98B7A', paint=0.06, scale=5)
coat2 = M('fabric_coat_navy', '#5B6FA3', paint=0.06, scale=5)
towel = M('fabric_towel', '#FFD9DE', paint=0.05, scale=8)
towel2 = M('fabric_towel_mint', '#B7E0D2', paint=0.05, scale=8)
leaf = M('plant_leaf', '#6FA36B', paint=0.1, scale=8)
leaf2 = M('plant_leaf_dark', '#4F8A5F', paint=0.1, scale=8)
terracotta = M('pot_terracotta', '#D98A62', paint=0.06)
soil = M('soil', '#5A4038', paint=0.05)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
cork = M('cork', '#D2A679', paint=0.08, scale=14)
paper = M('paper', '#FFFDF6', paint=0.01)
INK = [M('ink_%d' % i, h, paint=0.03) for i, h in enumerate(
    ['#FF8899', '#FFD27A', '#7FC8A9', '#7FA6D9', '#C9A0DC', '#F6F0E8', '#5B4A6B', '#FFB38A', '#EE5577', '#9BD0F5'])]
PINK, YEL, GRN, BLU, PUR, WHT, DRK, PCH, RED, SKY = INK
TILE = [M('tv_tile_%d' % i, h, paint=0, emit=h, emit_strength=1.6) for i, h in enumerate(['#FF8899', '#FFD27A', '#7FC8A9', '#7FA6D9', '#C9A0DC'])]
tvbg = M('tv_home', '#2A2440', paint=0, emit='#3A2F5E', emit_strength=1.2)


def art(style, w, h):
    """Shape list for tk.flat: small paintings that fill a w x h picture area."""
    if style == 'landscape':
        return [('rect', 0, 0, w, h, SKY), ('disc', w * 0.22, h * 0.2, w * 0.13, w * 0.13, YEL),
                ('disc', -w * 0.15, -h * 0.5, w * 0.5, h * 0.55, GRN, 0, 180), ('disc', w * 0.25, -h * 0.5, w * 0.42, h * 0.38, BLU, 0, 180),
                ('disc', -w * 0.2, h * 0.28, w * 0.14, h * 0.06, WHT)]
    if style == 'sunset':
        return [('rect', 0, 0, w, h, PCH), ('rect', 0, h * 0.25, w, h * 0.5, PINK), ('disc', 0, -h * 0.08, w * 0.24, w * 0.24, YEL),
                ('rect', 0, -h * 0.33, w, h * 0.34, PUR), ('rect', 0, -h * 0.22, w * 0.5, h * 0.02, YEL)]
    if style == 'heart':
        r = w * 0.2
        return [('rect', 0, 0, w, h, WHT), ('disc', -r * 0.85, h * 0.08, r, r, RED), ('disc', r * 0.85, h * 0.08, r, r, RED),
                ('disc', 0, h * 0.1, r * 1.9, h * 0.42, RED, 200, 340)]
    if style == 'cat':
        r = min(w, h) * 0.28
        return [('rect', 0, 0, w, h, PUR), ('disc', 0, -h * 0.05, r, r * 0.9, WHT),
                ('disc', -r * 0.62, r * 0.62, r * 0.36, r * 0.5, WHT), ('disc', r * 0.62, r * 0.62, r * 0.36, r * 0.5, WHT),
                ('disc', -r * 0.36, 0, r * 0.1, r * 0.14, DRK), ('disc', r * 0.36, 0, r * 0.1, r * 0.14, DRK),
                ('disc', 0, -r * 0.3, r * 0.09, r * 0.06, PINK)]
    if style == 'flower':
        r = min(w, h) * 0.15
        s = [('rect', 0, 0, w, h, YEL), ('rect', 0, -h * 0.28, w * 0.04, h * 0.4, GRN)]
        for k in range(5):
            a = math.radians(72 * k + 90)
            s.append(('disc', r * 1.05 * math.cos(a), h * 0.1 + r * 1.05 * math.sin(a), r * 0.8, r * 0.8, PINK))
        s.append(('disc', 0, h * 0.1, r * 0.6, r * 0.6, WHT))
        return s
    if style == 'abstract':
        return [('rect', 0, 0, w, h, WHT), ('disc', -w * 0.15, h * 0.12, w * 0.26, w * 0.26, PCH), ('rect', w * 0.12, -h * 0.12, w * 0.42, h * 0.36, GRN),
                ('disc', w * 0.2, h * 0.24, w * 0.11, w * 0.11, BLU), ('rect', -w * 0.2, -h * 0.3, w * 0.3, h * 0.05, DRK)]
    if style == 'stars':
        s = [('rect', 0, 0, w, h, DRK), ('disc', w * 0.2, h * 0.22, w * 0.16, w * 0.16, YEL), ('disc', w * 0.27, h * 0.26, w * 0.14, w * 0.14, DRK)]
        random.seed(3)
        for k in range(9):
            s.append(('disc', random.uniform(-0.42, 0.42) * w, random.uniform(-0.42, 0.42) * h, w * 0.018, w * 0.018, WHT))
        return s
    return [('rect', 0, 0, w, h, PINK)]


WALL = {'E': ((0, -1, 0), 'x', -1), 'W': ((0, 1, 0), 'x', 1), 'N': ((1, 0, 0), 'y', -1), 'S': ((-1, 0, 0), 'y', 1)}


def picture(name, side, plane, u, z, w, h, style, inset=0.0):
    """Painting on a wall face. side = which wall it hangs on; plane = that face's coordinate; u = position along it."""
    right, axis, sgn = WALL[side]
    o = (plane + sgn * inset, u, z) if axis == 'x' else (u, plane + sgn * inset, z)
    return tk.flat(name, o, right, (0, 0, 1), art(style, w, h), c)


# ---------------- art in every living-room frame ----------------
t = 0.0245   # just proud of the frame's picture face
for n, side, plane, u, z, w, h, st in [
        ('Art_E1', 'E', 7.92, 5.3, 1.6, 0.43, 0.58, 'landscape'), ('Art_E2', 'E', 7.92, 5.95, 1.75, 0.29, 0.29, 'cat'),
        ('Art_E3', 'E', 7.92, 5.93, 1.3, 0.33, 0.23, 'sunset'), ('Art_E4', 'E', 7.92, 6.5, 1.55, 0.35, 0.49, 'flower'),
        ('Art_W1', 'W', 0.08, 5.5, 1.55, 0.53, 0.73, 'abstract'), ('Art_W2', 'W', 0.08, 9.75, 1.6, 0.48, 0.63, 'stars'),
        ('Art_N1', 'N', 10.42, 6.2, 1.75, 0.63, 0.43, 'landscape')]:
    picture(n, side, plane, u, z, w, h, st, inset=t)

# ---------------- TV: an idle home screen (the game hides it when the browser is showing) ----------------
shapes = [('rect', 0, 0, 1.5, 0.845, tvbg), ('rect', 0, 0.33, 1.38, 0.05, TILE[4])]
for i in range(4):
    shapes.append(('rect', -0.51 + 0.34 * i, 0.03, 0.3, 0.38, TILE[i]))
for i in range(6):
    shapes.append(('rect', -0.57 + 0.228 * i, -0.3, 0.2, 0.12, TILE[(i + 2) % 5]))
tk.flat('TV_IdleScreen', (0.3385, 7.7, 1.1175), (0, 1, 0), (0, 0, 1), shapes, c)

# ---------------- a real plant for the living-room corner ----------------
tk.clear('Plant_Big')
pc = tk.col('Plant_Big', tk.col('F_Living', furn))
GX, GY = 0.55, 5.15
random.seed(11)
p = [tk.cyl('pot', GX, GY, 0, 0.42, 0.17, 0.24, terracotta, pc, segs=28, bevel=0.01),
     tk.cyl('rim', GX, GY, 0.4, 0.45, 0.255, 0.255, terracotta, pc, segs=28, bevel=0.01),
     tk.cyl('soil', GX, GY, 0.43, 0.44, 0.23, 0.23, soil, pc, segs=28)]
for k in range(13):
    a = math.radians(k * 137.5 + 20)
    hgt = 0.55 + 0.085 * k
    reach = 0.12 + 0.03 * k
    # arching stem in three segments
    pts = [V((GX, GY, 0.43))]
    for j in range(1, 4):
        f = j / 3
        pts.append(V((GX + math.cos(a) * reach * f * f * 1.6, GY + math.sin(a) * reach * f * f * 1.6, 0.43 + hgt * (f - 0.18 * f * f))))
    pts = [V((max(q.x, 0.2), max(q.y, 4.7), q.z)) for q in pts]
    for q0, q1 in zip(pts[:-1], pts[1:]):
        p.append(tk.rod('stem', q0, q1, 0.009, leaf2, pc, segs=6))
    tip = pts[-1]
    s = 0.2 - 0.006 * k
    tilt = 35 + 3 * k
    # heart-shaped leaf from two overlapping lobes and a pointed tip, drooping outward
    for sx in (-1, 1):
        p.append(tk.blob('lobe', (tip.x - math.sin(a) * sx * s * 0.33, tip.y + math.cos(a) * sx * s * 0.33, tip.z),
                         (s * 0.62, s * 0.5, 0.012), leaf if k % 3 else leaf2, pc, ry=tilt * 0.6, rz=math.degrees(a) + sx * 18, segs=18, rings=10))
    p.append(tk.blob('tipleaf', (tip.x + math.cos(a) * s * 0.42, tip.y + math.sin(a) * s * 0.42, tip.z - s * 0.2),
                     (s * 0.5, s * 0.34, 0.012), leaf if k % 3 else leaf2, pc, ry=tilt, rz=math.degrees(a), segs=18, rings=10))
tk.join(p, 'Plant_Big')

# ---------------- hall: real coats, a bag, a scarf ----------------
drop('Coat', 'Scarf', 'Bag')


def coat(name, y, m, lining, length=0.95):
    """A coat on a peg at wall x=6.11: sloped shoulders, hanging sleeves, collar, front opening, buttons."""
    x = 6.13
    q = [tk.soft('body', x, y - 0.21, 1.66 - length, x + 0.13, y + 0.21, 1.6, m, c, r=0.06, puff=0.015, cuts=8)]
    for sy in (-1, 1):
        sh = tk.soft('shoulder', x, y + sy * 0.12 - 0.11, 1.5, x + 0.13, y + sy * 0.12 + 0.11, 1.68, m, c, r=0.06, cuts=6)
        tk.rot(sh, rx=sy * -16, pivot=(x, y, 1.66))
        q.append(sh)
        sl = tk.soft('sleeve', x + 0.01, y + sy * 0.22 - 0.065, 1.66 - length * 0.78, x + 0.12, y + sy * 0.22 + 0.065, 1.6, m, c, r=0.052, cuts=6)
        tk.rot(sl, rx=sy * -5, pivot=(x, y + sy * 0.22, 1.6))
        q.append(sl)
        q.append(tk.soft('cuff', x + 0.005, y + sy * 0.265 - 0.07, 1.66 - length * 0.8, x + 0.125, y + sy * 0.265 + 0.07, 1.66 - length * 0.72, lining, c, r=0.03, cuts=4))
        col_ = tk.soft('collar', x + 0.09, y + sy * 0.065 - 0.06, 1.5, x + 0.15, y + sy * 0.065 + 0.06, 1.66, lining, c, r=0.028, cuts=5)
        tk.rot(col_, rx=sy * 24, pivot=(x + 0.12, y + sy * 0.065, 1.5))
        q.append(col_)
    q.append(tk.box('opening', x + 0.128, y - 0.008, 1.68 - length, x + 0.134, y + 0.008, 1.5, lining, c))
    for i in range(3):
        q.append(tk.blob('button', (x + 0.136, y + 0.035, 1.38 - 0.16 * i), (0.008, 0.016, 0.016), brass, c, segs=10, rings=6))
    q.append(tk.rod('loop', (6.12, y, 1.74), (x + 0.06, y, 1.66), 0.006, lining, c))
    return tk.join(q, name)


coat('Coat', 2.36, coatm, creamf)
coat('Coat_Short', 2.84, coat2, lilac, length=0.7)
# scarf draped over a peg: two tails of different length with fringe
q = []
for i, (dy, ln) in enumerate(((-0.035, 0.62), (0.04, 0.44))):
    q.append(tk.soft('tail', 6.125, 2.12 + dy - 0.04, 1.74 - ln, 6.165, 2.12 + dy + 0.04, 1.76, sage, c, r=0.018, cuts=5))
    for k in range(4):
        q.append(tk.box('fringe', 6.14, 2.12 + dy - 0.034 + 0.019 * k, 1.74 - ln - 0.05, 6.15, 2.12 + dy - 0.026 + 0.019 * k, 1.74 - ln, creamf, c))
    q.append(tk.box('stripe', 6.123, 2.12 + dy - 0.041, 1.74 - ln + 0.06, 6.167, 2.12 + dy + 0.041, 1.74 - ln + 0.09, creamf, c))
q.append(tk.soft('over', 6.11, 2.06, 1.74, 6.2, 2.18, 1.79, sage, c, r=0.022, cuts=5))
tk.join(q, 'Scarf')
# shoulder bag with a flap, clasp and a real strap loop
by = 3.08
q = [tk.soft('bag', 6.13, by - 0.15, 1.02, 6.24, by + 0.15, 1.3, lilac, c, r=0.045, puff=0.015, cuts=7),
     tk.soft('flap', 6.225, by - 0.155, 1.16, 6.25, by + 0.155, 1.31, PUR, c, r=0.012, cuts=5),
     tk.blob('clasp', (6.255, by, 1.18), (0.008, 0.02, 0.02), brass, c, segs=10, rings=6)]
for sy in (-1, 1):
    q.append(tk.rod('strap', (6.19, by + sy * 0.14, 1.29), (6.17, by + sy * 0.02, 1.74), 0.007, PUR, c))
tk.join(q, 'Bag')

# ---------------- bathroom: proper fixtures ----------------
drop('Toilet', 'Vanity', 'Towel_1', 'Towel_2', 'LaundryBasket_1', 'LaundryBasket_2', 'ShowerRail')
TX = 11.55
q = [tk.soft('cistern', TX - 0.2, 1.58, 0.44, TX + 0.2, 1.76, 0.84, enamel, c, r=0.05, cuts=7),
     tk.soft('cistern_lid', TX - 0.215, 1.575, 0.83, TX + 0.215, 1.775, 0.875, enamel, c, r=0.02, cuts=5),
     tk.blob('flush', (TX, 1.67, 0.878), (0.03, 0.03, 0.008), steel, c, segs=14, rings=6),
     tk.cyl('pedestal', TX, 1.95, 0.0, 0.26, 0.13, 0.17, enamel, c, segs=28, bevel=0.02),
     tk.blob('bowl', (TX, 2.0, 0.3), (0.2, 0.27, 0.14), enamel, c, segs=28, rings=16),
     tk.blob('seat', (TX, 2.01, 0.405), (0.205, 0.265, 0.022), enamel, c, segs=28, rings=8),
     tk.blob('lid', (TX, 2.01, 0.43), (0.2, 0.26, 0.018), white, c, segs=28, rings=8),
     tk.box('hinge', TX - 0.1, 1.74, 0.4, TX + 0.1, 1.78, 0.44, enamel, c, bevel=0.012)]
tk.join(q, 'Toilet')
# vanity with a smooth inset basin
q = [tk.box('cab', 9.2, 1.58, 0.14, 10.3, 2.05, 0.8, mint, c, bevel=0.018),
     tk.box('top', 9.17, 1.58, 0.8, 10.33, 2.08, 0.84, enamel, c, bevel=0.012)]
for i in range(2):
    x0 = 9.23 + 0.535 * i
    q.append(tk.box('door', x0, 2.05, 0.17, x0 + 0.52, 2.066, 0.77, enamel, c, bevel=0.008))
    for (a, b, z0, z1) in ((x0, x0 + 0.52, 0.17, 0.215), (x0, x0 + 0.52, 0.725, 0.77), (x0, x0 + 0.045, 0.17, 0.77), (x0 + 0.475, x0 + 0.52, 0.17, 0.77)):
        q.append(tk.box('rail', a, 2.066, z0, b, 2.071, z1, enamel, c))
    q.append(tk.box('pull', x0 + (0.42 if i == 0 else 0.07), 2.071, 0.5, x0 + (0.45 if i == 0 else 0.1), 2.09, 0.66, brass, c, bevel=0.008))
for x in (9.26, 10.24):
    for y in (1.64, 1.99):
        q.append(tk.cyl('leg', x, y, 0, 0.15, 0.018, 0.026, palew, c, segs=10))
van = tk.join(q, 'Vanity')
basin = tk.blob('Vanity_Basin', (9.75, 1.84, 0.87), (0.27, 0.19, 0.075), enamel, c, segs=36, rings=18)
tk.cut(basin, tk.box('cut', 9.3, 1.5, 0.88, 10.2, 2.2, 1.1, enamel, c))        # slice the top off the bowl shape
tk.cut(basin, tk.blob('cut', (9.75, 1.84, 0.895), (0.235, 0.155, 0.06), enamel, c, segs=36, rings=18))   # hollow it
q = [tk.cyl('tap', 9.75, 1.64, 0.84, 0.99, 0.016, 0.013, steel, c, segs=14),
     tk.rod('spout', (9.75, 1.64, 0.98), (9.75, 1.76, 0.97), 0.011, steel, c, segs=10),
     tk.blob('lever', (9.75, 1.63, 1.01), (0.014, 0.035, 0.01), steel, c, segs=10, rings=6)]
tk.join(q, 'Vanity_Tap')
# wall light above the mirror
tk.box('Bath_MirrorLamp_Base', 9.55, 1.58, 2.0, 9.95, 1.62, 2.05, steel, c, bevel=0.008)
tk.soft('Bath_MirrorLamp_Shade', 9.5, 1.62, 1.985, 10.0, 1.7, 2.065, shade, c, r=0.035, cuts=5)
# shower rail that returns to the wall
q = [tk.rod('rail', (11.0, 3.5, 2.05), (12.92, 3.5, 2.05), 0.012, steel, c),
     tk.rod('return', (11.0, 3.5, 2.05), (11.0, 4.42, 2.05), 0.012, steel, c),
     tk.blob('elbow', (11.0, 3.5, 2.05), (0.016, 0.016, 0.016), steel, c, segs=10, rings=6)]
for k in range(8):
    q.append(tk.cyl('ring', 11.06 + 0.075 * k, 3.5, 2.035, 2.065, 0.02, 0.02, steel, c, segs=10))
tk.join(q, 'ShowerRail')


def hung_towel(name, x0, x1, m, stripe, ln):
    """Towel folded over the rail at y=4.36, z=1.2: front and back layers, a rolled top and a stripe."""
    q = [tk.soft('front', x0, 4.325, 1.2 - ln, x1, 4.35, 1.21, m, c, r=0.011, cuts=6),
         tk.soft('back', x0 + 0.01, 4.37, 1.2 - ln * 0.7, x1 - 0.01, 4.395, 1.21, m, c, r=0.011, cuts=6),
         tk.soft('roll', x0, 4.325, 1.185, x1, 4.395, 1.235, m, c, r=0.024, cuts=6),
         tk.box('stripe', x0 - 0.001, 4.3235, 1.2 - ln + 0.05, x1 + 0.001, 4.3255, 1.2 - ln + 0.085, stripe, c),
         tk.box('stripe2', x0 - 0.001, 4.3235, 1.2 - ln + 0.1, x1 + 0.001, 4.3255, 1.2 - ln + 0.115, stripe, c)]
    return tk.join(q, name)


hung_towel('Towel_1', 10.02, 10.37, towel, white, 0.52)
hung_towel('Towel_2', 10.45, 10.78, towel2, white, 0.4)
# woven laundry baskets (smooth, with rims and handles)
for i, (x, y, m, cloth) in enumerate(((9.15, 4.1, rose, towel), (9.62, 4.14, towel2, creamf))):
    b = tk.cyl('LaundryBasket_%d' % (i + 1), x, y, 0, 0.42, 0.16, 0.21, m, c, segs=32, bevel=0.012)
    tk.cut(b, tk.cyl('cut', x, y, 0.04, 0.6, 0.145, 0.195, m, c, segs=32))
    q = [tk.cyl('rim', x, y, 0.4, 0.44, 0.222, 0.222, white, c, segs=32, bevel=0.012)]
    rimcut = tk.cyl('rc', x, y, 0.3, 0.6, 0.19, 0.19, white, c, segs=32)
    tk.cut(q[0], rimcut)
    for k in range(3):
        q.append(tk.cyl('band', x, y, 0.1 + 0.1 * k, 0.115 + 0.1 * k, 0.176 + 0.012 * k, 0.178 + 0.012 * k, white, c, segs=32))
    tk.join(q, 'LaundryBasket_%d_Trim' % (i + 1))
# a stool with a plant, stacked towels on a shelf, a bathrobe on a hook
q = [tk.cyl('seat', 10.75, 3.55, 0.4, 0.44, 0.17, 0.17, palew, c, segs=28, bevel=0.01)]
for k in range(3):
    a = math.radians(120 * k + 30)
    leg = tk.cyl('leg', 10.75 + 0.12 * math.cos(a), 3.55 + 0.12 * math.sin(a), 0, 0.41, 0.016, 0.022, palew, c, segs=10)
    tk.rot(leg, rx=-5 * math.sin(a), ry=5 * math.cos(a))
    q.append(leg)
tk.join(q, 'Bath_Stool')
random.seed(42)
q = [tk.cyl('pot', 10.75, 3.55, 0.44, 0.56, 0.07, 0.09, white, c, segs=20, bevel=0.006)]
for j in range(12):
    a = math.radians(j * 137.5)
    rr = 0.02 + 0.011 * j
    hh = 0.36 - 0.016 * j
    q.append(tk.blob('lf', (10.75 + rr * math.cos(a), 3.55 + rr * math.sin(a), 0.56 + hh * 0.5), (0.04, 0.02, hh * 0.5), leaf if j % 3 else leaf2, c,
                     rx=-math.sin(a) * (8 + j * 4.5), ry=math.cos(a) * (8 + j * 4.5), segs=14, rings=8))
tk.join(q, 'Bath_Plant')
q = [tk.box('shelf', 8.9, 4.26, 1.55, 9.75, 4.42, 1.58, palew, c, bevel=0.008)]
for b in (8.98, 9.67):
    q.append(tk.box('bracket', b - 0.012, 4.3, 1.43, b + 0.012, 4.42, 1.55, palew, c, bevel=0.005))
tk.join(q, 'Bath_TowelShelf')
for i, m in enumerate((towel, white, towel2)):
    tk.soft('Bath_FoldedTowel_%d' % (i + 1), 9.0, 4.28, 1.58 + 0.055 * i, 9.36, 4.41, 1.635 + 0.055 * i, m, c, r=0.024, cuts=5)
for i, m in enumerate((BLU, PINK)):
    rl = tk.cyl('Bath_RolledTowel_%d' % (i + 1), 0, 0, -0.07, 0.07, 0.045, 0.045, (towel2, towel)[i], c, segs=18, bevel=0.01)
    tk.rot(rl, rx=90, pivot=(0, 0, 0))
    for v in rl.data.vertices:
        v.co += V((9.5 + 0.11 * i, 4.34, 1.625))
    rl.data.update()
q = [tk.soft('robe', 12.7, 2.0, 0.75, 12.86, 2.34, 1.72, lilac, c, r=0.07, puff=0.015, cuts=8),
     tk.soft('sleeve', 12.71, 1.93, 1.0, 12.84, 2.05, 1.66, lilac, c, r=0.055, cuts=6), tk.soft('sleeve', 12.71, 2.29, 1.0, 12.84, 2.41, 1.66, lilac, c, r=0.055, cuts=6),
     tk.soft('belt', 12.695, 1.995, 1.2, 12.865, 2.345, 1.25, PUR, c, r=0.02, cuts=4),
     tk.rod('hook', (12.92, 2.17, 1.8), (12.82, 2.17, 1.76), 0.01, steel, c)]
tk.join(q, 'Bathrobe')
tk.soft('BathMat_2', 9.35, 2.2, 0, 10.15, 2.7, 0.025, towel2, c, r=0.012, cuts=4)

# ---------------- kitchen: more on the counters ----------------
CT = 0.94
q = [tk.soft('body', 2.02, 0.22, CT, 2.3, 0.4, CT + 0.19, rose, c, r=0.04, cuts=6),
     tk.box('slot', 2.07, 0.27, CT + 0.185, 2.25, 0.3, CT + 0.192, dark, c), tk.box('slot', 2.07, 0.33, CT + 0.185, 2.25, 0.36, CT + 0.192, dark, c),
     tk.box('lever', 2.3, 0.29, CT + 0.1, 2.33, 0.33, CT + 0.125, white, c, bevel=0.006),
     tk.soft('toast', 2.09, 0.272, CT + 0.15, 2.23, 0.298, CT + 0.25, M('toast', '#E3B272', paint=0.08, scale=20), c, r=0.012, cuts=4)]
tk.join(q, 'Toaster')
q = [tk.cyl('pot', 0.95, 0.3, CT, CT + 0.15, 0.055, 0.065, white, c, segs=20, bevel=0.006)]
for i, (m, ang) in enumerate(((palew, 20), (palew, 140), (steel, 260), (rose, 80))):
    a = math.radians(ang)
    tipp = (0.95 + 0.05 * math.cos(a), 0.3 + 0.05 * math.sin(a), CT + 0.33)
    q.append(tk.rod('handle', (0.95, 0.3, CT + 0.03), tipp, 0.007, m, c, segs=6))
    q.append(tk.blob('head', tipp, (0.028, 0.012, 0.04), m, c, rz=ang, segs=10, rings=6))
tk.join(q, 'UtensilPot')
# open shelf with crockery between the window and the wall cabinet, and mugs on hooks under it
q = [tk.box('shelf', 3.72, 0.08, 1.56, 4.0, 0.34, 1.59, caramel, c, bevel=0.008)]
tk.join(q, 'Kitchen_OpenShelf_Stub')
q = [tk.box('rail', 0.72, 0.085, 1.38, 1.88, 0.1, 1.42, caramel, c, bevel=0.008)]
CER = [M('ceramic_%d' % i, h, rough=0.4, paint=0.03) for i, h in enumerate(['#FFD9DE', '#F6F0E8', '#BFE0D0', '#FBE3A8', '#D9C2EE'])]
for i in range(5):
    x = 0.86 + 0.22 * i
    q.append(tk.rod('hook', (x, 0.1, 1.4), (x, 0.14, 1.36), 0.005, brass, c, segs=6))
    q.append(tk.cyl('mug', x, 0.15, 1.24, 1.325, 0.034, 0.038, CER[i], c, segs=16, bevel=0.004))
    h_ = tk.cyl('handle', 0, 0, -0.006, 0.006, 0.024, 0.024, CER[i], c, segs=12)
    tk.rot(h_, ry=90, pivot=(0, 0, 0))
    for v in h_.data.vertices:
        v.co += V((x, 0.15, 1.345))
    q.append(h_)
tk.join(q, 'HangingMugs')
q = [tk.box('rack', 3.3, 0.2, CT, 3.75, 0.56, CT + 0.02, steel, c, bevel=0.006)]
for i in range(7):
    q.append(tk.rod('wire', (3.33 + 0.065 * i, 0.22, CT + 0.02), (3.33 + 0.065 * i, 0.22, CT + 0.12), 0.004, steel, c, segs=5))
    q.append(tk.rod('wire', (3.33 + 0.065 * i, 0.54, CT + 0.02), (3.33 + 0.065 * i, 0.54, CT + 0.12), 0.004, steel, c, segs=5))
tk.join(q, 'DishRack')

# ---------------- living room: a blanket, magazines, snacks ----------------
bl = tk.soft('Blanket', 4.55, 8.25, 0.47, 5.45, 9.0, 0.515, rose, c, r=0.02, puff=0.012, cuts=10)
bl2 = tk.soft('Blanket_Fall', 5.3, 8.3, 0.47, 5.66, 8.95, 0.9, rose, c, r=0.03, puff=0.01, cuts=8)
q = [bl, bl2]
for i in range(6):
    q.append(tk.box('stripe', 4.56 + 0.15 * i, 8.249, 0.4705, 4.6 + 0.15 * i, 9.001, 0.5165, creamf, c))
tk.join(q, 'Blanket')
for i, (m, rz) in enumerate(((PINK, 12), (SKY, -8), (YEL, 25))):
    mg = tk.box('Magazine_%d' % (i + 1), 3.56, 7.6, 0.165 + 0.058 + 0.008 * i, 3.76, 7.88, 0.165 + 0.064 + 0.008 * i, m, c, bevel=0.002, segs=1)
    tk.rot(mg, rz=rz)
q = [tk.cyl('bowl', 3.95, 7.72, 0.42, 0.48, 0.07, 0.11, CER[3], c, segs=22, bevel=0.004)]
random.seed(14)
for i in range(12):
    q.append(tk.blob('popcorn', (3.95 + random.uniform(-0.07, 0.07), 7.72 + random.uniform(-0.07, 0.07), 0.49 + random.uniform(0, 0.02)), (0.02, 0.02, 0.017), paper, c, segs=8, rings=6))
tk.join(q, 'PopcornBowl')

# ---------------- bedroom: make it hers ----------------
# posters above the desk and by the dressing table
for n, side, plane, u, z, w, h, st in [('Poster_1', 'S', 4.58, 10.9, 2.0, 0.5, 0.7, 'cat'), ('Poster_2', 'S', 4.58, 9.2, 2.25, 0.6, 0.42, 'sunset'),
                                        ('Poster_3', 'W', 8.08, 5.6, 1.7, 0.55, 0.75, 'stars'), ('Poster_4', 'E', 12.92, 8.9, 1.75, 0.5, 0.7, 'heart'),
                                        ('Poster_5', 'E', 12.92, 5.5, 1.6, 0.6, 0.45, 'landscape')]:
    picture(n, side, plane, u, z, w, h, st, inset=0.003)
# corkboard with photos, notes and string, on the west wall by the door
tk.box('Pinboard', 8.08, 6.0, 1.25, 8.1, 6.85, 1.85, cork, c, bevel=0.004, segs=1)
q = []
for y0, y1, z0, z1 in ((5.98, 6.87, 1.23, 1.26), (5.98, 6.87, 1.84, 1.87), (5.98, 6.01, 1.23, 1.87), (6.84, 6.87, 1.23, 1.87)):
    q.append(tk.box('edge', 8.08, y0, z0, 8.108, y1, z1, palew, c, bevel=0.004, segs=1))
tk.join(q, 'Pinboard_Frame')
random.seed(77)
notes = []
for i in range(9):
    yy = 6.1 + (i % 3) * 0.26 + random.uniform(-0.03, 0.03)
    zz = 1.38 + (i // 3) * 0.18 + random.uniform(-0.02, 0.02)
    w_, h_ = random.choice(((0.11, 0.11), (0.14, 0.1), (0.1, 0.14)))
    st = ['heart', 'landscape', 'flower', 'cat', 'sunset', 'abstract'][i % 6]
    o = tk.flat('note', (8.1005 + 0.0004 * i, yy, zz), (0, 1, 0), (0, 0, 1), [('rect', 0, 0, w_ + 0.02, h_ + 0.03, paper)] + art(st, w_, h_), c)
    tk.rot(o, rx=random.uniform(-9, 9))
    notes.append(o)
    notes.append(tk.blob('pin', (8.108, yy, zz + h_ / 2 + 0.008), (0.008, 0.008, 0.008), RED if i % 2 else YEL, c, segs=8, rings=5))
tk.join(notes, 'Pinboard_Notes')
# cardigan over the desk chair, diary and pen on the desk, slippers by the bed
CX, CY = 11.75, 7.2
cd = tk.soft('Cardigan', CX - 0.31, CY - 0.23, 0.62, CX - 0.17, CY + 0.23, 1.04, lilac, c, r=0.055, puff=0.01, cuts=8)
sl1 = tk.soft('s', CX - 0.3, CY - 0.3, 0.5, CX - 0.2, CY - 0.2, 0.98, lilac, c, r=0.04, cuts=5)
sl2 = tk.soft('s', CX - 0.3, CY + 0.2, 0.56, CX - 0.2, CY + 0.3, 0.98, lilac, c, r=0.04, cuts=5)
cdj = tk.join([cd, sl1, sl2], 'Cardigan')
tk.rot(cdj, rz=-160, pivot=(CX, CY, 0))
q = [tk.box('cover', 12.38, 7.72, 0.76, 12.52, 7.92, 0.785, RED, c, bevel=0.005, segs=2),
     tk.box('pages', 12.385, 7.725, 0.764, 12.515, 7.915, 0.781, paper, c),
     tk.box('band', 12.44, 7.719, 0.759, 12.455, 7.921, 0.7865, YEL, c),
     tk.blob('lock', (12.521, 7.82, 0.772), (0.006, 0.014, 0.012), brass, c, segs=8, rings=5)]
tk.join(q, 'Diary')
for i, sy in enumerate((-0.07, 0.07)):
    q = [tk.blob('sole', (9.75 + sy, 8.72, 0.02), (0.05, 0.12, 0.016), PINK, c, segs=14, rings=6),
         tk.blob('upper', (9.75 + sy, 8.77, 0.05), (0.052, 0.07, 0.04), PINK, c, segs=14, rings=8),
         tk.blob('pom', (9.75 + sy, 8.8, 0.095), (0.022, 0.022, 0.022), paper, c, segs=10, rings=6)]
    o = tk.join(q, 'Slipper_%d' % (i + 1))
    tk.rot(o, rz=(-8, 6)[i], pivot=(9.75 + sy, 8.72, 0))

# ---------------- the eerie mood's small wrong details (only shown in that mood) ----------------
bear = M('plush_bear', '#AA7744', paint=0.06, scale=9)
bearl = M('plush_bear_light', '#E9CFA8', paint=0.05, scale=9)
bunny = M('plush_bunny', '#FBEFF2', paint=0.04, scale=9)
redshoe = M('shoe_wrong', '#7A1626', paint=0.05)


def plush(name, x, y, z, s, body, accent, ears, rz):
    q = [tk.blob('body', (x, y, z + 0.11 * s), (0.1 * s, 0.09 * s, 0.12 * s), body, c),
         tk.blob('head', (x, y - 0.01 * s, z + 0.29 * s), (0.095 * s, 0.09 * s, 0.085 * s), body, c),
         tk.blob('snout', (x, y - 0.085 * s, z + 0.27 * s), (0.04 * s, 0.03 * s, 0.03 * s), accent, c, segs=10, rings=6),
         tk.blob('nose', (x, y - 0.112 * s, z + 0.28 * s), (0.012 * s, 0.008 * s, 0.009 * s), dark, c, segs=8, rings=5)]
    for sx in (-1, 1):
        q.append(tk.blob('eye', (x + sx * 0.038 * s, y - 0.082 * s, z + 0.31 * s), (0.013 * s, 0.008 * s, 0.016 * s), dark, c, segs=8, rings=5))
        if ears == 'round':
            q.append(tk.blob('ear', (x + sx * 0.07 * s, y, z + 0.365 * s), (0.035 * s, 0.02 * s, 0.035 * s), body, c, segs=10, rings=6))
        else:
            q.append(tk.blob('ear', (x + sx * 0.04 * s, y + 0.01 * s, z + 0.44 * s), (0.022 * s, 0.016 * s, 0.09 * s), body, c, ry=sx * 10, segs=10, rings=8))
        q.append(tk.blob('arm', (x + sx * 0.1 * s, y - 0.03 * s, z + 0.15 * s), (0.035 * s, 0.035 * s, 0.07 * s), body, c, ry=sx * -28, segs=10, rings=6))
        q.append(tk.blob('leg', (x + sx * 0.06 * s, y - 0.09 * s, z + 0.035 * s), (0.04 * s, 0.07 * s, 0.038 * s), body, c, rz=sx * 14, segs=10, rings=6))
    o = tk.join(q, name)
    tk.rot(o, rz=rz, pivot=(x, y, z))
    return o


# the bear now sits on the back of the sofa, facing the front door; the bunny waits in the hall
plush('Eerie_Bear_Sofa', 5.48, 7.7, 0.86, 1.3, bear, bearl, 'round', 90)       # faces east, toward whoever walks in
plush('Eerie_Bunny_Hall', 7.0, 3.4, 0.0, 1.15, bunny, PINK, 'long', 0)        # faces the front door
plush('Eerie_Bear_Doorway', 8.6, 7.5, 0.0, 0.8, bearl, paper, 'round', 90)     # just inside her bedroom door
for i, sx in enumerate((-0.06, 0.06)):   # a pair of shoes that isn't yours or hers, pointing inward
    q = [tk.blob('sole', (7.0 + sx, 1.05, 0.035), (0.05, 0.13, 0.018), dark, c, segs=12, rings=6),
         tk.blob('toe', (7.0 + sx, 1.1, 0.06), (0.048, 0.07, 0.036), redshoe, c, segs=12, rings=8),
         tk.blob('heel', (7.0 + sx, 0.99, 0.07), (0.044, 0.055, 0.05), redshoe, c, segs=12, rings=8)]
    tk.join(q, 'Eerie_Shoe_%d' % (i + 1))
# every bar stool cushion has a single card left on it
card_face = M('card_face', '#FFFDF8', paint=0)
for i, x in enumerate((3.3, 4.1, 4.9)):
    tk.box('Eerie_Card_%d' % (i + 1), x - 0.031, 4.955, 0.781, x + 0.031, 5.045, 0.782, card_face, c)
print('round two done')
