"""A full black bin bag, tied: a heavy lumpy sack settled on its bottom (things inside push the thin plastic out
here and there), drawn in at the neck into gathered folds, with the two drawstring ends knotted on top and
sticking up like ears. The plastic is glossy with soft creases."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
from foodkit import _map
from mathutils import Vector
tk = K.start('bin_bag')
M = tk.mat
c = tk.col('item')
rnd = random.Random(5)

bag = M('plastic_binbag', '#26262C', rough=0.26, paint=0.02)
tie = M('plastic_binbag_tie', '#30303A', rough=0.3, paint=0.02)

# the sack, turned: a settled bottom, a full belly, a gathered neck
body = tk.lathe('sack', [(0.0, 0.0), (0.12, 0.004), (0.165, 0.03), (0.19, 0.09), (0.195, 0.17), (0.18, 0.26), (0.145, 0.33),
                         (0.09, 0.385), (0.04, 0.42), (0.028, 0.44), (0.0, 0.445)], (0, 0, 0), bag, c, segs=64,
                pleats=(14, 0.006))
# lumps where what is inside presses out, the neck's gathers deepening as they go up, and a slump to one side
bumps = [(Vector((math.cos(a), math.sin(a), 0)), rnd.uniform(0.06, 0.32), rnd.uniform(0.012, 0.026), rnd.uniform(0.05, 0.09))
         for a in [rnd.uniform(0, 2 * math.pi) for _ in range(9)]]


def shape(p):
    r = math.hypot(p.x, p.y)
    if r < 1e-6:
        return (p.x, p.y, p.z)
    d = Vector((p.x / r, p.y / r, 0))
    a = math.atan2(p.y, p.x)
    out = 0.0
    for (dirn, z, amt, spread) in bumps:
        near = max(0.0, d.dot(dirn))
        out += amt * (near ** 6) * math.exp(-((p.z - z) / spread) ** 2)
    belly = min(1.0, p.z / 0.06) * max(0.0, 1 - (p.z - 0.3) / 0.15) if p.z < 0.45 else 0.0
    out *= max(0.0, belly)
    gather = 0.0
    if p.z > 0.3:
        k = min(1.0, (p.z - 0.3) / 0.12)
        gather = -0.35 * k * r * (0.5 + 0.5 * math.cos(a * 14 + p.z * 9)) * 0.4
    crease = 0.004 * math.sin(a * 5 + p.z * 31) * math.sin(p.z * 17 + a * 3)
    nr = r + out + gather + crease * min(1.0, p.z / 0.05)
    lean = 0.05 * (p.z / 0.44) ** 2
    return (d.x * nr + lean, d.y * nr, p.z * (1 - 0.03 * math.cos(a * 2)))


_map(body, shape)

# the knot and its two ears
tk.blob('knot', (0.02, 0.0, 0.452), (0.034, 0.028, 0.026), tie, c, segs=16, rings=10)
for side, tilt in ((-1, 0.6), (1, -0.5)):
    ear = tk.loft_y('ear', [(-0.004, 0.0, 0.0, 0.016, 0.006), (0.03, 0.0, 0.0, 0.024, 0.004), (0.06, 0.0, 0.0, 0.018, 0.003),
                            (0.078, 0.0, 0.0, 0.006, 0.002)], tie, c, n=16, p=2.2, resample=3)

    def place(p, side=side, tilt=tilt):
        # stand the ear up out of the knot, leaning out to its side and flopping over a little at the tip
        y = p.y
        flop = 0.4 * (y / 0.078) ** 2
        ang = tilt + side * 0.15
        x = p.x + side * 0.02 + side * math.sin(ang) * y * 0.4
        z = 0.462 + y * math.cos(ang * 0.5) - flop * 0.03 + p.z
        return (x + 0.02, side * 0.012 + p.z * 0.2 + side * y * 0.35, z)

    _map(ear, place)

K.finish()
