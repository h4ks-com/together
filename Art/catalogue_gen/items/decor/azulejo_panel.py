import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('azulejo_panel')
M = tk.mat
c = tk.col('item')
random.seed(47)

# An azulejo panel for the wall, in the Portuguese-Brazilian manner of old Salvador and São Luís: a picture of
# 8 x 6 glazed tiles painted cobalt on white, showing a colonial harbour scene (a sailing ship on waves, a church
# with two towers on the hill, palms, a little boat), framed by a border of tiles with acanthus scrolls and corner
# rosettes. The tiles are slightly uneven in their glaze, with fine grout lines between.
white = M('ceramic_azulejo_white', '#F2F1EC', rough=0.15, paint=0.04, scale=5)
blue = M('paint_azulejo_cobalt', '#21418F', rough=0.2, paint=0.03)
blue_lt = M('paint_azulejo_wash', '#6F8FC6', rough=0.2, paint=0.03)
grout = M('ceramic_grout', '#C9C4BA', rough=0.8, paint=0.04)

T = 0.15
NX, NZ = 8, 6
Wd, H = NX * T, NZ * T
F = ((1, 0, 0), (0, 0, 1))
parts = []
for i in range(NX):
    for j in range(NZ):
        x0 = -Wd / 2 + i * T
        z0 = j * T
        d = random.uniform(-0.0006, 0.0006)
        parts.append(W.bevbox('tile', x0 + 0.0012, -0.008 + d, z0 + 0.0012, x0 + T - 0.0012, 0.0, z0 + T - 0.0012, white, bevel=0.001, segs=1))
parts.append(W.bevbox('grout', -Wd / 2, -0.006, 0.0, Wd / 2, 0.0, H, grout, bevel=0.0, segs=1))
Y = -0.0092
sh = []
# border: an outer and inner line, acanthus scrolls (pairs of curled leaves), corner rosettes
B = T * 0.92
sh += [('rect', 0, 0.012, Wd - 0.02, 0.008, blue), ('rect', 0, H - 0.012, Wd - 0.02, 0.008, blue), ('rect', -Wd / 2 + 0.012, H / 2, 0.008, H - 0.02, blue), ('rect', Wd / 2 - 0.012, H / 2, 0.008, H - 0.02, blue)]
sh += [('rect', 0, B, Wd - 2 * B, 0.004, blue), ('rect', 0, H - B, Wd - 2 * B, 0.004, blue), ('rect', -Wd / 2 + B, H / 2, 0.004, H - 2 * B, blue), ('rect', Wd / 2 - B, H / 2, 0.004, H - 2 * B, blue)]
def scroll(x, z, horiz):
    out = []
    for k in range(5):
        u = (k - 2) * 0.025
        px, pz = (x + u, z) if horiz else (x, z + u)
        out.append(('disc', px, pz + (0.012 if k % 2 else -0.012) * (1 if horiz else 0), 0.016, 0.008, blue_lt))
        out.append(('disc', px, pz, 0.006, 0.006, blue))
    return out
for i in range(1, NX - 1):
    x = -Wd / 2 + (i + 0.5) * T
    sh += scroll(x, B / 2 + 0.004, True) + scroll(x, H - B / 2 - 0.004, True)
for j in range(1, NZ - 1):
    z = (j + 0.5) * T
    sh += scroll(-Wd / 2 + B / 2 + 0.004, z, False) + scroll(Wd / 2 - B / 2 - 0.004, z, False)
for (x, z) in ((-Wd / 2 + B / 2, B / 2), (Wd / 2 - B / 2, B / 2), (-Wd / 2 + B / 2, H - B / 2), (Wd / 2 - B / 2, H - B / 2)):
    sh += [('disc', x, z, 0.04, 0.04, blue_lt)] + W.flower_flat(x, z, 0.035, blue, white, n=8)
# the picture inside
IX0, IX1, IZ0, IZ1 = -Wd / 2 + B, Wd / 2 - B, B, H - B
# sky wash and clouds
sh.append(('rect', 0, IZ1 - 0.07, IX1 - IX0 - 0.01, 0.12, blue_lt))
for k in range(5):
    sh.append(('disc', IX0 + 0.12 + k * 0.2, IZ1 - 0.05 + random.uniform(-0.02, 0.02), 0.07, 0.025, white))
# hill with the church
sh.append(('disc', 0.2, IZ0 + 0.2, 0.36, 0.2, blue_lt, 0, 180))
cx = 0.22
cz = IZ0 + 0.36
sh += [('rect', cx, cz + 0.05, 0.14, 0.1, white), ('rect', cx, cz + 0.05, 0.14, 0.004, blue)]
for s in (-1, 1):
    sh += [('rect', cx + s * 0.085, cz + 0.08, 0.04, 0.16, white), ('rect', cx + s * 0.085 - 0.02, cz + 0.08, 0.003, 0.16, blue), ('rect', cx + s * 0.085 + 0.02, cz + 0.08, 0.003, 0.16, blue),
           ('disc', cx + s * 0.085, cz + 0.17, 0.022, 0.03, blue, 0, 180), ('rect', cx + s * 0.085, cz + 0.12, 0.012, 0.02, blue)]
sh += [('disc', cx, cz + 0.1, 0.07, 0.04, white, 0, 180), ('rect', cx, cz + 0.03, 0.025, 0.05, blue), ('rect', cx, cz + 0.12, 0.002, 0.02, blue)]
# palms
for px in (-0.05, 0.42):
    sh.append(('rect', px, IZ0 + 0.24, 0.008, 0.18, blue))
    for k in range(6):
        a = math.radians(30 * k + 15)
        sh.append(('disc', px + math.cos(a) * 0.04, IZ0 + 0.33 + math.sin(a) * 0.015, 0.045, 0.008, blue))
# sea, waves, ship
sh.append(('rect', -0.1, IZ0 + 0.09, IX1 - IX0 - 0.01, 0.16, blue_lt))
for k in range(14):
    sh.append(('disc', IX0 + 0.04 + k * 0.07, IZ0 + 0.05 + 0.04 * (k % 2), 0.03, 0.006, blue, 0, 180))
sx, sz = -0.3, IZ0 + 0.17
sh += [('disc', sx, sz, 0.12, 0.035, blue, 180, 360), ('rect', sx, sz + 0.004, 0.24, 0.008, blue)]
for k, (mx, mh) in enumerate(((-0.07, 0.3), (0.0, 0.36), (0.07, 0.26))):
    sh.append(('rect', sx + mx, sz + mh / 2, 0.005, mh, blue))
    for j in range(2):
        sh.append(('rect', sx + mx, sz + 0.07 + j * 0.1, 0.07 - 0.012 * j, 0.07, white))
        sh.append(('rect', sx + mx, sz + 0.07 + j * 0.1, 0.074 - 0.012 * j, 0.004, blue))
sh += [('rect', sx, sz + mh + 0.07, 0.02, 0.01, blue)]
sh += [('disc', 0.05, IZ0 + 0.1, 0.04, 0.012, blue, 180, 360), ('rect', 0.05, IZ0 + 0.13, 0.003, 0.06, blue), ('disc', 0.065, IZ0 + 0.14, 0.012, 0.025, white, -90, 90)]
parts.append(W.flat('painting', (0, Y, 0), F[0], F[1], sh, c, step=0.0002))
tk.join(parts, 'azulejo_panel')
K.finish()
