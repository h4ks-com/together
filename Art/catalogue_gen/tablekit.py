"""What a table is laid with and what you drink from: mugs, a teacup on its saucer, drinking glasses, a fork, a table
knife, a spoon, a teaspoon, chopsticks on their rest, a cutlery tray for the drawer, and a tea towel.

Drinking things are turned in one piece, wall and all (foodkit.vessel: the outside one colour, the inside another),
with the game's marks for the hollow: 'floor' (the middle of the inside bottom) and 'rim' (a point on the inside of
the rim), so a drink fills them to the right height. Cutlery is stamped flat from an outline and then bent the way
real flatware is (the handle end and the head lift off the table), lying along x with its head towards +x.

Item scripts are three lines:
    import cat_kit as K, tablekit
    tk = K.start('mug'); tablekit.mug(tk); K.finish()
"""
import bpy, bmesh, math
from mathutils import Vector
import cat_kit as K
import foodkit as F
import worldkit as W
import tk as _tk

tk = _tk


def _c():
    return tk.col('item')


# ---------------------------------------------------------------------------------------------- helpers

def _loop_handle(name, x0, z_top, z_bot, reach, r, mat, c, squash=1.0, steps=18):
    """A D-shaped mug handle on the +x side: leaves the body at z_top, swings out `reach` and comes back at z_bot."""
    pts = []
    mid = (z_top + z_bot) / 2
    half = (z_top - z_bot) / 2
    for k in range(steps + 1):
        a = math.pi / 2 - math.pi * k / steps          # +90 (top) round to -90 (bottom), bulging out to +x
        x = x0 - 0.002 + reach * (math.cos(a) ** 0.85 if math.cos(a) > 0 else 0) * 1.0
        z = mid + half * math.sin(a) * squash
        pts.append((x, 0.0, z))
    return tk.tube_path(name, pts, r, mat, c, segs=12)


def _curve(pts, k=5):
    """A smooth open curve through points (Catmull-Rom), ends kept."""
    P = [Vector(p) for p in pts]
    out = []
    for i in range(len(P) - 1):
        p0, p1, p2, p3 = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, len(P) - 1)]
        for s in range(k):
            t = s / k
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-1]))
    return out


def _band(name, r, z0, z1, mat, c, segs=56):
    """A painted band round a turned body: a thin skin just proud of it."""
    return tk.lathe(name, [(r, z0), (r + 0.0003, z0 + 0.0004), (r + 0.0003, z1 - 0.0004), (r, z1)], (0, 0, 0), mat, c, segs=segs, resample=0)


def _heart(cx, cy, s, mat):
    """A little painted heart (two rounds over a point), s = its width."""
    r = s * 0.29
    return [('disc', cx - r * 0.86, cy + r * 0.35, r, r, mat), ('disc', cx + r * 0.86, cy + r * 0.35, r, r, mat),
            ('disc', cx, cy + r * 0.62, s * 0.53, s * 0.72, mat, 228, 312)]


def _flat_piece(name, outline, thick, mat, c, bend, bevel=0.0009):
    """Flatware stamped from an outline (x along the piece, y across), `thick` deep, then bent: z += bend(x)."""
    ob = F.prism(name, outline, thick, mat, c, bevel=bevel, z0=0.0, segs=1)
    return F._map(ob, lambda p: (p.x, p.y, p.z + bend(p.x)))


def _smooth_outline(side, k=5):
    """A closed outline symmetric about y = 0 from one side's (x, half-width) points, handle end first, smoothed."""
    top = [(x, w) for x, w in side]
    pts = top + [(x, -w) for x, w in reversed(side)]
    return F._smooth_closed(pts, k)


def _bend_cutlery(length):
    """The usual bend: the handle end lifts a little, the neck is lowest, the head lifts again."""
    half = length / 2

    def f(x):
        t = x / half                                    # -1 handle end .. +1 head end
        return 0.0045 * max(0.0, -t - 0.2) ** 2 * 2.2 + 0.006 * max(0.0, t - 0.25) ** 2 * 2.0
    return f


# ---------------------------------------------------------------------------------------------- mugs

