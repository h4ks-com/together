import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('kovyor')
M = tk.mat
c = tk.col('item')

# A Russian kovyor hung on the wall, the way every Soviet flat had one: a deep red pile rug with a dark blue
# outer border, a guard stripe of ivory, a field of red scattered with small motifs, and a great central medallion
# (a stepped, star-edged lozenge) in navy, ivory and gold; tasselled fringe top and bottom; hung from a wooden batten.
red = M('fabric_kovyor_red', '#9B1B22', rough=1.0, paint=0.07, scale=10)
red_dk = M('fabric_kovyor_maroon', '#6E1218', rough=1.0, paint=0.07, scale=10)
navy = M('fabric_kovyor_navy', '#1E2A55', rough=1.0, paint=0.06, scale=10)
ivory = M('fabric_kovyor_ivory', '#EADFC6', rough=1.0, paint=0.05, scale=10)
gold = M('fabric_kovyor_gold', '#D49A34', rough=1.0, paint=0.06, scale=10)
green = M('fabric_kovyor_green', '#2E5E44', rough=1.0, paint=0.06, scale=10)
fringe = M('fabric_kovyor_fringe', '#E8DCC2', rough=1.0, paint=0.04, scale=12)
wood = M('wood_batten', '#7A5032', rough=0.6, paint=0.05, scale=3)

Wd, Ht = 2.0, 1.4
Z0 = 0.35               # the rug's bottom edge above the floor (it hangs over a sofa or a bed)
ZC = Z0 + Ht / 2
parts = []
# the rug body, thick pile, hanging flat against the wall (its back at y = 0, front facing -y)
parts.append(W.bevbox('rug', -Wd / 2, -0.012, Z0, Wd / 2, 0.0, Z0 + Ht, red, bevel=0.004, segs=2))


def F(shapes):
    return W.flat('pattern', (0, -0.0125, ZC), (1, 0, 0), (0, 0, 1), shapes, c)


# borders
S = []
S += [('rect', 0, 0, Wd - 0.04, Ht - 0.04, navy), ('rect', 0, 0, Wd - 0.22, Ht - 0.22, ivory), ('rect', 0, 0, Wd - 0.25, Ht - 0.25, red_dk),
      ('rect', 0, 0, Wd - 0.29, Ht - 0.29, ivory), ('rect', 0, 0, Wd - 0.32, Ht - 0.32, red)]
# a running pattern of little rosettes in the navy border
for k in range(22):
    x = -Wd / 2 + 0.11 + k * (Wd - 0.22) / 21
    for y in (-Ht / 2 + 0.065, Ht / 2 - 0.065):
        S += [('disc', x, y, 0.028, 0.028, gold), ('disc', x, y, 0.016, 0.016, red), ('disc', x, y, 0.006, 0.006, ivory)]
for k in range(14):
    y = -Ht / 2 + 0.11 + k * (Ht - 0.22) / 13
    for x in (-Wd / 2 + 0.065, Wd / 2 - 0.065):
        S += [('disc', x, y, 0.028, 0.028, gold), ('disc', x, y, 0.016, 0.016, red), ('disc', x, y, 0.006, 0.006, ivory)]
# corner pieces: quarter medallions in each corner of the field
for sx in (-1, 1):
    for sy in (-1, 1):
        cx, cy = sx * (Wd / 2 - 0.16), sy * (Ht / 2 - 0.16)
        S += [('disc', cx, cy, 0.17, 0.17, navy, 0, 360), ('disc', cx, cy, 0.13, 0.13, gold), ('disc', cx, cy, 0.1, 0.1, red_dk), ('disc', cx, cy, 0.05, 0.05, ivory)]
# field motifs: little stars (boteh-like drops) scattered on a grid
for i in range(7):
    for j in range(4):
        x = -0.75 + i * 0.25
        y = -0.42 + j * 0.28
        if abs(x) < 0.45 and abs(y) < 0.4:
            continue
        S += [('disc', x, y, 0.03, 0.045, green), ('disc', x, y + 0.01, 0.016, 0.022, gold)]
parts.append(F(S))

# the central medallion: a stepped lozenge with star points, layered
med = []
for k, (rx, ry, col) in enumerate(((0.48, 0.42, navy), (0.44, 0.38, gold), (0.4, 0.34, navy), (0.34, 0.29, ivory), (0.3, 0.25, red_dk),
                                    (0.22, 0.18, navy), (0.16, 0.13, gold), (0.11, 0.09, red), (0.05, 0.05, ivory))):
    # a lozenge from four rects stepping in, plus a disc to soften it
    for s in range(4):
        f = 1 - s * 0.22
        med.append(('rect', 0, 0, rx * 2 * f, ry * 2 * (0.22 + s * 0.26), col))
    if k in (0, 3, 6):
        for a in range(8):
            ang = 2 * math.pi * a / 8
            med.append(('disc', math.cos(ang) * rx * 0.95, math.sin(ang) * ry * 0.95, 0.03 * (1 - k * 0.1), 0.03 * (1 - k * 0.1), col))
parts.append(W.flat('medallion', (0, -0.0135, ZC), (1, 0, 0), (0, 0, 1), med, c))
# pendants above and below the medallion
for sy in (-1, 1):
    parts.append(W.flat('pendant', (0, -0.0136, ZC + sy * 0.5), (1, 0, 0), (0, 0, 1),
                         [('rect', 0, 0, 0.16, 0.08, navy), ('rect', 0, 0, 0.12, 0.05, gold), ('disc', 0, 0, 0.02, 0.02, red)], c))

# fringe top and bottom
for z, sgn in ((Z0, -1), (Z0 + Ht, 1)):
    for k in range(40):
        x = -Wd / 2 + 0.03 + k * (Wd - 0.06) / 39
        parts.append(tk.rod('fringe', (x, -0.006, z), (x + 0.004, -0.008, z + sgn * 0.06), 0.003, fringe, c, segs=4))
# hung from a wooden batten along the top, with two screws
parts.append(W.bevbox('batten', -Wd / 2 - 0.03, -0.03, Z0 + Ht - 0.01, Wd / 2 + 0.03, 0.0, Z0 + Ht + 0.04, wood, bevel=0.006, segs=2))

tk.join(parts, 'kovyor')
K.finish()
