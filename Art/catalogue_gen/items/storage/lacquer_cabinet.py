import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lacquer_cabinet')
M = tk.mat
c = tk.col('item')

# A Chinese cabinet in cinnabar lacquer: a tall case standing on a low frame with cusped aprons and short legs, two
# doors meeting at a central stile, each painted in gold with a landscape of pines, a pavilion and cranes inside a
# gold border; big round brass hinge plates, a brass lock plate with two pulls, a black-lacquered cornice and plinth.
# Inside: two shelves on which things can be kept.
red = M('paint_lacquer_cinnabar', '#A8241C', rough=0.25, paint=0.05, scale=4)
black = M('paint_lacquer_black', '#1E1514', rough=0.25, paint=0.04, scale=4)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05, scale=8)
gold_dk = M('paint_gilt_dark', '#A9822F', rough=0.4, paint=0.05, scale=8)
brass = M('metal_brass_bright', '#D2AE55', rough=0.3, paint=0.03, scale=6)
inside = M('paint_lacquer_inside', '#7E1E17', rough=0.5, paint=0.05, scale=4)

W0, D0 = 0.5, 0.25           # half width, half depth of the case
Z0, Z1 = 0.22, 1.66          # case bottom and top
T = 0.022
parts = []

# --- the stand: a frame with cusped aprons on four short square legs with hoof feet
for sx in (-1, 1):
    for sy in (-1, 1):
        x, y = sx * (W0 - 0.03), sy * (D0 - 0.03)
        parts.append(tk.loft('leg', [((x, y, 0.0), 0.03, 0.03), ((x - sx * 0.006, y - sy * 0.006, 0.03), 0.026, 0.026), ((x, y, 0.06), 0.022, 0.022), ((x, y, Z0), 0.025, 0.025)], black, c, n=12, p=4.0))
parts.append(W.bevbox('stand_top', -W0 - 0.01, -D0 - 0.01, Z0 - 0.03, W0 + 0.01, D0 + 0.01, Z0, black, bevel=0.006, segs=2))
for sy in (-1, 1):
    pts = [(t * (W0 - 0.06), -0.02 - 0.06 * (1 - abs(t) ** 2) - 0.01 * math.cos(t * math.pi * 3) * (1 - abs(t))) for t in [-1 + 2 * i / 24 for i in range(25)]]
    parts.append(W.slab('apron', [(-(W0 - 0.06), 0)] + pts + [(W0 - 0.06, 0)], (0, sy * (D0 - 0.02) + (0.016 if sy > 0 else 0), Z0 - 0.03), (1, 0, 0), (0, 0, 1), 0.016, red, bev=0.002))

# --- the case: hollow, open at the front behind the doors
parts.append(W.bevbox('case_back', -W0, D0 - T, Z0, W0, D0, Z1, red, bevel=0.003, segs=1))
for sx in (-1, 1):
    parts.append(W.bevbox('case_side', sx * W0 - (T if sx > 0 else 0), -D0, Z0, sx * W0 + (0 if sx > 0 else T), D0, Z1, red, bevel=0.004, segs=2))
parts.append(W.bevbox('case_floor', -W0, -D0, Z0, W0, D0, Z0 + T, inside, bevel=0.002, segs=1))
parts.append(W.bevbox('case_top', -W0, -D0, Z1 - T, W0, D0, Z1, red, bevel=0.004, segs=2))
# inside: a shelf at a third and two thirds, lacquered darker
shelves = [Z0 + T + (Z1 - Z0 - 2 * T) * k / 3 for k in (1, 2)]
for z in shelves:
    parts.append(W.bevbox('shelf', -W0 + T, -D0 + 0.03, z - 0.012, W0 - T, D0 - T, z, inside, bevel=0.002, segs=1))
levels = [Z0 + T] + shelves + [Z1 - T]
for k in range(3):
    K.inside('shelf_%d' % (k + 1), (-W0 + T + 0.01, -D0 + 0.04, levels[k] + 0.001), (W0 - T - 0.01, D0 - T - 0.01, levels[k + 1] - 0.012 - 0.01))
# black cornice and a moulded band at the base of the case
parts.append(W.bevbox('cornice', -W0 - 0.02, -D0 - 0.02, Z1, W0 + 0.02, D0 + 0.02, Z1 + 0.04, black, bevel=0.01, segs=3))
parts.append(W.bevbox('base_band', -W0 - 0.008, -D0 - 0.008, Z0, W0 + 0.008, D0 + 0.008, Z0 + 0.03, black, bevel=0.006, segs=2))
# the central stile the doors close against
parts.append(W.bevbox('stile', -0.012, -D0 - 0.006, Z0 + 0.03, 0.012, -D0 + 0.02, Z1, red, bevel=0.003, segs=1))