def _mug_body(c, h, r, outside, inside, foot=0.002):
    """A mug: straight sides very slightly drawn in at the foot, a rolled rim, a thick floor."""
    prof = [(0.0, foot), (r - 0.012, foot), (r - 0.009, 0.0), (r - 0.004, 0.0), (r - 0.0015, 0.003), (r, 0.012), (r + 0.0005, h * 0.5), (r + 0.0005, h - 0.004),
            (r, h - 0.0005), (r - 0.0022, h - 0.0004), (r - 0.0032, h - 0.003), (r - 0.0035, h * 0.5), (r - 0.0036, 0.014), (r - 0.006, 0.0095), (r - 0.012, 0.0085), (0.0, 0.0085)]
    F.vessel('mug', prof, outside, inside, c, r - 0.0036, segs=56)
    K.mark('floor', (0, 0, 0.0085))
    K.mark('rim', (r - 0.0036, 0, h - 0.004))


def mug(tk):
    """A plain everyday mug: cream glaze with a pink band under the rim and a thin one at the foot."""
    M, c = tk.mat, _c()
    cream = M('ceramic_mug_cream', '#FBF3E4', rough=0.15, paint=0.03)
    inside = M('ceramic_mug_inside', '#FFFAF2', rough=0.12, paint=0.02)
    pink = M('ceramic_mug_pink', '#F3A9BD', rough=0.15, paint=0.03)
    h, r = 0.095, 0.0405
    _mug_body(c, h, r, cream, inside)
    _band('band', r + 0.0006, h - 0.026, h - 0.014, pink, c)
    _band('foot_band', r + 0.0006, 0.007, 0.0095, pink, c)
    _loop_handle('handle', r, h - 0.016, 0.022, 0.026, 0.0058, cream, c)


def mug_hearts(tk):
    """A pink mug scattered with little white hearts, white inside, a white handle."""
    M, c = tk.mat, _c()
    pink = M('ceramic_mug_rose', '#F6B3C6', rough=0.15, paint=0.03)
    white = M('ceramic_mug_white', '#FFFDF8', rough=0.12, paint=0.02)
    h, r = 0.092, 0.041
    _mug_body(c, h, r, pink, white)
    rim = [(r + 0.0005, h * 0.5)]
    r_at = W.radius_fn([(r, 0.012), (r + 0.0005, 0.046), (r + 0.0005, h - 0.004)])
    k = 0
    for row, z in enumerate((0.024, 0.045, 0.066)):
        for j in range(7):
            a = 2 * math.pi * (j + 0.5 * (row % 2)) / 7 + 0.2
            if abs(math.atan2(math.sin(a), math.cos(a))) < 0.42:
                continue                                    # (not under the handle)
            s = 0.0095 if (j + row) % 3 else 0.0075
            W.on_turned('heart_%d' % k, r_at, (0, 0, 0), a, z + (0.003 if j % 2 else -0.002), _heart(0, 0, s, white))
            k += 1
    _loop_handle('handle', r, h - 0.017, 0.024, 0.025, 0.0058, white, c)


def mug_tall(tk):
    """A tall latte mug in mint, slightly tulip-shaped, with a rounded handle and a cream rim."""
    M, c = tk.mat, _c()
    mint = M('ceramic_mug_mint', '#BDE3D3', rough=0.16, paint=0.03)
    cream = M('ceramic_mug_rim', '#FBF4E6', rough=0.12, paint=0.02)
    h = 0.122
    prof = [(0.0, 0.002), (0.024, 0.002), (0.027, 0.0), (0.031, 0.0), (0.0335, 0.004), (0.034, 0.02), (0.0365, 0.07), (0.0398, h - 0.006), (0.0402, h - 0.0005),
            (0.0378, h - 0.0004), (0.0368, h - 0.004), (0.0332, 0.07), (0.0306, 0.02), (0.027, 0.0105), (0.018, 0.0095), (0.0, 0.0095)]
    F.vessel('mug', prof, mint, cream, c, 0.0368, segs=56)
    _band('rim_band', 0.0398, h - 0.0065, h - 0.0005, cream, c)
    K.mark('floor', (0, 0, 0.0095))
    K.mark('rim', (0.0368, 0, h - 0.005))
    pts = []
    for k in range(17):
        a = math.pi / 2 - math.pi * k / 16
        pts.append((0.0355 + 0.027 * max(0.0, math.cos(a)) ** 0.8, 0.0, 0.068 + 0.033 * math.sin(a)))
    tk.tube_path('handle', pts, 0.0062, mint, c, segs=12)


