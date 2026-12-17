"""What lies on the trading cloth:  KIT_NOSCALE=1 blender -b --factory-startup -P tradekit.py -- trade_wax|trade_seal|trade_coins
and the cloth's own picture:        blender -b --factory-startup -P tradekit.py -- cloth   (Game/Assets/Resources/Trade/cloth.png)"""
import os, sys, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
want = sys.argv[sys.argv.index('--') + 1]
from mathutils import Vector
V = Vector; TAU = 2 * math.pi


def star_r(a, n, deep, r0=1.0):
    """How far out a star with n points reaches this way round."""
    s = (a / TAU * n) % 1.0; s = abs(s * 2 - 1); return r0 * (deep + (1 - deep) * s ** 1.15)


def wax(pressed):
    import cat_kit as K, flykit as F, bmesh
    tk = K.start('trade_seal' if pressed else 'trade_wax'); c = tk.col('item'); W = tk.mat('wax_trade_rose', '#B92C5E', rough=.34, paint=.05, scale=14); rnd = random.Random(7 if pressed else 3)
    ph = [(k, rnd.uniform(0, TAU), rnd.uniform(.25, 1)) for k in (2, 3, 4, 5, 7)]; edge = lambda a: 1 + (.075 if pressed else .045) * sum(math.sin(k * a + p) * w / k ** .6 for k, p, w in ph)
    R, N, RN = .034, 180, 64; rows = []
    def height(r, a):                        # r: 0 in the middle, 1 at the rim
        h = .0078 * max(0, 1 - r ** 5) ** .5
        if not pressed: return h * (1.05 + .35 * (1 - r * r)) + .0004 * math.sin(a * 3 + r * 8)
        flat, lip = .0036, .0082; k = min(1, max(0, (r - .70) / .10)); k = k * k * (3 - 2 * k); out = lip * max(0, 1 - ((r - .70) / .30) ** 3.2) ** .5 if r > .70 else lip; h = flat * (1 - k) + out * k
        # the stamp: a ring, a star and its tail stood proud of the floor of it
        ring = math.exp(-((r - .62) / .022) ** 4) * .0011; x, y = r * math.cos(a), r * math.sin(a); sx, sy = x + .13, y - .12; sr = math.hypot(sx, sy); sa = math.atan2(sy, sx) - math.pi / 2
        st = 1 / (1 + math.exp((sr - star_r(sa, 5, .44, .29)) / .011)) * .0016; tail = 0
        for j in (-1, 0, 1):
            u, v = (sx * .75 - sy * .66), (sx * .66 + sy * .75); w = .042 * (1 - min(1, max(0, (u - .2) / .42))) ** .7; d = v - j * .105; tail = max(tail, (1 / (1 + math.exp((abs(d) - w) / .010))) * (1 if .16 < u < .60 else 0) * .0012)
        return h + (ring + max(st, tail)) * (1 - k)
    for i in range(RN + 1):
        r = (i / RN) ** .8; r = max(r, .004); rows.append([V((math.cos(TAU * j / N) * R * r * (1 + (edge(TAU * j / N) - 1) * r ** 3), math.sin(TAU * j / N) * R * r * (1 + (edge(TAU * j / N) - 1) * r ** 3), max(.0, height(r, TAU * j / N)))) for j in range(N)])
    rows.append([V((p.x * .985, p.y * .985, -.0004)) for p in rows[-1]]); ob = F.sheet('wax', rows, W, c, loop=True, flip=False, angle=70, caps='both'); b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.recalc_face_normals(b, faces=b.faces[:]); b.to_mesh(ob.data); b.free()
    K.finish()


def coins():
    import cat_kit as K, flykit as F
    tk = K.start('trade_coins'); c = tk.col('item'); G = tk.mat('metal_trade_gold', '#E9B44C', rough=.28, paint=.03, scale=10); S = tk.mat('metal_trade_silver', '#D8D9DF', rough=.26, paint=.02, scale=10); rnd = random.Random(5); obs = []
    def coin(at, tilt, spin, r, m):
        from mathutils import Matrix
        n = 72; th = .0021; prof = [(.002, th * .62), (.30, th * .62), (.80, th * .62), (.845, th), (.95, th), (1.0, th * .72), (1.0, -th * .72), (.95, -th), (.845, -th), (.80, -th * .62), (.30, -th * .62), (.002, -th * .62)]
        rows = []
        def up(f, a): return .00055 / (1 + math.exp((f - star_r(a, 5, .45, .60)) / .03))
        fine = [(.002 + .78 * q / 22, None) for q in range(23)]
        for f, _ in fine: rows.append([V((math.cos(TAU * j / n) * r * f, math.sin(TAU * j / n) * r * f, th * .62 + up(f, TAU * j / n))) for j in range(n)])
        for f, z in prof[3:10]:
            mill = .006 if abs(f - 1) < 1e-6 else 0; rows.append([V((math.cos(TAU * j / n) * r * (f - mill * (j % 2)), math.sin(TAU * j / n) * r * (f - mill * (j % 2)), z)) for j in range(n)])
        rows.append([V((math.cos(TAU * j / n) * r * .004, math.sin(TAU * j / n) * r * .004, -th * .62)) for j in range(n)])
        mat = Matrix.Translation(at) @ Matrix.Rotation(spin, 4, 'Z') @ Matrix.Rotation(tilt, 4, 'X'); import bmesh
        ob = F.sheet('coin', [[mat @ p for p in q] for q in rows], m, c, loop=True, flip=False, angle=38, caps='both'); b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.recalc_face_normals(b, faces=b.faces[:]); b.to_mesh(ob.data); b.free(); obs.append(ob)
    for q in range(6): coin(V((rnd.uniform(-.0012, .0012), rnd.uniform(-.0012, .0012), .0022 + q * .0043)), 0, rnd.uniform(0, 6), .0135, G)
    for q in range(3): coin(V((.026 + rnd.uniform(-.001, .001), .010, .0022 + q * .0043)), 0, rnd.uniform(0, 6), .0115, S)
    coin(V((-.028, .008, .0022)), 0, 1, .0135, G); coin(V((-.008, -.029, .0022)), 0, 2, .0115, S); coin(V((.018, -.022, .0022)), 0, .4, .0135, G); coin(V((.0055, -.0235, .0061)), math.radians(-17), .5, .0135, G); coin(V((-.0235, -.0095, .0068)), math.radians(21), 2.2, .0115, S)
    tk.join(obs, 'coins'); K.finish()