def painting(cx, w, h, flip):
    """The gold landscape on a door, as flat shapes (in door-face units, centred)."""
    s = []
    s += [('rect', 0, 0, w, h, gold), ('rect', 0, 0, w - 0.016, h - 0.016, red), ('rect', 0, 0, w - 0.03, h - 0.03, gold_dk), ('rect', 0, 0, w - 0.036, h - 0.036, red)]
    f = -1 if flip else 1
    # hills along the bottom
    for k, (u, r) in enumerate(((-0.12, 0.14), (0.04, 0.18), (0.16, 0.11))):
        s.append(('disc', u * f, -h / 2 + 0.06, r, r * 0.55, gold_dk, 0, 180))
    # a pine: trunk and three tiers of needles
    px = 0.08 * f
    s.append(('rect', px, -h / 2 + 0.3, 0.018, 0.36, gold))
    for k, (dz, r) in enumerate(((0.42, 0.12), (0.54, 0.1), (0.64, 0.075))):
        s.append(('disc', px + 0.02 * f, -h / 2 + dz, r, r * 0.35, gold))
    # a pavilion with a curved roof
    vx = -0.1 * f
    s += [('rect', vx, -h / 2 + 0.23, 0.1, 0.08, gold), ('rect', vx, -h / 2 + 0.23, 0.07, 0.05, red),
          ('disc', vx, -h / 2 + 0.28, 0.085, 0.025, gold, 0, 180), ('rect', vx, -h / 2 + 0.285, 0.18, 0.012, gold)]
    # cranes flying, and clouds
    for k, (u, v) in enumerate(((-0.1, 0.32), (0.02, 0.4), (-0.05, 0.25))):
        s += [('disc', u * f, h / 2 - v + 0.2, 0.035, 0.008, gold), ('disc', (u + 0.03) * f, h / 2 - v + 0.205, 0.008, 0.008, gold)]
    for k, (u, v) in enumerate(((0.12, 0.12), (-0.14, 0.16))):
        s += [('disc', u * f, h / 2 - v, 0.04, 0.02, gold_dk), ('disc', (u + 0.03) * f, h / 2 - v + 0.012, 0.03, 0.018, gold_dk)]
    return s


# --- the doors
DZ0, DZ1 = Z0 + 0.035, Z1 - 0.008
for sx in (-1, 1):
    x0, x1 = (-W0 + 0.004, -0.013) if sx < 0 else (0.013, W0 - 0.004)
    q = [W.bevbox('door', x0, -D0 - 0.004, DZ0, x1, -D0 + 0.018, DZ1, red, bevel=0.004, segs=2)]
    cx = (x0 + x1) / 2
    w, h = (x1 - x0) - 0.05, (DZ1 - DZ0) - 0.08
    q.append(W.flat('door_art', (cx, -D0 - 0.0045, (DZ0 + DZ1) / 2), (1, 0, 0), (0, 0, 1), painting(cx, w, h, sx > 0), c))
    # round brass hinge plates on the outer edge, top and bottom
    hx = x0 + 0.04 if sx < 0 else x1 - 0.04
    for z in (DZ0 + 0.14, DZ1 - 0.14):
        q.append(tk.lathe('hinge_plate', [(0.0, 0.0), (0.05, 0.0), (0.052, 0.002), (0.048, 0.004), (0.0, 0.005)], (hx, -D0 - 0.004, z), brass, c, segs=28, axis='y', resample=2))
        tk.rot(q[-1], rz=180, pivot=(hx, -D0 - 0.004, z))
        q.append(W.flat('hinge_ring', (hx, -D0 - 0.0095, z), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.038, 0.038, gold_dk), ('disc', 0, 0, 0.032, 0.032, brass)], c))
    # each door's half of the lock plate, and its pull
    lx = x1 - 0.03 if sx < 0 else x0 + 0.03
    q.append(W.bevbox('lock_half', min(lx, lx + 0.03 * -sx) - 0.0 if False else (x1 - 0.045 if sx < 0 else x0), -D0 - 0.008, (DZ0 + DZ1) / 2 - 0.12,
                      (x1 if sx < 0 else x0 + 0.045), -D0 - 0.004, (DZ0 + DZ1) / 2 + 0.12, brass, bevel=0.003, segs=1))
    q.append(tk.lathe('pull', [(0.0, 0.0), (0.01, 0.0), (0.01, 0.006), (0.005, 0.012), (0.0, 0.03)], (lx, -D0 - 0.008, (DZ0 + DZ1) / 2 - 0.06), brass, c, segs=12, axis='y', resample=2))
    tk.rot(q[-1], rz=180, pivot=(lx, -D0 - 0.008, (DZ0 + DZ1) / 2 - 0.06))
    q.append(tk.arc('pull_ring', (lx, -D0 - 0.03, (DZ0 + DZ1) / 2 - 0.085), 0.016, 0, 360, 0.0025, brass, c, plane='xz', steps=18, segs=6))
    K.part('door_%s' % ('left' if sx < 0 else 'right'), q, kind='door', hinge=((x0 if sx < 0 else x1), -D0 + 0.007, DZ0), angle=110)
# the lock's hasp pin across the join
parts.append(tk.lathe('lock_pin', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.03), (0.0, 0.03)], (0, -D0 - 0.03, (DZ0 + DZ1) / 2 + 0.04), brass, c, segs=10, axis='x', resample=0))

tk.join(parts, 'lacquer_cabinet')
K.finish()