# ---------------------------------------------------------------------------------------------- teacup

def teacup(tk):
    """A porcelain teacup on its saucer: a flared bowl on a foot ring, a ring handle with a thumb rest, gold rims and a
    spray of little pink flowers; the saucer has a well the cup sits in."""
    M, c = tk.mat, _c()
    por = M('ceramic_teacup_white', '#FDFBF6', rough=0.1, paint=0.02)
    gold = M('metal_teacup_gold', '#D8B262', rough=0.3, paint=0.04)
    rose = M('ceramic_teacup_rose', '#F19AB3', rough=0.15, paint=0.03)
    leaf = M('ceramic_teacup_leaf', '#8FC59A', rough=0.15, paint=0.03)
    z0 = 0.0052                                          # the cup stands in the saucer's well
    cup = [(0.0, 0.004), (0.018, 0.004), (0.0205, 0.0), (0.0245, 0.0), (0.0255, 0.004), (0.0305, 0.012), (0.038, 0.028), (0.0435, 0.046), (0.0458, 0.0565),
           (0.0452, 0.0582), (0.0432, 0.0565), (0.0412, 0.046), (0.036, 0.029), (0.029, 0.0155), (0.02, 0.0095), (0.0, 0.0088)]
    ob = F.vessel('cup', cup, por, por, c, 0.04, segs=60)
    for v in ob.data.vertices:
        v.co.z += z0
    tk.lathe('cup_gold', [(0.0458, z0 + 0.0556), (0.0463, z0 + 0.0566), (0.0455, z0 + 0.0584), (0.0447, z0 + 0.0584)], (0, 0, 0), gold, c, segs=60, resample=0)
    K.mark('floor', (0, 0, z0 + 0.0088))
    K.mark('rim', (0.042, 0, z0 + 0.052))
    # flowers round the outside
    r_at = W.radius_fn([(0.0255, 0.004), (0.0305, 0.012), (0.038, 0.028), (0.0435, 0.046), (0.0458, 0.0565)])
    for k in range(6):
        a = 2 * math.pi * k / 6 + 0.5
        if abs(math.atan2(math.sin(a), math.cos(a))) < 0.5:
            continue
        sh = [('disc', 0.006, -0.002, 0.0045, 0.0018, leaf), ('disc', -0.006, -0.003, 0.0045, 0.0018, leaf)]
        sh += W.flower_flat(0, 0, 0.0055, rose, gold, n=5)
        sh += W.flower_flat(0.0075, 0.004, 0.0035, rose, gold, n=5, rot=0.4)
        W.on_turned('flowers_%d' % k, lambda z: r_at(z) + 0.0002, (0, 0, z0), a, 0.034, sh)
    # the handle: a ring from just under the rim round to the lower wall, with a little spur on top for the thumb
    hp = [(0.0418, 0, z0 + 0.0455), (0.0525, 0, z0 + 0.0475), (0.0605, 0, z0 + 0.0405), (0.0605, 0, z0 + 0.0295), (0.0525, 0, z0 + 0.0215), (0.0365, 0, z0 + 0.0225)]
    tk.tube_path('handle', _curve(hp, 5), 0.0032, por, c, segs=10)
    tk.rod('handle_spur', (0.0465, 0, z0 + 0.0485), (0.0555, 0, z0 + 0.0505), 0.0023, por, c, segs=8)
    # the saucer
    sau = [(0.0, 0.0006), (0.04, 0.0006), (0.043, 0.0), (0.05, 0.0), (0.052, 0.0025), (0.065, 0.0085), (0.0735, 0.0135), (0.0752, 0.0152),
           (0.0738, 0.0158), (0.0715, 0.0138), (0.062, 0.0095), (0.031, 0.0064), (0.0285, 0.0058), (0.0265, 0.0052), (0.0, 0.0052)]
    F.vessel('saucer', sau, por, por, c, 0.03, segs=64)
    tk.lathe('saucer_gold', [(0.0752, 0.0146), (0.0757, 0.0153), (0.0745, 0.0161), (0.0737, 0.0158)], (0, 0, 0), gold, c, segs=64, resample=0)
    W.flat('saucer_ring', (0, 0, 0.0072), (1, 0, 0), (0, 1, 0), [('ring', 0, 0, 0.034, 0.0012, gold)], c)
    for k in range(5):
        a = 2 * math.pi * k / 5 + 0.3
        x, y, z = math.cos(a) * 0.058, math.sin(a) * 0.058, 0.0098
        W.flat('saucer_flower_%d' % k, (x, y, z), (math.sin(a), -math.cos(a), 0), (math.cos(a) * 0.9, math.sin(a) * 0.9, 0.42),
               W.flower_flat(0, 0, 0.0045, rose, gold, n=5) + [('disc', 0.0068, 0, 0.0038, 0.0015, leaf)], c)


