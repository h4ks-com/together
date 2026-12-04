"""Round three: clothing with real silhouettes, a claw-foot tub, a proper bed, clutter that shows someone lives here.
Runs after b21; removes what it replaces. Re-runnable through build_all."""
import bpy, math, random, tk

M = tk.mat
V = tk.Vector
furn = tk.col('Furniture')
tk.clear('Round3')
c = tk.col('Round3', furn)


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
palew = M('wood_pale', '#E8C9A8', scale=2)
caramel = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
enamel = M('enamel_white', '#FBFAF7', rough=0.3, paint=0.02)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
lilac = M('fabric_lilac_robe', '#D9C2EE', paint=0.05, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
coatm = M('fabric_coat', '#C98B7A', paint=0.06, scale=5)
navy = M('fabric_coat_navy', '#5B6FA3', paint=0.06, scale=5)
mustard = M('fabric_mustard', '#E8B64C', paint=0.06, scale=5)
linen = M('fabric_linen_white', '#FFF9F5', paint=0.03, scale=5)
duvet = M('fabric_duvet_bed', '#FFC2CB', paint=0.05, scale=4)
blush = M('fabric_blush', '#E1C7CC', paint=0.05, scale=5)
whitep = M('paint_whitepink', '#ECDEDC', paint=0.03)
paper = M('paper', '#FFFDF6', paint=0.01)
INK = [M('ink_%d' % i, h, paint=0.03) for i, h in enumerate(
    ['#FF8899', '#FFD27A', '#7FC8A9', '#7FA6D9', '#C9A0DC', '#F6F0E8', '#5B4A6B', '#FFB38A', '#EE5577', '#9BD0F5'])]
PINK, YEL, GRN, BLU, PUR, WHT, DRK, PCH, RED, SKY = INK
GLOW = [M('pc_art_%d' % i, h, paint=0, emit=h, emit_strength=1.3) for i, h in enumerate(['#9BD0F5', '#FFD27A', '#7FC8A9', '#FF8899', '#F6F0E8', '#5B6FA3'])]

# ---------------- hall: garments built as lofted bodies, not padded slabs ----------------
drop('Coat', 'Coat_Short', 'Bag', 'Bathrobe')


def garment(name, x, y, m, trim, length, hood=False, belt=None, wall='W'):
    """A coat hanging from a peg. It hangs flat against the wall: wide across the shoulders, thin front to back,
    narrow at the neck, flaring slightly to the hem, with sleeves hanging at the sides and open lapels."""
    top = 1.66
    sx = 1 if wall == 'W' else -1          # which way the front faces (away from the wall)
    cx = x + sx * 0.055
    body = tk.loft('body', [((cx, y, top - length), 0.05, 0.23), ((cx, y, top - length + 0.05), 0.058, 0.235),
                            ((cx, y, top - length * 0.55), 0.056, 0.205), ((cx, y, top - 0.2), 0.058, 0.2),
                            ((cx, y, top - 0.08), 0.055, 0.215), ((cx, y, top - 0.02), 0.045, 0.16), ((cx, y, top + 0.02), 0.03, 0.07)], m, c, p=3.2)
    q = [body]
    for sy in (-1, 1):
        sl = tk.loft('sleeve', [((cx, y + sy * 0.27, top - length * 0.72), 0.04, 0.05), ((cx, y + sy * 0.262, top - length * 0.45), 0.044, 0.055),
                                ((cx, y + sy * 0.24, top - 0.14), 0.048, 0.062), ((cx, y + sy * 0.2, top - 0.05), 0.042, 0.05)], m, c, n=16, p=2.4)
        q.append(sl)
        q.append(tk.loft('cuff', [((cx, y + sy * 0.27, top - length * 0.72 - 0.035), 0.043, 0.054), ((cx, y + sy * 0.27, top - length * 0.72 + 0.02), 0.045, 0.056)], trim, c, n=16, p=2.4))
        # lapel: a flat triangle-ish panel turned back from the opening
        lp = tk.flat('lapel', (cx + sx * 0.0595, y + sy * 0.055, top - 0.2), (0, sx, 0), (0, 0, 1),
                     [('disc', 0, 0, 0.06, 0.17, trim, 90, 270) if sy * sx > 0 else ('disc', 0, 0, 0.06, 0.17, trim, -90, 90)], c)
        q.append(lp)
    # front opening and hem line, as drawn seams
    q.append(tk.box('seam', cx + sx * 0.058 - 0.002, y - 0.004, top - length + 0.02, cx + sx * 0.058 + 0.002, y + 0.004, top - 0.34, trim, c))
    if belt:
        q.append(tk.loft('belt', [((cx, y, top - length * 0.52), 0.06, 0.212), ((cx, y, top - length * 0.52 + 0.045), 0.06, 0.208)], belt, c, p=3.2))
    if hood:
        q.append(tk.blob('hood', (x + sx * 0.05, y, top - 0.06), (0.06, 0.15, 0.13), m, c, segs=20, rings=12))
        q.append(tk.blob('hood_in', (x + sx * 0.09, y, top - 0.07), (0.03, 0.11, 0.095), trim, c, segs=18, rings=10))
    q.append(tk.rod('loop', (x, y, 1.75), (x + sx * 0.05, y, top + 0.02), 0.005, trim, c))
    return tk.join(q, name)


garment('Coat', 6.115, 2.36, coatm, creamf, 0.98, belt=M('fabric_coat_dark', '#9E6253', paint=0.05))
garment('Coat_Short', 6.115, 2.84, mustard, creamf, 0.72, hood=True)
garment('Bathrobe', 12.915, 2.17, lilac, PUR, 0.95, belt=PUR, wall='E')
# tote bag: trapezoid body, two looped handles, a stitched patch
by = 3.1
q = [tk.loft('tote', [((6.155, by, 1.0), 0.03, 0.15), ((6.16, by, 1.03), 0.045, 0.17), ((6.16, by, 1.3), 0.04, 0.155), ((6.155, by, 1.33), 0.03, 0.15)], creamf, c, p=4),
     tk.flat('patch', (6.2005, by, 1.16), (0, 1, 0), (0, 0, 1), [('disc', 0, 0, 0.07, 0.07, PINK), ('disc', 0, 0, 0.035, 0.035, YEL)], c)]
for sy in (-1, 1):
    pts = [(6.16, by + sy * 0.1, 1.32), (6.15, by + sy * 0.08, 1.5), (6.135, by + sy * 0.04, 1.66), (6.125, by, 1.75)]
    for a, b in zip(pts[:-1], pts[1:]):
        q.append(tk.rod('handle', a, b, 0.007, PCH, c, segs=6))
tk.join(q, 'Bag')
# shoe jumble and a key hook for an arrival focal point
q = [tk.box('plate', 6.08, 1.82, 1.38, 6.095, 1.98, 1.44, caramel, c, bevel=0.006)]
for i in range(3):
    yy = 1.85 + 0.05 * i
    q.append(tk.rod('hook', (6.095, yy, 1.41), (6.115, yy, 1.4), 0.004, brass, c, segs=5))
q.append(tk.rod('ring', (6.115, 1.85, 1.4), (6.117, 1.85, 1.33), 0.003, steel, c, segs=5))
q.append(tk.blob('fob', (6.118, 1.85, 1.31), (0.006, 0.02, 0.025), RED, c, segs=10, rings=6))
q.append(tk.box('key', 6.116, 1.862, 1.27, 6.119, 1.872, 1.335, brass, c))
tk.join(q, 'KeyHooks')

# ---------------- bathroom: claw-foot tub with a rolled rim ----------------
rim = tk.loft('Bathtub_Rim', [((11.975, 3.985, 0.55), 0.955, 0.465), ((11.975, 3.985, 0.6), 0.975, 0.485), ((11.975, 3.985, 0.635), 0.955, 0.465)], enamel, c, n=40, p=3.6)
tk.cut(rim, tk.loft('cut', [((11.975, 3.985, 0.4), 0.82, 0.33), ((11.975, 3.985, 0.8), 0.82, 0.33)], enamel, c, n=40, p=3.6))
q = []
for dx in (-0.72, 0.72):
    for dy in (-0.3, 0.3):
        q.append(tk.blob('foot', (11.975 + dx, 3.985 + dy, 0.05), (0.07, 0.07, 0.07), brass, c, segs=14, rings=10))
tk.join(q, 'Bathtub_Feet')
# mirror cabinet clutter and a laundry rack to fill the empty floor
q = []
for i in range(2):
    x0 = 12.15 + 0.0
    for k in range(5):
        z = 0.25 + 0.17 * k
        q.append(tk.rod('bar', (12.05, 2.45 + i * 0.5, z), (12.75, 2.45 + i * 0.5, z), 0.008, white, c, segs=6)) if k in (2, 4) else None
for (px, py) in ((12.05, 2.45), (12.75, 2.45), (12.05, 2.95), (12.75, 2.95)):
    q.append(tk.rod('leg', (px, py, 0), (px, py, 0.95), 0.01, white, c, segs=6))
for px in (12.05, 12.75):
    q.append(tk.rod('top', (px, 2.45, 0.93), (px, 2.95, 0.93), 0.008, white, c, segs=6))
for k in range(5):
    q.append(tk.rod('line', (12.05, 2.5 + 0.1 * k, 0.93), (12.75, 2.5 + 0.1 * k, 0.93), 0.005, white, c, segs=5))
tk.join([o for o in q if o], 'LaundryRack')
random.seed(6)
for i, (m, yy, ln) in enumerate(((PINK, 2.5, 0.45), (SKY, 2.7, 0.3), (YEL, 2.9, 0.38), (WHT, 2.6, 0.2))):
    x0 = 12.1 + 0.15 * i
    tk.soft('Laundry_Hung_%d' % (i + 1), x0, yy - 0.012, 0.93 - ln, x0 + 0.22, yy + 0.012, 0.945, m, c, r=0.01, cuts=5)

# ---------------- bedroom: a real bed ----------------
drop('Bed_Frame', 'Bed_Mattress', 'Bed_Duvet', 'Bed_Pillow_1', 'Bed_Pillow_2', 'Bed_Cushion_Heart', 'Rug_Bedside', 'Slipper_1', 'Slipper_2', 'Books_Bedside')
BX0, BX1, BY0, BY1 = 9.28, 11.44, 8.6, 10.4       # 2.16 long, 1.95 wide: a proper double, head at the west end
q = [tk.soft('base', BX0, BY0, 0.08, BX1, BY1, 0.34, whitep, c, r=0.07, cuts=6),
     tk.loft('headboard', [((BX0 + 0.06, (BY0 + BY1) / 2, 0.1), 0.085, 1.0), ((BX0 + 0.06, (BY0 + BY1) / 2, 0.95), 0.09, 1.0),
                           ((BX0 + 0.06, (BY0 + BY1) / 2, 1.2), 0.085, 0.86), ((BX0 + 0.06, (BY0 + BY1) / 2, 1.32), 0.06, 0.55)], blush, c, n=36, p=3.0)]
for k in range(3):   # button tufts on the headboard
    for j in range(2):
        q.append(tk.blob('tuft', (BX0 + 0.148, BY0 + 0.45 + 0.52 * k, 0.72 + 0.26 * j), (0.012, 0.03, 0.03), whitep, c, segs=10, rings=6))
for x in (BX0 + 0.12, BX1 - 0.12):
    for y in (BY0 + 0.12, BY1 - 0.12):
        q.append(tk.cyl('foot', x, y, 0, 0.1, 0.04, 0.055, caramel, c, segs=14))
tk.join(q, 'Bed_Frame')
tk.soft('Bed_Mattress', BX0 + 0.14, BY0 + 0.03, 0.3, BX1 - 0.03, BY1 - 0.03, 0.56, linen, c, r=0.085, puff=0.012)
# a thick duvet: plump, quilted into fat channels, spilling over the open side, top folded back
q = []
ch = 5
L0, L1 = BX0 + 0.82, BX1 + 0.03
for k in range(ch):
    a = L0 + (L1 - L0) * k / ch
    b = L0 + (L1 - L0) * (k + 1) / ch
    q.append(tk.soft('channel', a - 0.012, BY0 - 0.1, 0.5, b + 0.012, BY1 - 0.02, 0.72, duvet, c, r=0.1, puff=0.035, cuts=8))
q.append(tk.soft('spill', L0 + 0.05, BY0 - 0.14, 0.16, L1 - 0.02, BY0 + 0.04, 0.66, duvet, c, r=0.085, puff=0.03, cuts=8))
q.append(tk.soft('fold', L0 - 0.16, BY0 - 0.09, 0.56, L0 + 0.14, BY1 - 0.03, 0.74, linen, c, r=0.085, puff=0.03, cuts=8))
tk.join(q, 'Bed_Duvet')
for i, (y0, y1, rz) in enumerate(((BY0 + 0.12, BY0 + 0.92, 6), (BY0 + 1.0, BY1 - 0.1, -5))):
    o = tk.soft('Bed_Pillow_%d' % (i + 1), BX0 + 0.2, y0, 0.56, BX0 + 0.72, y1, 0.76, linen, c, r=0.095, puff=0.06)
    tk.rot(o, ry=-16)
    tk.rot(o, rz=rz)
o = tk.soft('Bed_Cushion_Heart', BX0 + 0.56, BY0 + 0.7, 0.62, BX0 + 0.72, BY0 + 1.2, 1.06, rose, c, r=0.075, puff=0.08, cuts=7)
tk.rot(o, ry=-26)
o = tk.soft('Bed_Cushion_Round', BX0 + 0.5, BY0 + 0.25, 0.62, BX0 + 0.64, BY0 + 0.63, 0.98, PUR, c, r=0.068, puff=0.08, cuts=7)
tk.rot(o, ry=-22)
tk.rot(o, rz=14)
# rug, slippers and a book pile on the open side of the bed
q = [tk.soft('rug', 9.6, 6.95, 0, 11.5, 8.25, 0.018, blush, c, r=0.009, cuts=3), tk.box('in', 9.72, 7.07, 0.0185, 11.38, 8.13, 0.02, linen, c)]
for k in range(8):
    q.append(tk.box('stripe', 9.8 + 0.2 * k, 7.07, 0.02, 9.86 + 0.2 * k, 8.13, 0.021, PINK, c))
tk.join(q, 'Rug_Bedside')
for i, sy in enumerate((-0.07, 0.07)):
    q = [tk.blob('sole', (10.0 + sy, 8.2, 0.02), (0.05, 0.12, 0.016), PINK, c, segs=14, rings=6),
         tk.blob('upper', (10.0 + sy, 8.25, 0.05), (0.052, 0.07, 0.04), PINK, c, segs=14, rings=8),
         tk.blob('pom', (10.0 + sy, 8.28, 0.095), (0.022, 0.022, 0.022), paper, c, segs=10, rings=6)]
    o = tk.join(q, 'Slipper_%d' % (i + 1))
    tk.rot(o, rz=(-8, 6)[i], pivot=(10.0 + sy, 8.2, 0))

# ---------------- bedroom: desktop wallpaper, shelf trinkets, beanbag, manga stacks, floor lamp ----------------
tk.flat('PC_Wallpaper', (12.6565, 7.25, 1.09), (0, -1, 0), (0, 0, 1),
        [('rect', 0, 0, 0.65, 0.37, GLOW[0]), ('disc', 0.18, 0.08, 0.05, 0.05, GLOW[1]), ('disc', -0.1, -0.185, 0.3, 0.2, GLOW[2], 0, 180),
         ('disc', 0.2, -0.185, 0.22, 0.13, GLOW[5], 0, 180), ('rect', 0, -0.17, 0.65, 0.03, GLOW[4]),
         ('rect', -0.27, 0.13, 0.05, 0.05, GLOW[3]), ('rect', -0.27, 0.06, 0.05, 0.05, GLOW[1]), ('rect', -0.27, -0.01, 0.05, 0.05, GLOW[4])], c)
# beanbag by the floor nook
bb = tk.loft('Beanbag', [((8.75, 4.95, 0.0), 0.3, 0.3), ((8.75, 4.95, 0.1), 0.42, 0.42), ((8.75, 4.95, 0.32), 0.4, 0.4),
                         ((8.72, 4.93, 0.5), 0.3, 0.3), ((8.7, 4.92, 0.62), 0.16, 0.16)], M('fabric_beanbag', '#C9A0DC', paint=0.06, scale=5), c, n=28, p=2.2)
BOOKS = [M('book_%d' % i, h, paint=0.04) for i, h in enumerate(
    ['#EE5577', '#F0B686', '#99BB77', '#66BBAA', '#F2DCC4', '#C9A0DC', '#FFCCCC', '#7FA6D9', '#E8C36A', '#B56B6B'])]


def stack(name, x, y, z, n, seed, w=0.13, d=0.19):
    random.seed(seed)
    q = []
    zz = z
    for i in range(n):
        h = random.uniform(0.016, 0.024)
        b = tk.box('bk', x - w / 2, y - d / 2, zz, x + w / 2, y + d / 2, zz + h, random.choice(BOOKS), c, bevel=0.003, segs=1)
        q.append(tk.box('pages', x - w / 2 + 0.004, y - d / 2 + 0.004, zz + 0.003, x + w / 2 + 0.001, y + d / 2 - 0.004, zz + h - 0.003, paper, c))
        tk.rot(b, rz=random.uniform(-14, 14), pivot=(x, y, zz))
        tk.rot(q[-1], rz=random.uniform(-3, 3), pivot=(x, y, zz))
        q.append(b)
        zz += h
    return tk.join(q, name)


stack('Manga_1', 9.2, 5.1, 0.0, 9, 31)
stack('Manga_2', 9.42, 5.02, 0.0, 5, 32)
stack('Manga_3', 11.7, 8.6, 0.0, 7, 33)
stack('Manga_Desk', 12.6, 6.72, 0.76, 4, 34)
# standing floor lamp in the reading corner by the wardrobe
shade = M('lamp_shade_pink', '#FFE3DF', paint=0.03, emit='#FFC9A8', emit_strength=2.5)
q = [tk.cyl('base', 8.4, 5.4, 0, 0.03, 0.16, 0.14, brass, c, segs=28, bevel=0.008), tk.cyl('pole', 8.4, 5.4, 0.03, 1.45, 0.012, 0.012, brass, c, segs=10)]
tk.join(q, 'Bedroom_FloorLamp')
tk.cyl('Bedroom_FloorLamp_Shade', 8.4, 5.4, 1.32, 1.66, 0.22, 0.14, shade, c, segs=32)
# trinkets on the shelf tower
for i, (x, z, m) in enumerate(((12.55, 0.648, PINK), (12.2, 1.078, YEL), (12.7, 1.508, SKY), (11.75, 1.928, GRN))):
    tk.soft('Shelf_Box_%d' % (i + 1), x - 0.09, 10.2, z, x + 0.09, 10.38, z + 0.13, m, c, r=0.019, cuts=4)
    tk.box('Shelf_Box_%d_Lid' % (i + 1), x - 0.095, 10.195, z + 0.11, x + 0.095, 10.385, z + 0.14, WHT, c, bevel=0.008, segs=2)
tk.blob('Shelf_Globe', (11.75, 10.28, 1.2), (0.09, 0.09, 0.09), SKY, c, segs=24, rings=14)
tk.cyl('Shelf_Globe_Stand', 11.75, 10.28, 1.078, 1.12, 0.05, 0.03, brass, c, segs=16)
tk.flat('Shelf_Globe_Land', (11.75, 10.189, 1.2), (1, 0, 0), (0, 0, 1), [('disc', -0.02, 0.01, 0.04, 0.05, GRN), ('disc', 0.035, -0.03, 0.025, 0.03, GRN)], c)
# hoodie thrown over the bed's foot, a snack bag and charger cable on the floor nook table
hd = tk.loft('Hoodie', [((11.3, 9.0, 0.6), 0.16, 0.3), ((11.36, 9.0, 0.66), 0.2, 0.32), ((11.46, 9.0, 0.62), 0.07, 0.3), ((11.5, 9.0, 0.3), 0.045, 0.27)],
             M('fabric_hoodie', '#7FC8A9', paint=0.06, scale=5), c, n=24, p=3)
q = [tk.loft('bag', [((9.86, 6.15, 0.35), 0.04, 0.07), ((9.86, 6.15, 0.42), 0.055, 0.08), ((9.86, 6.15, 0.52), 0.03, 0.085), ((9.86, 6.15, 0.55), 0.004, 0.085)], RED, c, n=16, p=3),
     tk.flat('label', (9.86, 6.069, 0.44), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.03, 0.03, YEL)], c)]