def cloth():
    """The whole round of it, 1024 across: linen, a stitched star and comets, moons round the edge; the two halves meet across the middle."""
    import numpy as np, bpy
    n = 1536; y, x = np.mgrid[0:n, 0:n]; x = (x + .5) / n * 2 - 1; y = (y + .5) / n * 2 - 1; r = np.hypot(x, y); a = np.arctan2(y, x); rng = np.random.default_rng(3)
    C = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]); im = np.ones((n, n, 3)) * C('#F3E6D2'); dark, rose, gold, sky, plum = C('#4B2E6B'), C('#E0678A'), C('#F0B33F'), C('#6FBAD6'), C('#6C5BB8')
    def put(mask, col, thread=0.0, ang=0.0):
        m = np.clip(mask, 0, 1)[..., None]; sh = 1 + thread * np.sin((x * math.cos(ang) + y * math.sin(ang)) * n * .9)[..., None] * .5; im[:] = im * (1 - m) + np.clip(col * sh, 0, 1) * m
    e = lambda d, w=.004: np.clip(.5 - d / w, 0, 1)
    def star(cx, cy, R, k, deep, turn, col, ang): X, Y = x - cx, y - cy; rr = np.hypot(X, Y); s = ((np.arctan2(Y, X) - turn) / TAU * k) % 1; s = np.abs(s * 2 - 1); put(e(rr - R * (deep + (1 - deep) * s ** 1.15)), col, .16, ang)
    def ring(R, w, col): put(e(np.abs(r - R) - w), col, .12, .7)
    put(e(.80 - r), plum, .05, .3); ring(.80, .010, gold); ring(.775, .004, rose); ring(.965, .006, gold)
    for i in range(16):      # moons and little stars turn about the border
        t = TAU * (i + .5) / 16; cx, cy = math.cos(t) * .882, math.sin(t) * .882
        if i % 2: star(cx, cy, .040, 5, .45, t, gold, t)
        else:
            d1 = np.hypot(x - cx, y - cy) - .044; d2 = np.hypot(x - cx - math.cos(t + .6) * .022, y - cy - math.sin(t + .6) * .022) - .036; put(np.minimum(e(d1), 1 - e(d2)), C('#F3E6D2'), .14, t)
    for i in range(6):      # comets wheeling round the middle, their tails three threads of colour
        t = TAU * i / 6 + .52
        for j, col in enumerate((rose, gold, sky)):
            R = .52 + (j - 1) * .034; d = (a - t) % TAU; f = d / .62; put(e(np.abs(r - R - .05 * np.clip(f, 0, 1) ** 2) - .0125 * np.clip(1 - f, 0, 1) ** .6) * ((f > 0) & (f < 1)), col, .18, t)
        star(math.cos(t) * .52, math.sin(t) * .52, .062, 5, .46, t, gold, t + .4); star(math.cos(t) * .52, math.sin(t) * .52, .030, 5, .46, t, C('#FFF1CF'), t)
    star(0, 0, .30, 8, .40, 0, plum, .2); star(0, 0, .25, 8, .40, 0, rose, 1.1); star(0, 0, .17, 8, .42, TAU / 16, gold, .5); put(e(r - .05), C('#FFF1CF'), .1, 0); ring(.335, .004, dark)
    dash = (np.sin(a * 90) > -.2); put(e(np.abs(r - .70) - .0045) * dash, rose, 0); put(e(np.abs(r - .36) - .004) * dash, gold, 0)
    put(e(np.abs(y) - .0045) * (r < .97), gold, .1, 0); put(e(np.abs(np.abs(y) - .012) - .0016) * (np.sin(x * 260) > -.3) * (r < .97), dark, 0)
    u, v = np.meshgrid(np.arange(n), np.arange(n)); weave = 1 + .035 * np.where((u // 2 + v // 2) % 2 == 0, 1, -1) + .03 * (rng.random((n, n)) - .5) + .025 * np.repeat(rng.random((n // 4, 1)) - .5, 4, 0) + .025 * np.repeat(rng.random((1, n // 4)) - .5, 4, 1); im *= weave[..., None]
    out = np.ones((n, n, 4), np.float32); out[..., :3] = np.clip(im, 0, 1); I = bpy.data.images.new('cloth', n, n); I.pixels.foreach_set(out.ravel()); p = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Game/Assets/Resources/Trade/cloth.png')); os.makedirs(os.path.dirname(p), exist_ok=True); I.filepath_raw = p; I.file_format = 'PNG'; I.save(); print('[trade] cloth', p)


{'trade_wax': lambda: wax(False), 'trade_seal': lambda: wax(True), 'trade_coins': coins, 'cloth': cloth}[want]()