# ---------------------------------------------------------------------------------------------- glasses

def _glass(c, prof, r_in, floor, rim_z, glass_mat):
    ob = tk.lathe('glass', prof, (0, 0, 0), glass_mat, c, segs=48, resample=3)
    K.mark('floor', (0, 0, floor))
    K.mark('rim', (r_in, 0, rim_z))
    return ob


def glass_tumbler(tk):
    """A drinking glass: a heavy base, straight sides flaring very slightly, a fire-polished rim."""
    M, c = tk.mat, _c()
    g = M('glass_tumbler_clear', '#E6F1F3', rough=0.03, paint=0.02)
    h = 0.092
    prof = [(0.0, 0.0), (0.028, 0.0), (0.0305, 0.0015), (0.031, 0.006), (0.0345, h - 0.002), (0.0344, h), (0.0332, h), (0.0322, h - 0.004), (0.0292, 0.014),
            (0.026, 0.0118), (0.0, 0.0112)]
    _glass(c, prof, 0.032, 0.0112, h - 0.006, g)


def glass_tall(tk):
    """A tall glass for water or juice, with a gentle waist and a thick foot."""
    M, c = tk.mat, _c()
    g = M('glass_tall_clear', '#E3EFF2', rough=0.03, paint=0.02)
    h = 0.148
    prof = [(0.0, 0.0), (0.026, 0.0), (0.0285, 0.002), (0.029, 0.008), (0.0285, 0.05), (0.0305, 0.11), (0.0325, h - 0.002), (0.0323, h), (0.0312, h), (0.0303, h - 0.004),
            (0.0284, 0.11), (0.0265, 0.05), (0.0268, 0.016), (0.024, 0.0132), (0.0, 0.0128)]
    _glass(c, prof, 0.0302, 0.0128, h - 0.006, g)


# ---------------------------------------------------------------------------------------------- cutlery

def _steel(M):
    return M('metal_cutlery_steel', '#D3D7DC', rough=0.18, paint=0.03)


def _fork(c, steel, at=(0, 0, 0), rz=0.0):
    """A dinner fork, 19 cm: a fiddle-ish handle, a narrow neck, four tines."""
    L = 0.19
    side = [(-0.095, 0.0), (-0.0935, 0.0075), (-0.088, 0.011), (-0.07, 0.0118), (-0.04, 0.0094), (-0.005, 0.0058), (0.012, 0.0042), (0.025, 0.0048), (0.04, 0.0098),
            (0.05, 0.0118), (0.054, 0.012)]
    P = [_flat_piece('fork_handle', _smooth_outline(side, 4), 0.0024, steel, c, _bend_cutlery(L))]
    # the tines, each tapering to a rounded point
    for k in range(4):
        y = -0.0087 + k * 0.0058
        tine = [(0.052, y - 0.0019), (0.088, y - 0.0015), (0.0935, y - 0.0007), (0.095, y), (0.0935, y + 0.0007), (0.088, y + 0.0015), (0.052, y + 0.0019)]
        P.append(_flat_piece('fork_tine', tine, 0.0022, steel, c, _bend_cutlery(L), bevel=0.0005))
    _place(P, at, rz)
    return P


