"""U-shaped sofa that seats five, opening toward the TV wall (west). Re-runnable."""
import bpy, tk

M = tk.mat
tk.clear('Sofa_U')
furn = tk.col('Furniture')
liv = tk.col('F_Living', furn)
c = tk.col('Sofa_U', liv)
oat = M('fabric_oatmeal', '#DDD2C6', paint=0.06, scale=5)
woodb = M('wood_caramel', '#CC9367', scale=2)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)

X0, X1, Y0, Y1 = 2.7, 5.6, 5.9, 9.5   # footprint
A = 0.95                               # arm-run depth
SH = 0.44                              # seat height
BK = 0.24                              # back / side rail thickness
parts = []

# wooden plinth + stubby legs
for (a, b, d, e) in [(X1 - 1.0, Y0, X1, Y1), (X0, Y0, X1 - 1.0, Y0 + A), (X0, Y1 - A, X1 - 1.0, Y1)]:
    parts.append(tk.box('plinth', a + 0.03, b + 0.03, 0.09, d - 0.03, e - 0.03, 0.2, woodb, c, bevel=0.03))
for (x, y) in [(X0 + .12, Y0 + .12), (X0 + .12, Y0 + A - .12), (X0 + .12, Y1 - .12), (X0 + .12, Y1 - A + .12),
               (X1 - .12, Y0 + .12), (X1 - .12, Y1 - .12), (X1 - .88, Y0 + .12), (X1 - .88, Y1 - .12),
               (X1 - .12, (Y0 + Y1) / 2), (X1 - .88, (Y0 + Y1) / 2)]:
    parts.append(tk.cyl('leg', x, y, 0, 0.1, 0.035, 0.05, woodb, c, segs=16))

# upholstered body under the cushions
parts.append(tk.soft('body', X1 - 1.0, Y0, 0.18, X1, Y1, 0.32, oat, c, r=0.06))
parts.append(tk.soft('body', X0, Y0, 0.18, X1 - 0.9, Y0 + A, 0.32, oat, c, r=0.06))
parts.append(tk.soft('body', X0, Y1 - A, 0.18, X1 - 0.9, Y1, 0.32, oat, c, r=0.06))

# plump outer back and side rails
parts.append(tk.soft('back', X1 - BK, Y0, 0.2, X1, Y1, 0.86, oat, c, r=0.11, puff=0.02))
parts.append(tk.soft('side', X0 + 0.05, Y0, 0.2, X1 - 0.1, Y0 + BK, 0.80, oat, c, r=0.11, puff=0.02))
parts.append(tk.soft('side', X0 + 0.05, Y1 - BK, 0.2, X1 - 0.1, Y1, 0.80, oat, c, r=0.11, puff=0.02))


REAL = getattr(tk, 'REAL_SOFT', False)   # cushions come from the cloth job instead


def seat(a, b, d, e):
    if REAL:
        return
    parts.append(tk.soft('seat', a + .01, b + .01, 0.3, d - .01, e - .01, SH + 0.03, oat, c, r=0.07, puff=0.035))


seat(X1 - 1.0, Y0 + BK, X1 - BK, Y0 + A)
seat(X1 - 1.0, Y0 + A, X1 - BK, (Y0 + Y1) / 2)
seat(X1 - 1.0, (Y0 + Y1) / 2, X1 - BK, Y1 - A)
seat(X1 - 1.0, Y1 - A, X1 - BK, Y1 - BK)
mid = (X0 + X1 - 1.0) / 2
for (b, e) in [(Y0 + BK, Y0 + A), (Y1 - A, Y1 - BK)]:
    seat(X0 + 0.05, b, mid, e)
    seat(mid, b, X1 - 1.0, e)


def backc(a, b, d, e, axis):
    if REAL:
        return
    o = tk.soft('backc', a, b, SH + 0.02, d, e, SH + 0.5, oat, c, r=0.085, puff=0.05)
    if axis == 'x':
        tk.rot(o, ry=-9)
    elif axis == 's':
        tk.rot(o, rx=-9)
    else:
        tk.rot(o, rx=9)
    parts.append(o)


bx0, bx1 = X1 - BK - 0.2, X1 - BK + 0.02
n = 4
L = (Y1 - Y0 - 2 * BK - 0.3) / n
for i in range(n):
    backc(bx0, Y0 + BK + 0.15 + i * L + 0.01, bx1, Y0 + BK + 0.15 + (i + 1) * L - 0.01, 'x')
for i in range(2):
    a = X0 + 0.1 + i * (mid - X0 - 0.05)
    d = a + (mid - X0 - 0.07)
    backc(a, Y0 + BK - 0.02, d, Y0 + BK + 0.2, 's')
    backc(a, Y1 - BK - 0.2, d, Y1 - BK + 0.02, 'n')
sofa = tk.join(parts, 'Sofa_U')


def pillow(name, x, y, s, m, rz, tilt):
    if REAL:
        return None
    o = tk.soft(name, x - s / 2, y - 0.07, SH + 0.04, x + s / 2, y + 0.07, SH + 0.04 + s, m, c, r=0.065, puff=0.07, cuts=7)
    tk.rot(o, rx=tilt)
    tk.rot(o, rz=rz)
    return o


pillow('Pillow_sage_1', X0 + 0.45, Y0 + BK + 0.27, 0.42, sage, 8, -18)
pillow('Pillow_rose_1', X0 + 0.9, Y0 + BK + 0.3, 0.36, rose, -14, -22)
pillow('Pillow_cream_1', X1 - BK - 0.33, Y1 - BK - 0.5, 0.42, creamf, 62, -20)
pillow('Pillow_sage_2', X0 + 0.5, Y1 - BK - 0.27, 0.42, sage, 172, -18)
pillow('Pillow_rose_2', X1 - BK - 0.36, Y0 + 1.5, 0.38, rose, 98, -20)
print('sofa polys', len(sofa.data.polygons))