sb = tk.join(q, 'SnackBag')
tk.rot(sb, rz=25, pivot=(9.86, 6.15, 0.35))

# ---------------- living room and kitchen: mid-use clutter ----------------
drop('Blanket')
q = [tk.loft('heap', [((5.0, 8.6, 0.47), 0.42, 0.34), ((5.02, 8.62, 0.53), 0.36, 0.3), ((5.08, 8.66, 0.6), 0.2, 0.18), ((5.1, 8.68, 0.64), 0.08, 0.07)], rose, c, n=26, p=2.3),
     tk.loft('fall', [((5.3, 8.6, 0.5), 0.1, 0.3), ((5.42, 8.6, 0.8), 0.07, 0.31), ((5.52, 8.6, 0.88), 0.05, 0.31), ((5.63, 8.6, 0.7), 0.035, 0.3), ((5.64, 8.6, 0.42), 0.03, 0.29)], rose, c, n=22, p=3.2)]
for k in range(5):
    q.append(tk.box('fringe', 5.628, 8.34 + 0.12 * k, 0.37, 5.65, 8.37 + 0.12 * k, 0.43, creamf, c))
tk.join(q, 'Blanket')
# dishes left in the sink, photos and magnets on the fridge, a cable on the sofa
CER = [M('ceramic_%d' % i, h, rough=0.4, paint=0.03) for i, h in enumerate(['#FFD9DE', '#F6F0E8', '#BFE0D0', '#FBE3A8', '#D9C2EE'])]
q = [tk.cyl('plate', 2.62, 0.4, 0.905, 0.915, 0.1, 0.1, CER[1], c, segs=24), tk.cyl('plate', 2.65, 0.38, 0.915, 0.925, 0.095, 0.095, CER[0], c, segs=24),
     tk.cyl('bowl', 2.98, 0.42, 0.905, 0.96, 0.05, 0.08, CER[2], c, segs=20), tk.cyl('glass', 3.1, 0.3, 0.905, 1.0, 0.03, 0.035, CER[4], c, segs=14),
     tk.rod('spoon', (2.9, 0.35, 0.93), (3.04, 0.47, 0.99), 0.005, steel, c, segs=6)]
tk.join(q, 'SinkDishes')
shots = []
for i, (dx, dz, st, rz) in enumerate(((0.12, 1.72, PINK, 6), (0.3, 1.78, SKY, -5), (0.5, 1.7, YEL, 4), (0.2, 1.5, GRN, -8), (0.45, 1.05, PCH, 5), (0.22, 0.9, PUR, -4))):
    o = tk.flat('photo', (5.22 + dx, 0.811 + 0.0006 * i, dz), (-1, 0, 0), (0, 0, 1),
                [('rect', 0, 0, 0.1, 0.12, paper), ('rect', 0, 0.012, 0.08, 0.08, st), ('disc', 0, 0.0, 0.02, 0.02, WHT)], c)
    tk.rot(o, ry=rz)
    shots.append(o)
    shots.append(tk.blob('magnet', (5.22 + dx, 0.815, dz + 0.05), (0.012, 0.006, 0.012), RED if i % 2 else BLU, c, segs=8, rings=5))
tk.join(shots, 'FridgePhotos')
print('round three done')