def _knife(c, steel, at=(0, 0, 0), rz=0.0):
    """A table knife, 21.5 cm: a rounded handle and a blade with a round tip, its edge along -y."""
    L = 0.215
    handle = [(-0.1075, 0.0), (-0.106, 0.0068), (-0.1, 0.0098), (-0.06, 0.0102), (-0.022, 0.0084), (-0.012, 0.0066), (-0.008, 0.0058)]
    P = [_flat_piece('knife_handle', _smooth_outline(handle, 4), 0.0058, steel, c, _bend_cutlery(L), bevel=0.0018)]
    blade = [(-0.01, -0.0062), (0.07, -0.0072), (0.095, -0.0058), (0.104, -0.0028), (0.1075, 0.0012), (0.104, 0.0058), (0.09, 0.0082), (0.04, 0.0085), (-0.01, 0.0072)]
    P.append(_flat_piece('knife_blade', F._smooth_closed(blade, 3), 0.0018, steel, c, lambda x: _bend_cutlery(L)(x) + 0.0019, bevel=0.0006))
    _place(P, at, rz)
    return P


def _spoon(c, steel, length=0.19, at=(0, 0, 0), rz=0.0, name='spoon'):
    """A spoon: the handle stamped and bent, the bowl a shallow oval dish."""
    s = length / 0.19
    L = length
    side = [(-0.095 * s, 0.0), (-0.0935 * s, 0.0074 * s), (-0.088 * s, 0.0108 * s), (-0.07 * s, 0.0112 * s), (-0.04 * s, 0.0088 * s), (-0.008 * s, 0.0048 * s),
            (0.018 * s, 0.0038 * s), (0.03 * s, 0.0046 * s)]
    P = [_flat_piece(name + '_handle', _smooth_outline(side, 4), 0.0024 * max(0.8, s), steel, c, _bend_cutlery(L))]
    bw = 0.021 * s
    bowl = tk.lathe(name + '_bowl', [(0.0, 0.0), (bw * 0.5, 0.0007), (bw * 0.85, 0.0032 * s), (bw, 0.0075 * s), (bw - 0.0011, 0.0077 * s), (bw * 0.82, 0.004 * s),
                                     (bw * 0.45, 0.0018 * s), (0.0, 0.0012)], (0, 0, 0), steel, c, segs=36, resample=2)
    for v in bowl.data.vertices:
        v.co.x *= 1.42
    cx = 0.03 * s + bw * 1.42 - 0.002
    for v in bowl.data.vertices:
        v.co.x += cx
        v.co.z += _bend_cutlery(L)(cx) - 0.0035 * s
    P.append(bowl)
    _place(P, at, rz)
    return P


def _place(P, at, rz):
    ca, sa = math.cos(rz), math.sin(rz)
    for o in P:
        for v in o.data.vertices:
            x, y = v.co.x, v.co.y
            v.co.x, v.co.y = x * ca - y * sa + at[0], x * sa + y * ca + at[1]
            v.co.z += at[2]


def fork(tk):
    M, c = tk.mat, _c()
    _fork(c, _steel(M))


def table_knife(tk):
    M, c = tk.mat, _c()
    _knife(c, _steel(M))


def spoon(tk):
    M, c = tk.mat, _c()
    _spoon(c, _steel(M))


def teaspoon(tk):
    M, c = tk.mat, _c()
    _spoon(c, _steel(M), length=0.135, name='teaspoon')


def _chopstick(c, lacquer, gold, tip, y, z=0.0, rz=0.0):
    """One chopstick, 24 cm: square at the back, round and slender at the tip, lacquered, a gold band, a bare tip."""
    L = 0.24
    secs = []
    for k in range(9):
        t = k / 8
        x = -L / 2 + L * t
        hw = 0.0042 - 0.0026 * t
        secs.append((x, hw, hw))
    hw_at = lambda x: 0.0042 - 0.0026 * (x + L / 2) / L
    P = []
    ob = tk.loft_y('chopstick', [(x, 0.0, hw, hw, hw) for x, hw, _ in secs], lacquer, c, n=12, p=2.2, resample=2)
    P.append(ob)
    b0, b1 = -L / 2 + 0.035, -L / 2 + 0.042
    P.append(tk.loft_y('chop_band', [(b0, 0.0, hw_at(b0), hw_at(b0) + 0.0003, hw_at(b0) + 0.0003), (b1, 0.0, hw_at(b1), hw_at(b1) + 0.0003, hw_at(b1) + 0.0003)], gold, c, n=12, p=2.2, resample=0))
    t0, t1 = L / 2 - 0.05, L / 2 - 0.0004
    P.append(tk.loft_y('chop_tip', [(t0, 0.0, hw_at(t0), hw_at(t0) + 0.0002, hw_at(t0) + 0.0002), (t1, 0.0, hw_at(t1), hw_at(t1) + 0.0002, hw_at(t1) + 0.0002)], tip, c, n=12, p=2.0, resample=0))
    for o in P:
        F._map(o, lambda p: (p.y, p.x, p.z))
    _place(P, (0, y, z), rz)
    return P


def chopsticks(tk):
    """A pair of lacquered chopsticks, red with gold bands and bare tips, resting on a little white fish-shaped rest."""
    M, c = tk.mat, _c()
    red = M('wood_chopstick_red', '#B8333B', rough=0.25, paint=0.04)
    gold = M('metal_chopstick_gold', '#D9B45E', rough=0.3, paint=0.04)
    tip = M('wood_chopstick_bare', '#E8D2A8', rough=0.6, paint=0.06)
    por = M('ceramic_rest_white', '#FBF8F2', rough=0.12, paint=0.02)
    blue = M('ceramic_rest_blue', '#4B6FB3', rough=0.15, paint=0.03)
    # the rest: a little fish, 5 cm, with a dip along its back for the sticks
    rest = tk.loft_y('rest', [(-0.025, 0.0, 0.006, 0.004, 0.005), (-0.015, 0.0, 0.0075, 0.0085, 0.0062), (0.0, 0.0, 0.0065, 0.0095, 0.0052), (0.014, 0.0, 0.0075, 0.007, 0.006),
                              (0.022, 0.0, 0.006, 0.002, 0.0038), (0.028, 0.0, 0.0065, 0.0065, 0.004)], por, c, n=16, p=2.4, resample=3)
    # (the fish lies across the sticks, along y, at x = 8 cm; a dip in its back cradles them)
    F._map(rest, lambda p: (p.x + 0.08, p.y, max(0.0, p.z - (0.0026 * math.exp(-(p.y / 0.012) ** 2) if p.z > 0.009 else 0.0))))
    W.flat('rest_eye', (0.08 - 0.0091, -0.017, 0.0078), (0, -1, 0), (0, 0, 1), [('disc', 0, 0, 0.0012, 0.0012, blue)], c)
    W.flat('rest_eye2', (0.08 + 0.0091, -0.017, 0.0078), (0, 1, 0), (0, 0, 1), [('disc', 0, 0, 0.0012, 0.0012, blue)], c)
    for k, y in enumerate((-0.0055, 0.0055)):
        P = _chopstick(c, red, gold, tip, y, 0.0, 0.0)
        # tilt so the front rests in the fish's dip and the back end lies on the table
        for o in P:
            for v in o.data.vertices:
                t = (v.co.x + 0.12) / 0.2
                v.co.z += max(0.0, t) * 0.0085


# ---------------------------------------------------------------------------------------------- the drawer and the tea towel

def cutlery_tray(tk):
    """A beech cutlery tray for the drawer, four long compartments and a cross one: four each of forks, knives, spoons
    and teaspoons laid in it."""
    M, c = tk.mat, _c()
    beech = M('wood_tray_beech', '#E2BC8A', rough=0.55, paint=0.08, scale=3)
    end = M('wood_tray_endgrain', '#CDA273', rough=0.6, paint=0.08, scale=3)
    steel = _steel(M)
    W_, D, H, t = 0.33, 0.37, 0.048, 0.008
    tk.box('base', -W_ / 2, -D / 2, 0.0, W_ / 2, D / 2, 0.006, beech, c, bevel=0.002, segs=2)
    tk.box('wall_front', -W_ / 2, -D / 2, 0.0, W_ / 2, -D / 2 + t, H, beech, c, bevel=0.0025, segs=2)
    tk.box('wall_back', -W_ / 2, D / 2 - t, 0.0, W_ / 2, D / 2, H, beech, c, bevel=0.0025, segs=2)
    tk.box('wall_left', -W_ / 2, -D / 2, 0.0, -W_ / 2 + t, D / 2, H, end, c, bevel=0.0025, segs=2)
    tk.box('wall_right', W_ / 2 - t, -D / 2, 0.0, W_ / 2, D / 2, H, end, c, bevel=0.0025, segs=2)
    # dividers: four lanes across (front to back) for the long things, a cross lane at the back for the teaspoons
    back_lane = 0.065
    xs = [-W_ / 2 + t + (W_ - 2 * t) * k / 4 for k in range(1, 4)]
    for x in xs:
        tk.box('divider', x - 0.0025, -D / 2 + t, 0.0, x + 0.0025, D / 2 - t - back_lane, H - 0.008, beech, c, bevel=0.0012, segs=2)
    tk.box('cross', -W_ / 2 + t, D / 2 - t - back_lane - 0.0025, 0.0, W_ / 2 - t, D / 2 - t - back_lane + 0.0025, H - 0.008, beech, c, bevel=0.0012, segs=2)
    # the cutlery, lying along y in its lanes (head to the back)
    lane_w = (W_ - 2 * t) / 4
    lane_x = [-W_ / 2 + t + lane_w * (k + 0.5) for k in range(4)]
    y_mid = (-D / 2 + t + D / 2 - t - back_lane) / 2
    for k in range(4):
        for n in range(4):
            dx = (n - 1.5) * 0.0045
            z = 0.006 + n * 0.0026
            if k == 0:
                _fork(c, steel, (lane_x[0] + dx, y_mid, z), math.pi / 2)
            elif k == 1:
                _knife(c, steel, (lane_x[1] + dx, y_mid - 0.003, z), math.pi / 2)
            elif k == 2:
                _spoon(c, steel, 0.19, (lane_x[2] + dx, y_mid, z), math.pi / 2)
            else:
                _spoon(c, steel, 0.135, (lane_x[3] + dx, y_mid - 0.03, z), math.pi / 2, name='teaspoon')
    # the back lane: two pairs of chopsticks, lying across
    red = M('wood_chopstick_red', '#B8333B', rough=0.25, paint=0.04)
    gold = M('metal_chopstick_gold', '#D9B45E', rough=0.3, paint=0.04)
    tip = M('wood_chopstick_bare', '#E8D2A8', rough=0.6, paint=0.06)
    yb = D / 2 - t - back_lane / 2
    for k, y in enumerate((-0.016, -0.006, 0.006, 0.016)):
        _chopstick(c, red, gold, tip, yb + y, 0.006 + (k % 2) * 0.0015, 0.0)


def tea_towel(tk):
    """A folded cotton tea towel, red and white stripes with a hanging loop, folded in three."""
    M, c = tk.mat, _c()
    white = M('fabric_towel_white', '#FAF6EE', rough=0.95, paint=0.08, scale=6)
    red = M('fabric_towel_red', '#D9505A', rough=0.95, paint=0.08, scale=6)
    w, d = 0.22, 0.13
    layers = 3
    th = 0.0045
    for k in range(layers):
        z0 = k * th
        tk.box('layer', -w / 2 + k * 0.001, -d / 2 + k * 0.0008, z0, w / 2 - k * 0.001, d / 2 - k * 0.0008, z0 + th, white, c, bevel=0.0019, segs=2)
    # the rolled fold at the front edge
    tk.rod('fold', (-w / 2 + 0.003, -d / 2 + 0.002, th * 1.5), (w / 2 - 0.003, -d / 2 + 0.002, th * 1.5), th * 1.45, white, c, segs=12)
    # stripes across the top and down the fold
    top = layers * th + 0.0002
    stripes = []
    for x, wd in ((-0.08, 0.012), (-0.064, 0.004), (0.064, 0.004), (0.08, 0.012)):
        stripes.append(('rect', x, 0.0, wd, d - 0.004, red))
    for y, wd in ((-0.04, 0.006), (0.04, 0.006)):
        stripes.append(('rect', 0.0, y, w - 0.004, wd, red))
    W.flat('stripes', (0, 0, top), (1, 0, 0), (0, 1, 0), stripes, c)
    W.flat('fold_stripes', (0, -d / 2 - 0.0045, th * 1.5), (1, 0, 0), (0, 0, 1),
           [('rect', x, 0.0, wd, th * 2.2, red) for x, wd in ((-0.08, 0.012), (-0.064, 0.004), (0.064, 0.004), (0.08, 0.012))], c)
    # the loop
    tk.arc('loop', (w / 2 - 0.02, d / 2 + 0.006, top), 0.009, 0, 180, 0.0016, red, c, plane='xy', steps=12, segs=6)
