# -*- coding: utf-8 -*-
"""Label pictures and shapes for the larder, frozen, drinks, snacks and Christmas goods, used by labels.py.

SHAPES = {id: {...}}: proportions, windows, wrap bands and net weights where the real pack differs from its pack kind's
defaults (a squat sweetcorn tin, a flat pizza box, a landscape stock-cube box, a tall salt drum...). labels.py merges
them over its SHAPE and packkit builds to them, so the model and the picture agree: after changing an entry, run
labels.py for that id and rebuild its model.

MOTIFS = {id: draw(d, box, g)}: the drawn picture of what is inside, in place of labels.py's generic one (peppercorns
for cinnamon, a cow for vegetable suet, a teacup for orange juice...).

Nothing here imports PIL or labels at the top: packkit imports labels (and so this file) inside Blender, where there is
no PIL. The drawing helpers come from labels when a picture is drawn.
"""
import math

# ------------------------------------------------------------------------------------------------ shapes

SHAPES = {
    # baking
    'self_raising_flour': dict(texture='paper'),
    'yeast': dict(props=(1.0, 0.05, 0.62), weight=(21, 'g')),               # a strip of three 7 g sachets
    'baking_powder': dict(props=(0.72, 0.72, 1.0), weight=(170, 'g')),      # a little tall tub
    'vanilla': dict(weight=(38, 'ml')),
    'golden_syrup': dict(weight=(454, 'g')),
    'glace_cherries': dict(weight=(200, 'g')),
    'marzipan': dict(weight=(500, 'g')),
    'ready_icing': dict(weight=(500, 'g')),
    'suet': dict(weight=(240, 'g')),
    'mixed_dried_fruit': dict(window=(0.2, 0.08, 0.8, 0.4)),               # the fruit shows through the film
    'ground_almonds': dict(window=(0.24, 0.08, 0.76, 0.36)),
    # spices: real jar weights
    'mixed_spice': dict(weight=(28, 'g')), 'cinnamon': dict(weight=(39, 'g')), 'nutmeg': dict(weight=(45, 'g')),
    'cloves': dict(weight=(26, 'g')), 'bay_leaves': dict(weight=(4, 'g')), 'dried_sage': dict(weight=(14, 'g')),
    'mixed_herbs': dict(weight=(11, 'g')), 'paprika': dict(weight=(42, 'g')), 'curry_powder': dict(weight=(40, 'g')),
    'black_pepper': dict(props=(0.42, 0.42, 1.0), weight=(50, 'g')),        # a slimmer grinder
    'salt': dict(props=(0.62, 0.62, 1.0), weight=(750, 'g')),               # a tall drum
    # stock and gravy
    'chicken_stock': dict(props=(1.0, 0.33, 0.62), weight=(80, 'g')),      # the box is wider than tall
    'veg_stock': dict(props=(1.0, 0.33, 0.62), weight=(80, 'g')),
    'gravy_granules': dict(props=(0.66, 0.66, 1.0), weight=(200, 'g')),     # a tall tub
    # bottles, tins, jars
    'olive_oil': dict(props=(0.23, 0.23, 1.0), band=(0.08, 0.5)),         # a slim 500 ml glass bottle
    'malt_vinegar': dict(weight=(350, 'ml')),
    'ketchup': dict(props=(0.36, 0.36, 1.0), band=(0.12, 0.62), weight=(460, 'g')),
    'sweetcorn': dict(props=(1.0, 1.0, 0.8)),                              # a squat 198 g tin
    'tuna': dict(props=(1.0, 1.0, 0.42), weight=(145, 'g')),
    'instant_coffee': dict(weight=(200, 'g')),
    'cranberry_sauce': dict(weight=(250, 'g')),
    'goose_fat': dict(weight=(320, 'g')),
    'hot_chocolate': dict(props=(0.72, 0.72, 1.0)),
    # frozen
    'peas_fresh': dict(weight=(1, 'kg')),
    'roast_potatoes_frozen': dict(weight=(700, 'g')),
    'yorkshire_puddings': dict(weight=(220, 'g')),
    'fish_fingers': dict(props=(1.0, 0.62, 0.15), weight=(280, 'g')),     # a flat box
    'frozen_pizza': dict(props=(1.0, 1.0, 0.12), weight=(370, 'g')),      # a flat square box
    # drinks
    'orange_juice': dict(props=(0.3, 0.3, 1.0)),                           # 7 cm square: a litre
    'apple_juice': dict(props=(0.3, 0.3, 1.0)),
    'lemonade': dict(props=(0.34, 0.34, 1.0)),                             # 2 l: a wider bottle
    'tea_bags': dict(props=(1.0, 0.5, 0.82), weight=(250, 'g')),          # 80 bags: a wide box
    # snacks and Christmas
    'crisps': dict(weight=(150, 'g')),
    'digestives': dict(weight=(400, 'g')),
    'popcorn': dict(weight=(100, 'g')),
    'chestnuts': dict(weight=(200, 'g')),
    # six pies in two rows: an 18 x 12 x 4.7 cm box, stood on its long edge with the window on the front (packkit's
    # box contents only sit right behind a front window; with the window on top they float at the lid)
    'mince_pies': dict(props=(1.0, 0.26, 0.66), window=(0.07, 0.08, 0.93, 0.56), weight=(330, 'g')),
    'dinner_mints': dict(props=(1.0, 0.62, 0.13), weight=(200, 'g')),     # a flat box
    'crackers': dict(props=(1.0, 0.18, 0.72), weight=(6, 'pack'), style=0,
                     nonfood=dict(contents='CONTENTS: 6 crackers, each with a snap, a paper hat, a joke and a little gift.',
                                  warn='WARNING: not suitable for children under 3 years: small parts. Not to be eaten.',
                                  how='How to pull', steps=['Cross arms, hold an end each', 'Pull, and BANG!', 'Hat on, read the joke'])),                             # six crackers side by side, standing on its long edge
    'stuffing_mix': dict(weight=(170, 'g')),
    'bread_sauce': dict(weight=(40, 'g')),
}

# ------------------------------------------------------------------------------------------------ helpers

L = None


def _lab():
    global L
    if L is None:
        import labels
        L = labels
    return L


def _lw(S, k=90):
    return max(1, int(S / k))


def _rot(pts, x, y, deg):
    """Local points (about 0, 0) turned deg degrees and moved to (x, y)."""
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return [(x + px * c - py * s, y + px * s + py * c) for px, py in pts]


def _heap(d, cx, by, rw, hh, colour, S, seed, specks=60, speck=None):
    """A soft heap of powder or grains standing on y = by, rw wide each side, hh high."""
    pts = [(cx - rw, by)]
    for k in range(25):
        a = math.pi * k / 24
        pts.append((cx - rw * math.cos(a), by - hh * math.sin(a) ** 0.8))
    pts.append((cx + rw, by))
    d.polygon(pts, fill=colour, outline=L.dark(colour, 0.3), width=_lw(S))
    r = L.Rng(seed)
    for k in range(specks):
        a = r.u(0.08, math.pi - 0.08)
        rr = math.sqrt(r.r())
        x = cx - rw * 0.92 * math.cos(a) * rr
        y = by - hh * 0.9 * math.sin(a) * rr
        c = speck or (L.light(colour, 0.3) if k % 2 else L.dark(colour, 0.18))
        L.ell(d, x, y, S * 0.009, S * 0.009, fill=c, n=8)


def _cube(d, x, y, s, c, lw):
    """An isometric cube, the front corner of its top at (x, y)."""
    o = L.dark(c, 0.45)
    d.polygon([(x - s * 0.87, y - s * 0.5), (x, y), (x, y + s), (x - s * 0.87, y + s * 0.5)], fill=L.dark(c, 0.1), outline=o, width=lw)
    d.polygon([(x, y), (x + s * 0.87, y - s * 0.5), (x + s * 0.87, y + s * 0.5), (x, y + s)], fill=L.dark(c, 0.25), outline=o, width=lw)
    d.polygon([(x, y), (x + s * 0.87, y - s * 0.5), (x, y - s), (x - s * 0.87, y - s * 0.5)], fill=L.light(c, 0.18), outline=o, width=lw)


def _slab(d, x, y, W, D, H, c, lw):
    """A block seen from the front and a little above: its front W x H with the top left corner at (x, y)."""
    o = L.dark(c, 0.4)
    ox, oy = D * 0.55, -D * 0.4
    d.polygon([(x + W, y), (x + W + ox, y + oy), (x + W + ox, y + oy + H), (x + W, y + H)], fill=L.dark(c, 0.18), outline=o, width=lw)
    d.rectangle((x, y, x + W, y + H), fill=L.dark(c, 0.06), outline=o, width=lw)
    d.polygon([(x, y), (x + W, y), (x + W + ox, y + oy), (x + ox, y + oy)], fill=L.light(c, 0.15), outline=o, width=lw)


def _drop(d, x, y, r, c, lw):
    """A drop: round at the bottom (centre x, y), pointed above."""
    pts = []
    for k in range(32):
        a = 2 * math.pi * k / 32
        px, py = math.sin(a), math.cos(a)
        if py < 0:
            px *= (1 + py) ** 1.1
            py *= 2.2
        pts.append((x + px * r, y + py * r))
    d.polygon(pts, fill=c, outline=L.dark(c, 0.35), width=lw)
    L.ell(d, x - r * 0.38, y + r * 0.05, r * 0.16, r * 0.3, fill=L.light(c, 0.6))


def _cyl(d, cx, ytop, ybot, rx, ry, side, top, lw, outline=None):
    """A short upright cylinder seen a little from above (a cake layer, a tub)."""
    o = outline or L.dark(side, 0.35)
    L.ell(d, cx, ybot, rx, ry, fill=side, outline=o, width=lw)
    d.rectangle((cx - rx, ytop, cx + rx, ybot), fill=side)
    d.line([(cx - rx, ytop), (cx - rx, ybot)], fill=o, width=lw)
    d.line([(cx + rx, ytop), (cx + rx, ybot)], fill=o, width=lw)
    if top is not None:
        L.ell(d, cx, ytop, rx, ry, fill=top, outline=o, width=lw)


def _holly(d, x, y, Ln, rot, lw, colour=(38, 112, 58)):
    """A holly leaf, spiky edged, Ln long."""
    pts = []
    n = 5
    for k in range(2 * n + 1):
        t = k / (2 * n)
        pts.append(((t - 0.5) * Ln, -math.sin(math.pi * t) * Ln * 0.2 * (1.3 if k % 2 else 0.8)))
    for k in range(2 * n - 1, 0, -1):
        t = k / (2 * n)
        pts.append(((t - 0.5) * Ln, math.sin(math.pi * t) * Ln * 0.2 * (1.3 if k % 2 else 0.8)))
    d.polygon(_rot(pts, x, y, rot), fill=colour, outline=L.dark(colour, 0.45), width=lw)
    d.line(_rot([(-Ln * 0.42, 0), (Ln * 0.42, 0)], x, y, rot), fill=L.light(colour, 0.3), width=lw)


def _berries(d, x, y, r, lw, n=3, colour=(204, 28, 40)):
    for k in range(n):
        a = k * 2.1 + 0.4
        bx, by = x + math.cos(a) * r * 0.95, y + math.sin(a) * r * 0.95
        L.ell(d, bx, by, r, r, fill=colour, outline=L.dark(colour, 0.45), width=lw)
        L.ell(d, bx - r * 0.32, by - r * 0.32, r * 0.3, r * 0.24, fill=L.light(colour, 0.55))


def _plate(d, cx, cy, rx, ry, lw):
    L.ell(d, cx, cy, rx, ry, fill=(244, 244, 248), outline=(160, 160, 172), width=lw)
    L.ell(d, cx, cy - ry * 0.08, rx * 0.72, ry * 0.68, fill=(236, 236, 242))


def _steam(d, x, y, S, n=3):
    for k in range(n):
        pts = [(x + k * S * 0.08 + math.sin(t * 6.3 + k) * S * 0.02, y - t * S * 0.18) for t in [j / 10 for j in range(11)]]
        d.line(pts, fill=(255, 255, 255), width=max(2, int(S / 55)), joint='curve')


def _sparkle(d, X, Y, Z, colour=(255, 255, 255)):
    d.polygon([(X, Y - Z), (X + Z * 0.22, Y - Z * 0.22), (X + Z, Y), (X + Z * 0.22, Y + Z * 0.22), (X, Y + Z), (X - Z * 0.22, Y + Z * 0.22),
               (X - Z, Y), (X - Z * 0.22, Y - Z * 0.22)], fill=colour)


# ------------------------------------------------------------------------------------------------ the pictures: baking

def m_corn(d, box, g):
    """A cob of sweetcorn in its husk (cornflour is made from maize)."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    corn, green = (244, 196, 58), (118, 164, 72)
    L.lens(d, cx - S * 0.17, cy + S * 0.06, S * 0.7, S * 0.22, -80, L.dark(green, 0.1), L.dark(green, 0.4), lw)
    rot = -66
    ccx, ccy = cx + S * 0.03, cy - S * 0.05
    L.ell(d, ccx, ccy, S * 0.36, S * 0.135, fill=corn, outline=L.dark(corn, 0.35), width=lw, rot=rot)
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for i in range(-6, 7):
        t = i / 7.0
        hw = math.sqrt(max(0.0, 1 - t * t))
        if hw < 0.35:
            continue
        for j in range(-2, 3):
            u, v = t * S * 0.33, j / 2.6 * S * 0.115 * hw
            L.ell(d, ccx + u * c - v * s, ccy + u * s + v * c, S * 0.024, S * 0.019 * max(0.6, hw), fill=L.light(corn, 0.2),
                  outline=L.dark(corn, 0.28), width=1, rot=rot, n=12)
    L.lens(d, cx + S * 0.1, cy + S * 0.15, S * 0.6, S * 0.2, -50, green, L.dark(green, 0.4), lw)
    L.lens(d, cx - S * 0.03, cy + S * 0.22, S * 0.48, S * 0.16, -96, L.light(green, 0.12), L.dark(green, 0.4), lw)


def m_loaf(d, box, g):
    """A risen loaf on a board, and a little heap of yeast."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    crust = (204, 136, 62)
    board = (190, 146, 98)
    d.rounded_rectangle((cx - S * 0.46, cy + S * 0.22, cx + S * 0.4, cy + S * 0.32), radius=S * 0.03, fill=board, outline=L.dark(board, 0.4), width=lw)
    base, rw, hh, lx = cy + S * 0.24, S * 0.34, S * 0.46, cx - S * 0.04
    ys = base - hh * 0.36
    pts = [(lx - rw * 0.96, base), (lx - rw, ys)]
    for k in range(1, 24):
        a = math.pi * k / 24
        pts.append((lx - rw * (1 + 0.06 * math.sin(a)) * math.cos(a), ys - hh * 0.64 * math.sin(a) ** 0.8))
    pts += [(lx + rw, ys), (lx + rw * 0.96, base)]
    d.polygon(pts, fill=crust, outline=L.dark(crust, 0.4), width=lw)
    L.ell(d, lx - S * 0.14, cy - S * 0.13, S * 0.12, S * 0.05, fill=L.light(crust, 0.25), rot=-15)
    for k in range(4):
        x = lx - S * 0.25 + k * S * 0.14
        d.line([(x, cy - S * 0.06), (x + S * 0.07, cy - S * 0.17)], fill=L.light(crust, 0.5), width=max(2, int(S / 35)))
    _heap(d, cx + S * 0.36, cy + S * 0.3, S * 0.11, S * 0.08, L.rgb(g['raw']), S, L._h(g, 'y'), specks=18)


def m_cake(d, box, g):
    """A Victoria sponge on a plate: two risen layers with jam and cream, sugar on top."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    sponge, jam, cream = (230, 184, 100), (196, 34, 52), (252, 248, 236)
    _plate(d, cx, cy + S * 0.25, S * 0.46, S * 0.12, lw)
    rx, ry = S * 0.36, S * 0.1
    _cyl(d, cx, cy + S * 0.07, cy + S * 0.2, rx, ry, sponge, None, lw)
    _cyl(d, cx, cy + S * 0.04, cy + S * 0.07, rx, ry, jam, None, lw)
    _cyl(d, cx, cy + S * 0.01, cy + S * 0.04, rx, ry, cream, None, lw)
    _cyl(d, cx, cy - S * 0.13, cy + S * 0.01, rx, ry, sponge, L.light(sponge, 0.7), lw)
    r = L.Rng(L._h(g, 'cake'))
    for k in range(40):
        a, q = r.u(0, 2 * math.pi), math.sqrt(r.r())
        L.ell(d, cx + math.cos(a) * q * rx * 0.9, cy - S * 0.13 + math.sin(a) * q * ry * 0.85, S * 0.008, S * 0.006, fill=(255, 255, 255), n=8)


def m_vanilla(d, box, g):
    """Two vanilla pods and the orchid they come from."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    pod = (76, 44, 24)
    for oy, bend, tilt in ((0.1, 0.08, 0.1), (0.22, -0.05, -0.06)):
        pts = [(cx - S * 0.42 + t * S * 0.84, cy + oy * S - math.sin(t * math.pi) * bend * S + (t - 0.5) * tilt * S) for t in [j / 15 for j in range(16)]]
        L.curve_band(d, pts, S * 0.055, S * 0.022, pod, L.dark(pod, 0.45), lw)
        d.line([(p[0], p[1] - S * 0.008) for p in pts[2:12]], fill=L.light(pod, 0.25), width=max(1, int(S / 120)))
    fx, fy = cx + S * 0.12, cy - S * 0.2
    L.lens(d, fx - S * 0.25, fy - S * 0.02, S * 0.3, S * 0.1, 195, (90, 140, 70), (50, 90, 40), lw)
    petal = (242, 234, 176)
    for k in range(5):
        a = k * 72 - 90
        px, py = fx + math.cos(math.radians(a)) * S * 0.1, fy + math.sin(math.radians(a)) * S * 0.1
        L.lens(d, px, py, S * 0.21, S * 0.09, a, petal, L.dark(petal, 0.3), lw)
    L.ell(d, fx, fy + S * 0.02, S * 0.06, S * 0.07, fill=(236, 200, 80), outline=(170, 130, 40), width=lw)
    L.ell(d, fx, fy + S * 0.01, S * 0.024, S * 0.03, fill=(180, 120, 40))


def m_syrup(d, box, g):
    """Golden syrup running off a spoon into a pool."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    gold = (232, 166, 46)
    L.ell(d, cx - S * 0.02, cy + S * 0.3, S * 0.36, S * 0.09, fill=gold, outline=L.dark(gold, 0.3), width=lw)
    L.ell(d, cx - S * 0.13, cy + S * 0.28, S * 0.12, S * 0.025, fill=L.light(gold, 0.5))
    pts = [(cx + S * 0.0 + math.sin(t * 4) * S * 0.015, cy - S * 0.12 + t * S * 0.4) for t in [j / 12 for j in range(13)]]
    L.curve_band(d, pts, S * 0.06, S * 0.032, gold, L.dark(gold, 0.25), lw)
    d.line([(p[0] - S * 0.01, p[1]) for p in pts[1:10]], fill=L.light(gold, 0.45), width=max(2, int(S / 70)))
    silver = (206, 210, 216)
    d.line([(cx + S * 0.12, cy - S * 0.2), (cx + S * 0.46, cy - S * 0.4)], fill=L.dark(silver, 0.2), width=max(4, int(S / 18)))
    L.ell(d, cx + S * 0.02, cy - S * 0.15, S * 0.14, S * 0.075, fill=silver, outline=L.dark(silver, 0.35), width=lw, rot=-18)
    L.ell(d, cx + S * 0.02, cy - S * 0.155, S * 0.11, S * 0.05, fill=gold, rot=-18)
    L.ell(d, cx - S * 0.02, cy - S * 0.17, S * 0.04, S * 0.015, fill=L.light(gold, 0.55), rot=-18)


def m_sugar(d, box, g):
    """A heap of soft brown sugar with sugar cubes."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    c = L.rgb(g['raw'])
    _heap(d, cx - S * 0.06, cy + S * 0.3, S * 0.38, S * 0.42, c, S, L._h(g, 'sugar'), specks=90)
    _cube(d, cx + S * 0.28, cy + S * 0.18, S * 0.12, L.light(c, 0.1), lw)
    _cube(d, cx + S * 0.14, cy + S * 0.28, S * 0.1, c, lw)


def m_cherries(d, box, g):
    """A pair of shiny glacé cherries on their stalks, and loose ones."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    red, stalk = (204, 18, 40), (110, 132, 52)
    top = (cx + S * 0.06, cy - S * 0.4)
    for (bx, by) in ((cx - S * 0.16, cy + S * 0.02), (cx + S * 0.16, cy + S * 0.08)):
        pts = [(top[0] + (bx - top[0]) * t + math.sin(t * math.pi) * S * 0.06 * (1 if bx < cx else -0.5), top[1] + (by - S * 0.14 - top[1]) * t) for t in [j / 8 for j in range(9)]]
        d.line(pts, fill=stalk, width=max(2, int(S / 50)), joint='curve')
    L.lens(d, top[0] + S * 0.14, top[1] + S * 0.04, S * 0.28, S * 0.11, 20, (90, 150, 60), (50, 100, 40), lw)
    for (bx, by, r) in ((cx - S * 0.16, cy + S * 0.02, S * 0.15), (cx + S * 0.16, cy + S * 0.08, S * 0.15), (cx - S * 0.3, cy + S * 0.32, S * 0.1),
                        (cx + S * 0.0, cy + S * 0.34, S * 0.1), (cx + S * 0.3, cy + S * 0.34, S * 0.09)):
        L.ell(d, bx, by, r, r * 0.95, fill=red, outline=L.dark(red, 0.45), width=lw)
        L.ell(d, bx - r * 0.3, by - r * 0.25, r * 0.38, r * 0.26, fill=L.light(red, 0.35), rot=-30)
        L.ell(d, bx - r * 0.38, by - r * 0.32, r * 0.14, r * 0.1, fill=(255, 240, 240))
        d.arc((bx - r * 0.25, by - r * 1.02, bx + r * 0.25, by - r * 0.7), 20, 160, fill=L.dark(red, 0.35), width=lw)


def _almond(d, x, y, Ln, rot, lw, c=(186, 124, 74)):
    pts = []
    for k in range(32):
        t = 2 * math.pi * k / 32
        px = math.cos(t) * 0.5
        py = math.sin(t) * 0.31 * (0.55 + 0.9 * (0.5 - px)) ** 0.7     # round at -x, pointed at +x
        pts.append((px * Ln, py * Ln))
    d.polygon(_rot(pts, x, y, rot), fill=c, outline=L.dark(c, 0.4), width=lw)
    for off in (-0.08, 0.06):
        d.line(_rot([(-Ln * 0.3, off * Ln), (0, off * Ln * 1.3), (Ln * 0.3, off * Ln * 0.6)], x, y, rot), fill=L.dark(c, 0.22), width=lw, joint='curve')
    L.ell(d, *_rot([(-Ln * 0.12, -Ln * 0.08)], x, y, rot)[0], Ln * 0.12, Ln * 0.05, fill=L.light(c, 0.3), rot=rot)


def m_ground_almonds(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _heap(d, cx - S * 0.05, cy + S * 0.32, S * 0.4, S * 0.36, L.rgb(g['raw']), S, L._h(g, 'alm'), specks=70)
    for (ox, oy, rot) in ((0.28, -0.2, -30), (0.3, 0.12, 15), (0.08, 0.38, -5)):
        _almond(d, cx + ox * S, cy + oy * S, S * 0.26, rot, lw)
    _almond(d, cx - S * 0.32, cy - S * 0.3, S * 0.24, 40, lw, c=(240, 226, 196))


def m_marzipan(d, box, g):
    """A block of golden marzipan with almonds."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _slab(d, cx - S * 0.4, cy - S * 0.06, S * 0.56, S * 0.36, S * 0.22, (242, 214, 120), lw)
    for (ox, oy, rot) in ((0.3, 0.24, -20), (0.3, -0.1, 30), (0.0, 0.36, 5)):
        _almond(d, cx + ox * S, cy + oy * S, S * 0.24, rot, lw)


def m_iced_cake(d, box, g):
    """A round cake under smooth white icing, with a ribbon and holly."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    white = (250, 250, 252)
    L.ell(d, cx, cy + S * 0.26, S * 0.46, S * 0.12, fill=(226, 190, 90), outline=(170, 130, 50), width=lw)   # the gold board
    _cyl(d, cx, cy - S * 0.08, cy + S * 0.22, S * 0.38, S * 0.11, white, white, lw, outline=(180, 186, 200))
    d.rectangle((cx - S * 0.38, cy + S * 0.08, cx + S * 0.38, cy + S * 0.14), fill=(190, 30, 44))
    L.ell(d, cx, cy + S * 0.14, S * 0.38, S * 0.11, fill=None, outline=(190, 30, 44), width=max(2, int(S / 40)))
    _holly(d, cx - S * 0.08, cy - S * 0.1, S * 0.26, -15, lw)
    _holly(d, cx + S * 0.1, cy - S * 0.08, S * 0.24, 25, lw)
    _berries(d, cx + S * 0.0, cy - S * 0.12, S * 0.035, lw)


def m_suet(d, box, g):
    """Fluffy suet dumplings on a casserole of stew."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    pot = (160, 44, 38)
    _cyl(d, cx, cy - S * 0.02, cy + S * 0.26, S * 0.42, S * 0.1, pot, None, lw)
    for sx in (-1, 1):
        d.rounded_rectangle((cx + sx * S * 0.42 - S * 0.06, cy + S * 0.02, cx + sx * S * 0.42 + S * 0.06, cy + S * 0.07), radius=S * 0.02, fill=L.dark(pot, 0.1))
    L.ell(d, cx, cy - S * 0.02, S * 0.42, S * 0.1, fill=(118, 62, 32), outline=L.dark(pot, 0.4), width=lw)
    L.ell(d, cx + S * 0.2, cy - S * 0.01, S * 0.05, S * 0.02, fill=(230, 120, 40))
    dough = (242, 230, 198)
    for (ox, oy, r) in ((-0.2, -0.08, 0.12), (0.12, -0.1, 0.12), (-0.03, -0.0, 0.11)):
        X, Y, R = cx + ox * S, cy + oy * S, r * S
        L.ell(d, X, Y, R, R * 0.8, fill=dough, outline=L.dark(dough, 0.35), width=lw)
        L.ell(d, X + R * 0.1, Y + R * 0.3, R * 0.8, R * 0.4, fill=L.dark(dough, 0.07))
        L.ell(d, X - R * 0.3, Y - R * 0.3, R * 0.35, R * 0.2, fill=(255, 252, 244))
        L.ell(d, X + R * 0.3, Y - R * 0.2, R * 0.08, R * 0.05, fill=(80, 140, 60))


# ------------------------------------------------------------------------------------------------ spices

def _quill(d, a, b, r, c, lw):
    """A cinnamon stick from a to b, its rolled end at b."""
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    ln = math.hypot(dx, dy) or 1
    nx, ny = -dy / ln * r, dx / ln * r
    d.polygon([(ax + nx, ay + ny), (bx + nx, by + ny), (bx - nx, by - ny), (ax - nx, ay - ny)], fill=c, outline=L.dark(c, 0.4), width=lw)
    for k in (-0.45, 0.35):
        d.line([(ax + nx * k + dx * 0.04, ay + ny * k + dy * 0.04), (bx + nx * k - dx * 0.06, by + ny * k - dy * 0.06)], fill=L.dark(c, 0.22), width=lw)
    L.ell(d, bx, by, r, r, fill=L.light(c, 0.15), outline=L.dark(c, 0.4), width=lw)
    d.arc((bx - r * 0.72, by - r * 0.72, bx + r * 0.72, by + r * 0.72), 30, 320, fill=L.dark(c, 0.35), width=lw)
    d.arc((bx - r * 0.38, by - r * 0.38, bx + r * 0.38, by + r * 0.38), 0, 270, fill=L.dark(c, 0.35), width=lw)


def _nutmeg(d, x, y, r, rot, lw, seed, halved=False):
    c = (150, 104, 64)
    rr = L.Rng(seed)
    if halved:
        L.ell(d, x, y, r, r * 0.8, fill=(214, 170, 118), outline=L.dark(c, 0.45), width=lw, rot=rot)
        for k in range(10):
            a0, q = rr.u(0, 250), rr.u(0.2, 0.85)
            d.arc((x - r * q, y - r * q * 0.8, x + r * q, y + r * q * 0.8), a0, a0 + rr.u(40, 110), fill=(124, 72, 40), width=lw)
        return
    L.ell(d, x, y, r, r * 0.8, fill=c, outline=L.dark(c, 0.45), width=lw, rot=rot)
    for k in range(7):
        a0, q = rr.u(0, 290), rr.u(0.3, 0.92)
        d.arc((x - r * q, y - r * q * 0.8, x + r * q, y + r * q * 0.8), a0, a0 + rr.u(25, 70), fill=L.dark(c, 0.3), width=lw)
    L.ell(d, x - r * 0.35, y - r * 0.3, r * 0.26, r * 0.13, fill=L.light(c, 0.35), rot=rot - 20)


def _clove(d, x, y, Ln, rot, lw, c=(108, 58, 34)):
    ca, sa = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    pts = [(x - ca * Ln * t, y - sa * Ln * t) for t in [j / 6 for j in range(7)]]
    L.curve_band(d, pts, Ln * 0.2, Ln * 0.08, c, L.dark(c, 0.4), lw)
    hx, hy = x + ca * Ln * 0.04, y + sa * Ln * 0.04
    for k in range(4):
        a = rot + 90 * k + 45
        L.lens(d, hx + math.cos(math.radians(a)) * Ln * 0.08, hy + math.sin(math.radians(a)) * Ln * 0.08, Ln * 0.17, Ln * 0.08, a, L.dark(c, 0.08), L.dark(c, 0.45), lw)
    L.ell(d, hx + ca * Ln * 0.06, hy + sa * Ln * 0.06, Ln * 0.09, Ln * 0.09, fill=L.light(c, 0.15), outline=L.dark(c, 0.45), width=lw)


def m_cinnamon(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    c = (166, 102, 56)
    for k in range(3):
        o = (k - 1) * S * 0.11
        _quill(d, (cx - S * 0.42, cy + S * 0.06 + o), (cx + S * 0.26, cy - S * 0.26 + o), S * 0.055, L.dark(c, 0.05 * k), lw)
    _heap(d, cx + S * 0.12, cy + S * 0.4, S * 0.32, S * 0.18, L.rgb(g['raw']), S, L._h(g, 'heap'))


def m_mixed_spice(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    for k in range(2):
        o = k * S * 0.11
        _quill(d, (cx - S * 0.42, cy - S * 0.02 + o), (cx + S * 0.2, cy - S * 0.32 + o), S * 0.05, (166, 102, 56), lw)
    _heap(d, cx + S * 0.12, cy + S * 0.4, S * 0.32, S * 0.2, L.rgb(g['raw']), S, L._h(g, 'heap'))
    _nutmeg(d, cx - S * 0.28, cy + S * 0.28, S * 0.13, 10, lw, L._h(g, 'n'))
    _clove(d, cx + S * 0.34, cy - S * 0.02, S * 0.2, 200, lw)
    _clove(d, cx + S * 0.2, cy + S * 0.06, S * 0.2, -30, lw)


def m_nutmeg(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _heap(d, cx + S * 0.18, cy + S * 0.4, S * 0.28, S * 0.14, L.rgb(g['raw']), S, L._h(g, 'heap'), specks=40)
    _nutmeg(d, cx - S * 0.18, cy - S * 0.14, S * 0.2, 15, lw, L._h(g, 'a'))
    _nutmeg(d, cx + S * 0.2, cy - S * 0.2, S * 0.18, -25, lw, L._h(g, 'b'))
    _nutmeg(d, cx - S * 0.12, cy + S * 0.22, S * 0.18, 0, lw, L._h(g, 'c'), halved=True)


def m_cloves(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    r = L.Rng(L._h(g, 'cl'))
    for k in range(9):
        a = k * 2.4
        q = 0.12 + 0.26 * ((k * 0.37) % 1)
        _clove(d, cx + math.cos(a) * q * S, cy + math.sin(a) * q * S * 0.9, S * 0.26, r.u(0, 360), lw)


def _bell(d, x, y, r, c, lw):
    """A bell pepper."""
    pts = []
    for k in range(48):
        a = 2 * math.pi * k / 48
        px, py = math.sin(a), -math.cos(a)
        lob = 1 + 0.08 * math.cos(3 * a + math.pi) * max(0.0, py + 0.2)
        pts.append((x + px * r * lob, y + py * r * (1.12 if py > 0 else 0.95)))
    d.polygon(pts, fill=c, outline=L.dark(c, 0.4), width=lw)
    for gx in (-0.36, 0.34):
        q = [(x + gx * r * (1 - 0.9 * (t - 0.5) ** 2), y - r * 0.7 + t * r * 1.6) for t in [j / 8 for j in range(9)]]
        d.line(q, fill=L.dark(c, 0.2), width=max(2, lw * 2), joint='curve')
    L.ell(d, x - r * 0.55, y - r * 0.15, r * 0.12, r * 0.38, fill=L.light(c, 0.45))
    st = (70, 122, 50)
    d.rounded_rectangle((x - r * 0.2, y - r * 1.08, x + r * 0.2, y - r * 0.88), radius=r * 0.06, fill=st)
    d.line([(x, y - r * 1.0), (x + r * 0.08, y - r * 1.3), (x + r * 0.24, y - r * 1.42)], fill=st, width=max(3, int(r / 5)))


def m_paprika(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _bell(d, cx - S * 0.16, cy - S * 0.06, S * 0.2, (206, 44, 30), lw)
    _bell(d, cx + S * 0.18, cy - S * 0.1, S * 0.17, (176, 32, 28), lw)
    _heap(d, cx + S * 0.04, cy + S * 0.42, S * 0.4, S * 0.2, L.rgb(g['raw']), S, L._h(g, 'heap'))


def m_curry(d, box, g):
    """A heap of curry powder with a chilli, cardamom pods and a curry leaf."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    red = (200, 40, 30)
    pts = [(cx - S * 0.36 + t * S * 0.6, cy - S * 0.3 + math.sin(t * 2.4) * S * 0.1) for t in [j / 12 for j in range(13)]]
    L.curve_band(d, pts, S * 0.1, S * 0.035, red, L.dark(red, 0.4), lw)
    d.line([(pts[0][0], pts[0][1]), (pts[0][0] - S * 0.06, pts[0][1] - S * 0.05)], fill=(70, 120, 50), width=max(3, int(S / 35)))
    L.lens(d, cx + S * 0.3, cy - S * 0.24, S * 0.3, S * 0.11, -40, (70, 130, 60), (40, 90, 40), lw)
    _heap(d, cx, cy + S * 0.4, S * 0.42, S * 0.42, L.rgb(g['raw']), S, L._h(g, 'heap'), specks=80)
    for (ox, oy, rot) in ((-0.34, 0.3, 30), (0.36, 0.32, -20)):
        L.lens(d, cx + ox * S, cy + oy * S, S * 0.14, S * 0.08, rot, (170, 186, 110), (110, 130, 60), lw)


def m_salt(d, box, g):
    """A heap of white salt crystals, sparkling."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    white = (246, 247, 250)
    _heap(d, cx, cy + S * 0.32, S * 0.42, S * 0.4, white, S, L._h(g, 'salt'), specks=0)
    r = L.Rng(L._h(g, 'x'))
    for k in range(46):
        a = r.u(0.1, math.pi - 0.1)
        q = math.sqrt(r.r())
        x = cx - S * 0.38 * math.cos(a) * q
        y = cy + S * 0.32 - S * 0.36 * math.sin(a) * q
        s = S * r.u(0.016, 0.03)
        d.polygon(_rot([(-s, -s), (s, -s), (s, s), (-s, s)], x, y, r.u(0, 90)), fill=(255, 255, 255), outline=(170, 182, 204), width=1)
    for (sx, sy, sz) in ((-0.3, -0.24, 0.07), (0.3, -0.14, 0.05), (0.06, -0.4, 0.06)):
        _sparkle(d, cx + sx * S, cy + sy * S, sz * S)


# ------------------------------------------------------------------------------------------------ stock, gravy, sauces

def m_chicken(d, box, g):
    """A roast chicken on a plate, and two stock cubes."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    roast = (204, 128, 56)
    _plate(d, cx, cy + S * 0.1, S * 0.46, S * 0.14, lw)
    L.ell(d, cx, cy - S * 0.04, S * 0.3, S * 0.19, fill=roast, outline=L.dark(roast, 0.4), width=lw)
    L.ell(d, cx - S * 0.08, cy - S * 0.12, S * 0.14, S * 0.06, fill=L.light(roast, 0.3), rot=-10)
    for sx in (-1, 1):
        L.ell(d, cx + sx * S * 0.22, cy + S * 0.04, S * 0.09, S * 0.13, fill=L.dark(roast, 0.08), outline=L.dark(roast, 0.4), width=lw, rot=sx * 35)
        L.ell(d, cx + sx * S * 0.31, cy - S * 0.07, S * 0.035, S * 0.028, fill=(250, 244, 230), outline=(180, 170, 150), width=lw)
    _steam(d, cx - S * 0.08, cy - S * 0.26, S)
    c = L.rgb(g['raw'])
    _cube(d, cx - S * 0.24, cy + S * 0.24, S * 0.12, c, lw)
    _cube(d, cx + S * 0.12, cy + S * 0.28, S * 0.12, c, lw)


def m_veg(d, box, g):
    """A carrot, an onion and a leek, and two stock cubes."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    leek = (120, 170, 80)
    pts = [(cx - S * 0.1 + t * S * 0.5, cy - S * 0.38 + t * S * 0.3) for t in [j / 8 for j in range(9)]]
    L.curve_band(d, pts, S * 0.12, S * 0.1, leek, L.dark(leek, 0.4), lw)
    d.line([(p[0], p[1] + S * 0.04) for p in pts[4:]], fill=(240, 240, 220), width=max(3, int(S / 25)))
    orange = (238, 128, 40)
    pts = [(cx - S * 0.4 + t * S * 0.66, cy - S * 0.14 + t * S * 0.16) for t in [j / 10 for j in range(11)]]
    L.curve_band(d, pts, S * 0.14, S * 0.05, orange, L.dark(orange, 0.35), lw)
    for k in range(2, 9, 2):
        p = pts[k]
        d.line([(p[0], p[1] - S * 0.04), (p[0] + S * 0.01, p[1] - S * 0.015)], fill=L.dark(orange, 0.25), width=lw)
    for rot in (190, 210, 230):
        L.lens(d, pts[0][0] - S * 0.07, pts[0][1] - S * 0.03, S * 0.16, S * 0.05, rot, (80, 150, 60), (40, 100, 40), lw)
    onion = (214, 160, 80)
    ox, oy = cx + S * 0.2, cy + S * 0.06
    L.ell(d, ox, oy, S * 0.16, S * 0.15, fill=onion, outline=L.dark(onion, 0.4), width=lw)
    for k in (-0.08, 0.0, 0.08):
        d.arc((ox - S * 0.12 + k * S, oy - S * 0.14, ox + S * 0.12 + k * S, oy + S * 0.14), 250, 290, fill=L.dark(onion, 0.25), width=lw)
    d.polygon([(ox - S * 0.03, oy - S * 0.14), (ox + S * 0.03, oy - S * 0.14), (ox + S * 0.01, oy - S * 0.22), (ox - S * 0.01, oy - S * 0.22)], fill=L.dark(onion, 0.2))
    c = L.rgb(g['raw'])
    _cube(d, cx - S * 0.24, cy + S * 0.24, S * 0.12, c, lw)
    _cube(d, cx + S * 0.02, cy + S * 0.3, S * 0.11, c, lw)


def m_gravy(d, box, g):
    """A white gravy boat full of gravy, steaming."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    white, brown = (248, 246, 240), (112, 60, 30)
    _plate(d, cx, cy + S * 0.3, S * 0.44, S * 0.09, lw)
    L.ell(d, cx, cy + S * 0.24, S * 0.14, S * 0.04, fill=L.dark(white, 0.08), outline=(160, 160, 170), width=lw)
    body = [(cx - S * 0.44, cy - S * 0.14)]
    for k in range(13):
        t = k / 12
        body.append((cx - S * 0.3 + t * S * 0.6, cy - S * 0.04 + math.sin(t * math.pi) * S * 0.28))
    body.append((cx + S * 0.32, cy - S * 0.06))
    d.polygon(body, fill=white, outline=(160, 160, 170), width=lw)
    d.arc((cx + S * 0.2, cy - S * 0.08, cx + S * 0.44, cy + S * 0.14), 270, 360, fill=(160, 160, 170), width=max(3, int(S / 30)))
    d.arc((cx + S * 0.2, cy - S * 0.08, cx + S * 0.44, cy + S * 0.14), 0, 90, fill=(160, 160, 170), width=max(3, int(S / 30)))
    L.ell(d, cx - S * 0.02, cy - S * 0.06, S * 0.32, S * 0.075, fill=white, outline=(160, 160, 170), width=lw)
    L.ell(d, cx - S * 0.02, cy - S * 0.055, S * 0.28, S * 0.055, fill=brown)
    d.polygon([(cx - S * 0.3, cy - S * 0.07), (cx - S * 0.42, cy - S * 0.13), (cx - S * 0.3, cy - S * 0.04)], fill=brown)
    L.ell(d, cx - S * 0.1, cy - S * 0.07, S * 0.1, S * 0.015, fill=L.light(brown, 0.3))
    _steam(d, cx - S * 0.06, cy - S * 0.14, S)


def m_bread_sauce(d, box, g):
    """A bowl of creamy bread sauce with a bay leaf and cloves."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    bowl, sauce = (250, 250, 252), (244, 236, 214)
    pts = [(cx - S * 0.42, cy - S * 0.04)]
    for k in range(13):
        a = math.pi * k / 12
        pts.append((cx - S * 0.42 * math.cos(a), cy - S * 0.04 + S * 0.34 * math.sin(a) ** 0.9))
    d.polygon(pts, fill=bowl, outline=(150, 156, 170), width=lw)
    d.line([(cx - S * 0.36, cy + S * 0.06), (cx + S * 0.36, cy + S * 0.06)], fill=(60, 100, 170), width=max(2, int(S / 40)))
    L.ell(d, cx, cy - S * 0.04, S * 0.42, S * 0.12, fill=bowl, outline=(150, 156, 170), width=lw)
    L.ell(d, cx, cy - S * 0.035, S * 0.37, S * 0.095, fill=sauce)
    r = L.Rng(L._h(g, 'bs'))
    for k in range(30):
        a, q = r.u(0, 2 * math.pi), math.sqrt(r.r())
        L.ell(d, cx + math.cos(a) * q * S * 0.34, cy - S * 0.035 + math.sin(a) * q * S * 0.08, S * 0.006, S * 0.006, fill=(150, 120, 90), n=6)
    L.lens(d, cx + S * 0.08, cy - S * 0.08, S * 0.3, S * 0.1, -15, (106, 128, 70), (60, 80, 40), lw)
    _clove(d, cx - S * 0.16, cy - S * 0.05, S * 0.14, 200, lw)
    _clove(d, cx - S * 0.02, cy - S * 0.0, S * 0.14, -20, lw)
    _steam(d, cx - S * 0.1, cy - S * 0.14, S)


# ------------------------------------------------------------------------------------------------ oils, vinegar, tomatoes, jars

def m_olives(d, box, g):
    """An olive branch with green and black olives, and a drop of oil."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    branch, leaf = (110, 84, 60), (122, 146, 90)
    pts = [(cx - S * 0.44 + t * S * 0.84, cy - S * 0.26 + math.sin(t * 2.6) * S * 0.08) for t in [j / 14 for j in range(15)]]
    d.line(pts, fill=branch, width=max(2, int(S / 45)), joint='curve')
    for k in range(7):
        px, py = pts[1 + k * 2]
        up = -1 if k % 2 else 1
        L.lens(d, px + S * 0.06, py + up * S * 0.06, S * 0.26, S * 0.065, up * 40, leaf if k % 3 else L.light(leaf, 0.2), L.dark(leaf, 0.4), lw)
    for (ox, oy, c) in ((-0.2, -0.08, (146, 160, 54)), (0.0, -0.05, (130, 150, 46)), (0.18, -0.12, (70, 50, 64))):
        L.ell(d, cx + ox * S, cy + oy * S, S * 0.075, S * 0.095, fill=c, outline=L.dark(c, 0.45), width=lw, rot=10)
        L.ell(d, cx + ox * S - S * 0.025, cy + oy * S - S * 0.035, S * 0.02, S * 0.03, fill=L.light(c, 0.5))
    _drop(d, cx + S * 0.0, cy + S * 0.28, S * 0.12, (214, 190, 60), lw)


def m_sunflower(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    fx, fy, R = cx - S * 0.08, cy - S * 0.08, S * 0.17
    d.line([(fx, fy + R), (fx + S * 0.04, cy + S * 0.48)], fill=(80, 130, 50), width=max(3, int(S / 30)))
    L.lens(d, fx + S * 0.12, cy + S * 0.3, S * 0.26, S * 0.12, -30, (90, 150, 60), (50, 100, 40), lw)
    yellow = (246, 196, 40)
    for k in range(18):
        a = k * 20
        L.lens(d, fx + math.cos(math.radians(a)) * R * 1.25, fy + math.sin(math.radians(a)) * R * 1.25, R * 0.95, R * 0.34, a, yellow, L.dark(yellow, 0.3), lw)
    L.ell(d, fx, fy, R * 0.78, R * 0.78, fill=(110, 70, 30), outline=L.dark((110, 70, 30), 0.4), width=lw)
    for i in range(70):
        q = R * 0.72 * math.sqrt((i + 0.5) / 70)
        a = i * 2.39996
        L.ell(d, fx + math.cos(a) * q, fy + math.sin(a) * q, S * 0.009, S * 0.009, fill=(70, 44, 20) if i % 2 else (150, 100, 40), n=6)
    _drop(d, cx + S * 0.3, cy + S * 0.24, S * 0.1, (242, 214, 92), lw)


def _chips(d, x, y, S, n, seed, lw, spread=0.3, length=0.3):
    r = L.Rng(seed)
    gold = (242, 198, 96)
    for k in range(n):
        px, py = x + r.u(-spread, spread) * S, y + r.u(-spread * 0.4, spread * 0.4) * S
        ln, wd = length * S * r.u(0.8, 1.1), S * 0.055
        rot = r.u(-75, -15) if k % 2 else r.u(15, 75)
        pts = _rot([(-ln / 2, -wd / 2), (ln / 2, -wd / 2), (ln / 2, wd / 2), (-ln / 2, wd / 2)], px, py, rot)
        c = L.mix(gold, (226, 160, 70), r.r() * 0.6)
        d.polygon(pts, fill=c, outline=L.dark(c, 0.4), width=lw)
        d.line(_rot([(-ln * 0.4, -wd * 0.2), (ln * 0.4, -wd * 0.2)], px, py, rot), fill=L.light(c, 0.35), width=lw)


def m_chips(d, box, g):
    """A heap of golden oven chips on a baking tray."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    tray = (90, 92, 98)
    d.rounded_rectangle((cx - S * 0.46, cy + S * 0.1, cx + S * 0.46, cy + S * 0.34), radius=S * 0.04, fill=tray, outline=L.dark(tray, 0.4), width=lw)
    _chips(d, cx, cy + S * 0.12, S, 9, L._h(g, 'a'), lw, spread=0.3)
    _chips(d, cx, cy - S * 0.04, S, 8, L._h(g, 'b'), lw, spread=0.22)
    _chips(d, cx, cy - S * 0.16, S, 5, L._h(g, 'c'), lw, spread=0.14)


def m_fish_chips(d, box, g):
    """Fish and chips (malt vinegar is for chips)."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _plate(d, cx, cy + S * 0.12, S * 0.48, S * 0.24, lw)
    _chips(d, cx + S * 0.16, cy + S * 0.16, S, 9, L._h(g, 'a'), lw, spread=0.16, length=0.24)
    batter = (226, 160, 70)
    pts = []
    for k in range(36):
        a = 2 * math.pi * k / 36
        q = 1 + 0.07 * math.sin(a * 7)
        pts.append((math.cos(a) * S * 0.3 * q * (1 - 0.25 * max(0, math.cos(a))), math.sin(a) * S * 0.12 * q))
    d.polygon(_rot(pts, cx - S * 0.12, cy + S * 0.02, -20), fill=batter, outline=L.dark(batter, 0.4), width=lw)
    L.ell(d, cx - S * 0.18, cy - S * 0.02, S * 0.12, S * 0.03, fill=L.light(batter, 0.35), rot=-20)
    lemon = (246, 220, 70)
    d.pieslice((cx - S * 0.42, cy + S * 0.14, cx - S * 0.22, cy + S * 0.34), 180, 360, fill=lemon, outline=L.dark(lemon, 0.35), width=lw)


def _tomato(d, x, y, r, lw):
    red = (214, 50, 38)
    L.ell(d, x, y, r * 1.08, r, fill=red, outline=L.dark(red, 0.4), width=lw)
    d.arc((x - r * 0.7, y - r * 0.9, x + r * 0.1, y + r * 0.9), 120, 240, fill=L.dark(red, 0.15), width=lw)
    L.ell(d, x - r * 0.45, y - r * 0.35, r * 0.22, r * 0.14, fill=L.light(red, 0.5), rot=-30)
    for k in range(5):
        a = -90 + k * 72
        L.lens(d, x + math.cos(math.radians(a)) * r * 0.2, y - r * 0.82 + math.sin(math.radians(a)) * r * 0.12, r * 0.45, r * 0.13, a, (70, 130, 50), (40, 90, 30), lw)
    d.line([(x, y - r * 0.85), (x + r * 0.05, y - r * 1.1)], fill=(70, 130, 50), width=max(2, int(r / 8)))


def m_tomatoes(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _tomato(d, cx - S * 0.16, cy + S * 0.04, S * 0.24, lw)
    _tomato(d, cx + S * 0.2, cy + S * 0.14, S * 0.2, lw)


def m_chopped_tomatoes(d, box, g):
    """A whole tomato and chopped pieces with their seeds."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _tomato(d, cx - S * 0.12, cy - S * 0.08, S * 0.26, lw)
    r = L.Rng(L._h(g, 'ch'))
    red = (206, 46, 36)
    for k in range(6):
        px, py = cx + r.u(-0.36, 0.36) * S, cy + r.u(0.22, 0.38) * S
        s = S * r.u(0.07, 0.1)
        pts = _rot([(-s, -s * 0.8), (s, -s), (s * 0.9, s * 0.8), (-s * 0.8, s)], px, py, r.u(0, 90))
        d.polygon(pts, fill=red, outline=L.dark(red, 0.4), width=lw)
        L.ell(d, px, py, s * 0.5, s * 0.4, fill=(236, 120, 80))
        for j in range(3):
            L.ell(d, px + r.u(-0.4, 0.4) * s, py + r.u(-0.3, 0.3) * s, s * 0.1, s * 0.07, fill=(236, 220, 120), n=8)


def _peanut(d, x, y, Ln, rot, lw):
    shell = (214, 176, 118)
    ca, sa = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for t in (-0.22, 0.22):
        L.ell(d, x + ca * Ln * t, y + sa * Ln * t, Ln * 0.3, Ln * 0.22, fill=shell, outline=L.dark(shell, 0.4), width=lw, rot=rot)
    L.ell(d, x, y, Ln * 0.1, Ln * 0.16, fill=shell, rot=rot)
    for t in (-0.35, -0.15, 0.1, 0.3):
        for q in (-0.1, 0.06):
            L.ell(d, x + ca * Ln * t - sa * Ln * q, y + sa * Ln * t + ca * Ln * q, Ln * 0.025, Ln * 0.025, fill=L.dark(shell, 0.2), n=6)


def m_peanuts(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    pb = L.rgb(g['raw'])
    # a swirl of smooth peanut butter: three soft coils
    for k, (oy, rw) in enumerate(((0.02, 0.34), (-0.1, 0.25), (-0.2, 0.15))):
        L.ell(d, cx - S * 0.08, cy + oy * S, S * rw, S * rw * 0.42, fill=L.light(pb, 0.04 * k), outline=L.dark(pb, 0.35), width=lw)
        L.ell(d, cx - S * 0.08 - S * rw * 0.35, cy + oy * S - S * rw * 0.14, S * rw * 0.35, S * rw * 0.1, fill=L.light(pb, 0.35))
    d.polygon([(cx - S * 0.1, cy - S * 0.26), (cx - S * 0.06, cy - S * 0.34), (cx - S * 0.02, cy - S * 0.25)], fill=pb, outline=L.dark(pb, 0.35))
    _peanut(d, cx - S * 0.2, cy + S * 0.3, S * 0.36, -12, lw)
    _peanut(d, cx + S * 0.26, cy + S * 0.18, S * 0.34, 55, lw)
    for (ox, oy) in ((0.14, 0.38), (0.36, -0.2), (-0.38, -0.1)):
        L.ell(d, cx + ox * S, cy + oy * S, S * 0.07, S * 0.05, fill=(196, 120, 80), outline=(130, 70, 40), width=lw)
        L.ell(d, cx + ox * S - S * 0.018, cy + oy * S - S * 0.012, S * 0.024, S * 0.014, fill=(236, 200, 150))


def _strawberry(d, x, y, r, lw, seed):
    red = (210, 36, 46)
    pts = []
    for k in range(40):
        a = 2 * math.pi * k / 40
        px, py = math.sin(a), -math.cos(a)
        if py > 0:
            px *= 1 - 0.5 * py ** 1.4
            py *= 1.3
        else:
            py *= 0.72
        pts.append((x + px * r, y + py * r))
    d.polygon(pts, fill=red, outline=L.dark(red, 0.4), width=lw)
    L.ell(d, x - r * 0.4, y - r * 0.1, r * 0.16, r * 0.3, fill=L.light(red, 0.4))
    rr = L.Rng(seed)
    for k in range(16):
        u, v = rr.u(-0.6, 0.6), rr.u(-0.4, 0.95)
        if abs(u) > 0.75 * (1 - 0.5 * max(0, v) ** 1.4):
            continue
        L.ell(d, x + u * r, y + v * r, r * 0.05, r * 0.07, fill=(248, 222, 120), n=8)
    for a in (160, 200, 250, 290, 340, 20):
        L.lens(d, x + math.cos(math.radians(a)) * r * 0.28, y - r * 0.62 + math.sin(math.radians(a)) * r * 0.14, r * 0.5, r * 0.16, a, (70, 140, 50), (40, 90, 30), lw)
    d.line([(x, y - r * 0.66), (x + r * 0.1, y - r * 0.95)], fill=(70, 140, 50), width=max(2, int(r / 7)))


def m_strawberries(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _strawberry(d, cx - S * 0.18, cy - S * 0.08, S * 0.22, lw, L._h(g, 'a'))
    _strawberry(d, cx + S * 0.2, cy - S * 0.02, S * 0.2, lw, L._h(g, 'b'))
    _strawberry(d, cx + S * 0.0, cy + S * 0.22, S * 0.17, lw, L._h(g, 'c'))


def m_dried_fruit(d, box, g):
    """A heap of raisins, sultanas, currants and candied peel."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _heap(d, cx, cy + S * 0.32, S * 0.44, S * 0.4, (92, 50, 30), S, L._h(g, 'h'), specks=0)
    r = L.Rng(L._h(g, 'f'))
    cols = [(84, 40, 30), (110, 56, 36), (200, 140, 60), (60, 30, 26), (184, 120, 50)]
    for k in range(55):
        a = r.u(0.1, math.pi - 0.1)
        q = math.sqrt(r.r())
        x = cx - S * 0.4 * math.cos(a) * q
        y = cy + S * 0.32 - S * 0.36 * math.sin(a) * q
        if k % 9 == 0:            # candied peel
            s = S * 0.03
            c = (232, 140, 40) if k % 2 else (130, 170, 70)
            d.polygon(_rot([(-s, -s), (s, -s), (s, s), (-s, s)], x, y, r.u(0, 90)), fill=c, outline=L.dark(c, 0.35), width=1)
            continue
        c = cols[k % len(cols)]
        rot = r.u(0, 180)
        L.ell(d, x, y, S * 0.04, S * 0.028, fill=c, outline=L.dark(c, 0.4), width=1, rot=rot, n=14)
        L.ell(d, x - S * 0.012, y - S * 0.008, S * 0.012, S * 0.006, fill=L.light(c, 0.4), rot=rot, n=8)


# ------------------------------------------------------------------------------------------------ frozen and Christmas

def m_peas(d, box, g):
    """An open pea pod and loose peas, frosted."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    green = (104, 176, 70)
    pts = [(cx - S * 0.44 + t * S * 0.86, cy - S * 0.06 - math.sin(t * math.pi) * S * 0.14) for t in [j / 14 for j in range(15)]]
    L.curve_band(d, pts, S * 0.22, S * 0.12, L.dark(green, 0.12), L.dark(green, 0.4), lw)
    L.curve_band(d, pts[1:-1], S * 0.15, S * 0.08, L.light(green, 0.35), None, 1)
    for k in range(6):
        p = pts[2 + k * 2]
        L.ell(d, p[0], p[1], S * 0.062, S * 0.06, fill=green, outline=L.dark(green, 0.4), width=lw)
        L.ell(d, p[0] - S * 0.02, p[1] - S * 0.02, S * 0.018, S * 0.014, fill=L.light(green, 0.55))
    r = L.Rng(L._h(g, 'p'))
    for k in range(9):
        x, y = cx + r.u(-0.38, 0.38) * S, cy + r.u(0.16, 0.38) * S
        L.ell(d, x, y, S * 0.055, S * 0.053, fill=green, outline=L.dark(green, 0.4), width=lw)
        L.ell(d, x - S * 0.018, y - S * 0.018, S * 0.016, S * 0.012, fill=L.light(green, 0.55))
    for (sx, sy, sz) in ((-0.36, -0.36, 0.05), (0.34, -0.3, 0.04), (0.1, 0.1, 0.035)):
        _sparkle(d, cx + sx * S, cy + sy * S, sz * S, (236, 248, 255))


def _chestnut(d, x, y, r, rot, lw, peeled=False, seed=1):
    if peeled:
        c = (176, 120, 66)
        rr = L.Rng(seed)
        pts = []
        for k in range(24):
            a = 2 * math.pi * k / 24
            q = r * (1 + 0.08 * math.sin(a * 3 + rr.u(0, 6)) + rr.u(-0.04, 0.04))
            pts.append((math.cos(a) * q, math.sin(a) * q * 0.82))
        d.polygon(_rot(pts, x, y, rot), fill=c, outline=L.dark(c, 0.4), width=lw)
        for k in range(3):
            a0 = rr.u(0, 200)
            d.arc((x - r * 0.7, y - r * 0.6, x + r * 0.7, y + r * 0.6), a0, a0 + 50, fill=L.dark(c, 0.3), width=lw)
        L.ell(d, x - r * 0.3, y - r * 0.3, r * 0.25, r * 0.12, fill=L.light(c, 0.3), rot=rot - 20)
        return
    c = (124, 70, 38)
    pts = []
    for k in range(40):
        a = 2 * math.pi * k / 40
        px, py = math.sin(a), -math.cos(a)
        if py < 0:
            px *= 1 - 0.45 * (-py) ** 1.6
            py *= 1.0
        else:
            py *= 0.72
        pts.append((px * r, py * r))
    d.polygon(_rot(pts, x, y, rot), fill=c, outline=L.dark(c, 0.45), width=lw)
    base = [(math.cos(t) * r * 0.86, r * 0.48 + math.sin(t) * r * 0.2) for t in [2 * math.pi * k / 20 for k in range(20)]]
    d.polygon(_rot(base, x, y, rot), fill=(216, 182, 134))
    d.line(_rot([(0, -r * 0.98), (r * 0.03, -r * 1.15)], x, y, rot), fill=(220, 200, 170), width=max(2, int(r / 8)))
    L.lens(d, *_rot([(-r * 0.35, -r * 0.1)], x, y, rot)[0], r * 0.5, r * 0.14, rot - 70, L.light(c, 0.4))


def m_chestnuts(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _chestnut(d, cx - S * 0.2, cy - S * 0.14, S * 0.2, -10, lw)
    _chestnut(d, cx + S * 0.18, cy - S * 0.18, S * 0.18, 15, lw)
    for k, (ox, oy) in enumerate(((-0.24, 0.22), (0.04, 0.26), (0.3, 0.2))):
        _chestnut(d, cx + ox * S, cy + oy * S, S * 0.14, k * 30, lw, peeled=True, seed=L._h(g, str(k)))


def _mince_pie(d, x, y, r, lw, seed):
    foil = (212, 216, 222)
    bot = y + r * 0.42
    L.ell(d, x, bot, r * 0.8, r * 0.2, fill=L.dark(foil, 0.12), outline=L.dark(foil, 0.4), width=lw)
    d.polygon([(x - r, y), (x + r, y), (x + r * 0.8, bot), (x - r * 0.8, bot)], fill=foil)
    for k in range(13):
        f = -1 + 2 * k / 12
        d.line([(x + f * r, y + r * 0.04), (x + f * r * 0.8, bot + r * 0.2 * math.sqrt(max(0.0, 1 - f * f)))], fill=L.dark(foil, 0.28), width=lw)
    pastry = (224, 168, 92)
    L.ell(d, x, y, r * 1.04, r * 0.32, fill=pastry, outline=L.dark(pastry, 0.4), width=lw)
    for k in range(20):
        a = 2 * math.pi * k / 20
        L.ell(d, x + math.cos(a) * r * 0.93, y + math.sin(a) * r * 0.27, r * 0.07, r * 0.035, fill=L.light(pastry, 0.15), n=8)
    L.ell(d, x, y - r * 0.04, r * 0.78, r * 0.22, fill=L.light(pastry, 0.1))
    star = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        q = r * (0.42 if k % 2 == 0 else 0.18)
        star.append((x + math.cos(a) * q, y - r * 0.05 + math.sin(a) * q * 0.34))
    d.polygon(star, fill=L.light(pastry, 0.28), outline=L.dark(pastry, 0.35), width=lw)
    rr = L.Rng(seed)
    for k in range(26):
        a, q = rr.u(0, 2 * math.pi), math.sqrt(rr.r())
        L.ell(d, x + math.cos(a) * q * r * 0.8, y - r * 0.04 + math.sin(a) * q * r * 0.22, r * 0.022, r * 0.018, fill=(255, 255, 255), n=6)


def m_mince_pies(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _mince_pie(d, cx - S * 0.2, cy - S * 0.14, S * 0.2, lw, L._h(g, 'a'))
    _mince_pie(d, cx + S * 0.22, cy - S * 0.12, S * 0.2, lw, L._h(g, 'b'))
    _mince_pie(d, cx + S * 0.0, cy + S * 0.14, S * 0.22, lw, L._h(g, 'c'))
    _holly(d, cx - S * 0.34, cy + S * 0.3, S * 0.22, -30, lw)
    _berries(d, cx - S * 0.24, cy + S * 0.34, S * 0.03, lw)


def m_xmas_pudding(d, box, g):
    """A Christmas pudding with brandy butter running down it and a sprig of holly."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _plate(d, cx, cy + S * 0.28, S * 0.46, S * 0.12, lw)
    pud = (78, 40, 26)
    base = cy + S * 0.26
    pts = [(cx - S * 0.36, base)]
    for k in range(25):
        a = math.pi * k / 24
        pts.append((cx - S * 0.37 * math.cos(a), base - S * 0.5 * math.sin(a) ** 0.75))
    pts.append((cx + S * 0.36, base))
    d.polygon(pts, fill=pud, outline=L.dark(pud, 0.45), width=lw)
    r = L.Rng(L._h(g, 'pud'))
    for k in range(40):
        a, q = r.u(0.15, math.pi - 0.15), math.sqrt(r.r())
        c = (40, 20, 14) if k % 3 else (150, 70, 40)
        L.ell(d, cx - S * 0.33 * math.cos(a) * q, base - S * 0.44 * math.sin(a) * q, S * 0.015, S * 0.012, fill=c, n=8)
    cream = (252, 244, 222)
    top = [(cx - S * 0.25, cy - S * 0.12)]
    for k in range(13):
        a = math.pi * k / 12
        top.append((cx - S * 0.25 * math.cos(a), cy - S * 0.12 - S * 0.12 * math.sin(a) ** 0.7))
    for k in range(9):
        t = 1 - k / 8
        xx = cx - S * 0.25 + 0.5 * S * t
        top.append((xx, cy - S * 0.1 + (S * 0.07 if k % 2 else 0.0)))
    d.polygon(top, fill=cream, outline=L.dark(cream, 0.2), width=lw)
    L.ell(d, cx - S * 0.08, cy - S * 0.2, S * 0.08, S * 0.025, fill=(255, 255, 255))
    _holly(d, cx - S * 0.07, cy - S * 0.27, S * 0.24, -25, lw)
    _holly(d, cx + S * 0.1, cy - S * 0.28, S * 0.22, 20, lw)
    _berries(d, cx + S * 0.01, cy - S * 0.3, S * 0.035, lw)


def _roastie(d, x, y, r, rot, seed, lw):
    rr = L.Rng(seed)
    pts = []
    for k in range(9):
        a = 2 * math.pi * k / 9 + rr.u(-0.2, 0.2)
        q = r * rr.u(0.78, 1.1)
        pts.append((math.cos(a) * q, math.sin(a) * q * 0.8))
    pts = _rot(pts, x, y, rot)
    gold = (226, 164, 66)
    d.polygon(pts, fill=gold, outline=L.dark(gold, 0.45), width=lw)
    inner = [(x + (px - x) * 0.55 - r * 0.12, y + (py - y) * 0.55 - r * 0.14) for px, py in pts]
    d.polygon(inner, fill=L.light(gold, 0.32))
    for k in range(5):
        a, q = rr.u(0, 2 * math.pi), rr.u(0.4, 0.85)
        L.ell(d, x + math.cos(a) * q * r, y + math.sin(a) * q * r * 0.7, r * 0.07, r * 0.05, fill=L.dark(gold, 0.35), n=8)


def m_roast_potatoes(d, box, g, drop=False):
    """Crisp roast potatoes in a roasting tin, with rosemary."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    tin = (80, 82, 90)
    d.rounded_rectangle((cx - S * 0.46, cy - S * 0.2, cx + S * 0.46, cy + S * 0.34), radius=S * 0.06, fill=tin, outline=L.dark(tin, 0.4), width=lw)
    d.rounded_rectangle((cx - S * 0.41, cy - S * 0.15, cx + S * 0.41, cy + S * 0.29), radius=S * 0.04, fill=L.dark(tin, 0.25))
    spots = ((-0.26, -0.02), (0.0, -0.04), (0.26, -0.02), (-0.14, 0.17), (0.13, 0.16), (0.32, 0.18), (-0.33, 0.18))
    for k, (ox, oy) in enumerate(spots):
        _roastie(d, cx + ox * S, cy + oy * S, S * 0.12, k * 40, L._h(g, str(k)), lw)
    d.line([(cx - S * 0.3, cy - S * 0.3), (cx + S * 0.1, cy - S * 0.22)], fill=(90, 110, 60), width=max(2, int(S / 60)))
    for k in range(8):
        t = k / 7
        px, py = cx - S * 0.3 + t * S * 0.4, cy - S * 0.3 + t * S * 0.08
        for sd in (-1, 1):
            d.line([(px, py), (px + S * 0.03, py + sd * S * 0.05)], fill=(70, 110, 60), width=max(2, int(S / 70)))
    if drop:
        _drop(d, cx + S * 0.34, cy - S * 0.34, S * 0.09, (246, 226, 150), lw)


def m_goose_fat(d, box, g):
    m_roast_potatoes(d, box, g, drop=True)


def _yorkshire(d, x, y, r, seed, lw):
    gold = (228, 170, 80)
    rr = L.Rng(seed)
    d.polygon([(x - r * 0.88, y), (x - r * 0.55, y + r * 0.6), (x + r * 0.55, y + r * 0.6), (x + r * 0.88, y)], fill=L.dark(gold, 0.15), outline=L.dark(gold, 0.45), width=lw)
    L.ell(d, x, y + r * 0.6, r * 0.55, r * 0.14, fill=L.dark(gold, 0.15), outline=L.dark(gold, 0.45), width=lw)
    pts = []
    for k in range(40):
        a = 2 * math.pi * k / 40
        q = r * (1 + 0.09 * math.sin(a * 5 + rr.u(0, 6)) + rr.u(-0.04, 0.04))
        pts.append((x + math.cos(a) * q, y + math.sin(a) * q * 0.55))
    d.polygon(pts, fill=gold, outline=L.dark(gold, 0.45), width=lw)
    L.ell(d, x, y + r * 0.03, r * 0.6, r * 0.28, fill=(190, 130, 62), outline=L.dark(gold, 0.4), width=lw)
    L.ell(d, x, y + r * 0.1, r * 0.34, r * 0.14, fill=(240, 212, 150))
    for k in range(7):
        a = rr.u(0, 2 * math.pi)
        L.ell(d, x + math.cos(a) * r * 0.85, y + math.sin(a) * r * 0.47, r * 0.07, r * 0.05, fill=L.dark(gold, 0.35), n=8)


def m_yorkshire(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _plate(d, cx, cy + S * 0.24, S * 0.48, S * 0.16, lw)
    _yorkshire(d, cx - S * 0.2, cy - S * 0.08, S * 0.2, L._h(g, 'a'), lw)
    _yorkshire(d, cx + S * 0.22, cy - S * 0.1, S * 0.19, L._h(g, 'b'), lw)
    _yorkshire(d, cx + S * 0.0, cy + S * 0.14, S * 0.22, L._h(g, 'c'), lw)


def m_fish_fingers(d, box, g):
    """Golden breaded fish fingers on a plate, one cut to show the white fish, with peas and lemon."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _plate(d, cx, cy + S * 0.04, S * 0.48, S * 0.34, lw)
    crumb = (236, 142, 52)
    r = L.Rng(L._h(g, 'ff'))
    for k in range(4):
        px, py = cx - S * 0.06 + k * S * 0.02, cy - S * 0.16 + k * S * 0.1
        ln, wd = S * 0.5, S * 0.1
        pts = _rot([(-ln / 2, -wd / 2), (ln / 2, -wd / 2), (ln / 2, wd / 2), (-ln / 2, wd / 2)], px, py, -8)
        d.polygon(pts, fill=crumb, outline=L.dark(crumb, 0.4), width=lw)
        d.line(_rot([(-ln * 0.45, -wd * 0.25), (ln * 0.45, -wd * 0.25)], px, py, -8), fill=L.light(crumb, 0.35), width=max(2, int(S / 60)))
        for j in range(10):
            q = _rot([(r.u(-0.45, 0.45) * ln, r.u(-0.35, 0.35) * wd)], px, py, -8)[0]
            L.ell(d, q[0], q[1], S * 0.007, S * 0.007, fill=L.dark(crumb, 0.25), n=6)
        if k == 3:
            end = _rot([(ln / 2 - wd * 0.6, -wd / 2), (ln / 2, -wd / 2), (ln / 2, wd / 2), (ln / 2 - wd * 0.6, wd / 2)], px, py, -8)
            d.polygon(end, fill=(250, 246, 236), outline=L.dark(crumb, 0.4), width=lw)
    lemon = (246, 220, 70)
    d.pieslice((cx + S * 0.2, cy - S * 0.36, cx + S * 0.42, cy - S * 0.14), 90, 270, fill=lemon, outline=L.dark(lemon, 0.35), width=lw)
    for k in range(6):
        x, y = cx - S * 0.36 + (k % 3) * S * 0.07, cy + S * 0.26 + (k // 3) * S * 0.06
        L.ell(d, x, y, S * 0.035, S * 0.034, fill=(104, 176, 70), outline=(60, 110, 40), width=1)


def m_pizza(d, box, g):
    """A margherita seen from above: tomato, mozzarella, basil."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    R = S * 0.45
    crust = (226, 168, 88)
    L.ell(d, cx, cy, R, R, fill=crust, outline=L.dark(crust, 0.4), width=lw)
    r = L.Rng(L._h(g, 'pz'))
    for k in range(18):
        a = r.u(0, 2 * math.pi)
        L.ell(d, cx + math.cos(a) * R * 0.92, cy + math.sin(a) * R * 0.92, S * 0.014, S * 0.01, fill=L.dark(crust, 0.4), n=8)
    L.ell(d, cx, cy, R * 0.84, R * 0.84, fill=(200, 58, 36))
    for k in range(9):
        a, q = k * 2.4 + 0.5, R * (0.2 + 0.5 * ((k * 0.39) % 1))
        L.ell(d, cx + math.cos(a) * q, cy + math.sin(a) * q, S * 0.075, S * 0.06, fill=(252, 246, 228), outline=(230, 210, 180), width=1, rot=k * 40)
    for k in range(5):
        a, q = k * 1.3 + 1.0, R * (0.15 + 0.55 * ((k * 0.53) % 1))
        L.lens(d, cx + math.cos(a) * q, cy + math.sin(a) * q, S * 0.12, S * 0.06, k * 70, (60, 140, 60), (30, 90, 30), lw)
    for k in range(3):
        a = math.radians(30 + k * 60)
        d.line([(cx - math.cos(a) * R * 0.98, cy - math.sin(a) * R * 0.98), (cx + math.cos(a) * R * 0.98, cy + math.sin(a) * R * 0.98)], fill=L.dark(crust, 0.25), width=lw)


# ------------------------------------------------------------------------------------------------ drinks

def m_oranges(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    orange = (244, 140, 30)
    ox, oy, R = cx - S * 0.14, cy - S * 0.08, S * 0.27
    L.ell(d, ox, oy, R, R, fill=orange, outline=L.dark(orange, 0.4), width=lw)
    r = L.Rng(L._h(g, 'or'))
    for k in range(30):
        a, q = r.u(0, 2 * math.pi), math.sqrt(r.r()) * 0.9
        L.ell(d, ox + math.cos(a) * q * R, oy + math.sin(a) * q * R, S * 0.006, S * 0.006, fill=L.dark(orange, 0.15), n=6)
    L.ell(d, ox - R * 0.4, oy - R * 0.4, R * 0.25, R * 0.15, fill=L.light(orange, 0.45), rot=-40)
    L.lens(d, ox + R * 0.2, oy - R * 1.02, R * 0.6, R * 0.22, -20, (70, 140, 50), (40, 90, 30), lw)
    hx, hy, H = cx + S * 0.2, cy + S * 0.2, S * 0.22
    L.ell(d, hx, hy, H, H, fill=orange, outline=L.dark(orange, 0.4), width=lw)
    L.ell(d, hx, hy, H * 0.88, H * 0.88, fill=(252, 232, 184))
    L.ell(d, hx, hy, H * 0.8, H * 0.8, fill=(248, 168, 50))
    for k in range(10):
        a = 2 * math.pi * k / 10
        d.line([(hx, hy), (hx + math.cos(a) * H * 0.8, hy + math.sin(a) * H * 0.8)], fill=(252, 228, 170), width=max(2, int(S / 60)))
    L.ell(d, hx, hy, H * 0.08, H * 0.08, fill=(252, 232, 184))


def _apple(d, x, y, r, c, lw):
    pts = []
    for k in range(48):
        a = 2 * math.pi * k / 48
        aw = a if a <= math.pi else a - 2 * math.pi
        q = 1 - 0.14 * math.exp(-(aw / 0.45) ** 2) - 0.06 * math.exp(-((abs(aw) - math.pi) / 0.5) ** 2)
        pts.append((x + math.sin(a) * r * q * 1.08, y - math.cos(a) * r * q))
    d.polygon(pts, fill=c, outline=L.dark(c, 0.4), width=lw)
    L.ell(d, x - r * 0.45, y - r * 0.25, r * 0.16, r * 0.3, fill=L.light(c, 0.45), rot=15)
    d.line([(x, y - r * 0.8), (x + r * 0.1, y - r * 1.15)], fill=(110, 80, 50), width=max(2, int(r / 8)))
    L.lens(d, x + r * 0.35, y - r * 1.05, r * 0.55, r * 0.22, -25, (80, 150, 60), (40, 100, 30), lw)


def m_apples(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    _apple(d, cx - S * 0.16, cy + S * 0.02, S * 0.25, (200, 40, 40), lw)
    _apple(d, cx + S * 0.2, cy + S * 0.12, S * 0.22, (150, 196, 70), lw)


def m_cranberries(d, box, g):
    """A cluster of glossy cranberries with their little leaves."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    for (ox, oy, rot) in ((-0.3, -0.3, -30), (0.28, -0.34, 30), (0.36, -0.16, 10)):
        L.lens(d, cx + ox * S, cy + oy * S, S * 0.2, S * 0.09, rot, (60, 110, 60), (30, 70, 30), lw)
    r = L.Rng(L._h(g, 'cr'))
    spots = [(-0.18, -0.12), (0.04, -0.16), (0.24, -0.06), (-0.3, 0.08), (-0.08, 0.06), (0.14, 0.1), (0.34, 0.16), (-0.2, 0.28), (0.02, 0.28), (0.22, 0.32)]
    for (ox, oy) in spots:
        c = L.mix((176, 18, 36), (140, 10, 30), r.r())
        R = S * r.u(0.09, 0.11)
        X, Y = cx + ox * S, cy + oy * S
        L.ell(d, X, Y, R, R * 0.92, fill=c, outline=L.dark(c, 0.45), width=lw)
        L.ell(d, X - R * 0.35, Y - R * 0.35, R * 0.3, R * 0.2, fill=L.light(c, 0.55), rot=-30)
        L.ell(d, X + R * 0.1, Y + R * 0.6, R * 0.1, R * 0.06, fill=L.dark(c, 0.4), n=8)


def _tumbler(d, cx, cy, S, liquid, lw, fill_to=0.75):
    gt, gb = cy - S * 0.34, cy + S * 0.36
    rt, rb = S * 0.24, S * 0.2
    edge = (150, 170, 184)
    yl = gb - (gb - gt) * fill_to
    rl = rb + (rt - rb) * fill_to
    d.polygon([(cx - rb, gb), (cx - rl, yl), (cx + rl, yl), (cx + rb, gb)], fill=liquid)
    L.ell(d, cx, gb, rb, S * 0.04, fill=liquid)
    L.ell(d, cx, yl, rl, S * 0.045, fill=L.light(liquid, 0.2), outline=L.dark(liquid, 0.15), width=lw)
    d.line([(cx - rt, gt), (cx - rb, gb)], fill=edge, width=lw * 2)
    d.line([(cx + rt, gt), (cx + rb, gb)], fill=edge, width=lw * 2)
    d.arc((cx - rb, gb - S * 0.04, cx + rb, gb + S * 0.04), 0, 180, fill=edge, width=lw * 2)
    L.ell(d, cx, gt, rt, S * 0.05, outline=edge, width=lw * 2)
    d.line([(cx - rt * 0.72, gt + S * 0.07), (cx - rb * 0.72, gb - S * 0.06)], fill=(255, 255, 255), width=max(2, int(S / 30)))
    return gt, gb, rt, rb, yl, rl


def m_water(d, box, g):
    """A glass of sparkling water with bubbles and a slice of lime."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    gt, gb, rt, rb, yl, rl = _tumbler(d, cx, cy, S, (196, 226, 242), lw, 0.8)
    r = L.Rng(L._h(g, 'w'))
    for k in range(22):
        x, y = cx + r.u(-0.7, 0.7) * rb, r.u(yl + S * 0.04, gb - S * 0.04)
        R = S * r.u(0.008, 0.02)
        L.ell(d, x, y, R, R, outline=(255, 255, 255), width=max(1, int(S / 120)), n=12)
    lime = (130, 190, 60)
    d.pieslice((cx + rt * 0.3, gt - S * 0.14, cx + rt * 0.3 + S * 0.26, gt + S * 0.12), 180, 360, fill=lime, outline=L.dark(lime, 0.35), width=lw)
    d.pieslice((cx + rt * 0.3 + S * 0.025, gt - S * 0.115, cx + rt * 0.3 + S * 0.235, gt + S * 0.095), 180, 360, fill=(220, 240, 160))
    for (sx, sy) in ((-0.38, -0.3), (0.38, 0.1), (-0.34, 0.22)):
        L.ell(d, cx + sx * S, cy + sy * S, S * 0.025, S * 0.025, outline=(255, 255, 255), width=max(1, int(S / 80)))


def _lemon(d, x, y, r, rot, lw):
    c = (250, 222, 60)
    L.lens(d, x, y, r * 2.3, r * 1.75, rot, c, L.dark(c, 0.35), lw, n=24)
    L.ell(d, x, y, r * 0.95, r * 0.82, fill=c, rot=rot)
    L.ell(d, *_rot([(-r * 0.3, -r * 0.35)], x, y, rot)[0], r * 0.32, r * 0.14, fill=L.light(c, 0.5), rot=rot)


def m_lemons(d, box, g):
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    L.lens(d, cx - S * 0.02, cy - S * 0.36, S * 0.3, S * 0.11, -10, (70, 140, 50), (40, 90, 30), lw)
    _lemon(d, cx - S * 0.14, cy - S * 0.12, S * 0.2, -20, lw)
    c = (250, 222, 60)
    hx, hy, H = cx + S * 0.2, cy + S * 0.2, S * 0.2
    L.ell(d, hx, hy, H, H, fill=c, outline=L.dark(c, 0.35), width=lw)
    L.ell(d, hx, hy, H * 0.86, H * 0.86, fill=(252, 246, 200))
    L.ell(d, hx, hy, H * 0.78, H * 0.78, fill=(250, 232, 110))
    for k in range(9):
        a = 2 * math.pi * k / 9
        d.line([(hx, hy), (hx + math.cos(a) * H * 0.78, hy + math.sin(a) * H * 0.78)], fill=(252, 246, 200), width=max(2, int(S / 60)))


def m_cola(d, box, g):
    """A glass of cola with ice, bubbles and a straw."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    straw = [(cx + S * 0.04, cy + S * 0.1), (cx + S * 0.2, cy - S * 0.46)]
    d.line(straw, fill=(255, 255, 255), width=max(4, int(S / 18)))
    d.line([(cx + S * 0.1, cy - S * 0.12), (cx + S * 0.14, cy - S * 0.26)], fill=(210, 40, 40), width=max(4, int(S / 18)))
    gt, gb, rt, rb, yl, rl = _tumbler(d, cx, cy, S, (70, 34, 22), lw, 0.82)
    r = L.Rng(L._h(g, 'cola'))
    for (ox, oy, rot) in ((-0.1, 0.0, 15), (0.08, 0.05, -20), (-0.02, 0.18, 30)):
        s = S * 0.07
        d.polygon(_rot([(-s, -s), (s, -s), (s, s), (-s, s)], cx + ox * S, yl + S * 0.06 + oy * S, rot), fill=(150, 120, 110), outline=(220, 210, 206), width=lw)
    for k in range(14):
        x, y = cx + r.u(-0.7, 0.7) * rb, r.u(yl + S * 0.06, gb - S * 0.04)
        R = S * r.u(0.006, 0.014)
        L.ell(d, x, y, R, R, outline=(230, 200, 180), width=1, n=10)


def m_crisps(d, box, g):
    """A pile of golden ready-salted crisps."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    r = L.Rng(L._h(g, 'crisp'))
    spots = [(-0.22, 0.24), (0.2, 0.26), (0.0, 0.3), (-0.3, 0.02), (0.3, 0.04), (-0.08, 0.08), (0.12, -0.04), (-0.16, -0.2), (0.14, -0.24), (0.0, -0.06)]
    for k, (ox, oy) in enumerate(spots):
        x, y, R = cx + ox * S, cy + oy * S, S * r.u(0.14, 0.17)
        c = L.mix((250, 222, 132), (240, 192, 90), r.r() * 0.5)
        pts = []
        for j in range(24):
            a = 2 * math.pi * j / 24
            q = R * (1 + 0.06 * math.sin(a * 5 + k) + r.u(-0.05, 0.05))
            pts.append((math.cos(a) * q, math.sin(a) * q * 0.5))
        rot = r.u(-35, 35)
        d.polygon(_rot(pts, x, y, rot), fill=c, outline=L.dark(c, 0.3), width=lw)
        # a thin curled slice: the far edge lit, the near edge in shadow
        d.line(_rot([(-R * 0.8, -R * 0.2), (-R * 0.3, -R * 0.38), (R * 0.3, -R * 0.38), (R * 0.8, -R * 0.2)], x, y, rot), fill=L.light(c, 0.55),
               width=max(2, int(S / 60)), joint='curve')
        d.line(_rot([(-R * 0.7, R * 0.3), (0, R * 0.44), (R * 0.7, R * 0.3)], x, y, rot), fill=L.dark(c, 0.18), width=max(1, int(S / 90)), joint='curve')
        for j in range(3):
            L.ell(d, x + r.u(-0.5, 0.5) * R, y + r.u(-0.18, 0.18) * R, R * 0.05, R * 0.035, fill=L.dark(c, 0.25), n=8)


def _pop(d, x, y, r, seed):
    rr = L.Rng(seed)
    cream = (252, 244, 222)
    for k in range(5):
        L.ell(d, x + rr.u(-0.55, 0.55) * r, y + rr.u(-0.45, 0.45) * r, r * rr.u(0.42, 0.6), r * rr.u(0.38, 0.55), fill=cream, outline=(214, 192, 150), width=1)
    L.ell(d, x + rr.u(-0.2, 0.2) * r, y + r * 0.25, r * 0.18, r * 0.12, fill=(220, 168, 70), n=10)


def m_popcorn(d, box, g):
    """A red and white striped carton heaped with popcorn."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    top, bot = cy - S * 0.04, cy + S * 0.44
    tw, bw = S * 0.32, S * 0.22
    for k in range(6):
        fa, fb = k / 6, (k + 1) / 6
        q = [(cx - tw + 2 * tw * fa, top), (cx - tw + 2 * tw * fb, top), (cx - bw + 2 * bw * fb, bot), (cx - bw + 2 * bw * fa, bot)]
        d.polygon(q, fill=(210, 36, 40) if k % 2 == 0 else (250, 248, 244))
    d.polygon([(cx - tw, top), (cx + tw, top), (cx + bw, bot), (cx - bw, bot)], outline=(130, 20, 24), width=lw)
    for k in range(14):
        a = math.pi * k / 13
        x = cx - tw * 0.95 * math.cos(a)
        y = top - S * 0.02 - S * 0.2 * math.sin(a) * (0.6 + 0.4 * ((k * 0.37) % 1))
        _pop(d, x, y, S * 0.075, L._h(g, str(k)))
    for (ox, oy) in ((-0.4, 0.3), (0.4, 0.36), (0.36, -0.3)):
        _pop(d, cx + ox * S, cy + oy * S, S * 0.06, L._h(g, 'x%f' % ox))


def m_mints(d, box, g):
    """Thin dark-chocolate mints in their little paper sleeves, and a sprig of mint."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    sleeve, gold, choc = (36, 58, 42), (226, 184, 76), (52, 32, 24)
    for (ox, oy, rot) in ((-0.16, -0.06, -14), (0.12, -0.12, 10)):
        s = S * 0.2
        pts = _rot([(-s, -s), (s, -s), (s, s), (-s, s)], cx + ox * S, cy + oy * S, rot)
        d.polygon(pts, fill=sleeve, outline=gold, width=max(2, int(S / 50)))
        d.line(_rot([(-s * 0.7, -s * 0.6), (s * 0.7, -s * 0.6)], cx + ox * S, cy + oy * S, rot), fill=gold, width=max(1, int(S / 80)))
    s = S * 0.18
    X, Y = cx + S * 0.06, cy + S * 0.18
    d.polygon(_rot([(-s, -s), (s, -s), (s, s), (-s, s)], X, Y, 24), fill=choc, outline=L.dark(choc, 0.4), width=lw)
    d.polygon(_rot([(-s * 0.85, -s * 0.85), (s * 0.85, -s * 0.85), (s * 0.85, -s * 0.6), (-s * 0.85, -s * 0.6)], X, Y, 24), fill=L.light(choc, 0.18))
    s2 = S * 0.2
    d.polygon(_rot([(-s2, -s2 * 0.4), (s2, -s2 * 0.4), (s2, s2), (-s2, s2)], X - S * 0.02, Y + S * 0.08, 24), fill=sleeve, outline=gold, width=max(2, int(S / 50)))
    leaf = (70, 150, 80)
    for (ox, oy, rot) in ((-0.32, 0.26, -40), (-0.26, 0.36, 20), (-0.4, 0.38, 70)):
        L.lens(d, cx + ox * S, cy + oy * S, S * 0.2, S * 0.1, rot, leaf, L.dark(leaf, 0.4), lw)


def _cracker(d, x, y, Ln, rot, body, band, lw):
    half, r = Ln / 2, Ln * 0.1
    zig_r = [(half - (k % 2) * r * 0.25, -r * 0.95 + k * (1.9 * r / 8)) for k in range(9)]
    zig_l = [(-half + (k % 2) * r * 0.25, r * 0.95 - k * (1.9 * r / 8)) for k in range(9)]
    pts = [(-half * 0.7, -r * 0.62), (-half * 0.62, -r * 0.42), (-half * 0.55, -r), (half * 0.55, -r), (half * 0.62, -r * 0.42), (half * 0.7, -r * 0.62)] + zig_r + \
          [(half * 0.7, r * 0.62), (half * 0.62, r * 0.42), (half * 0.55, r), (-half * 0.55, r), (-half * 0.62, r * 0.42), (-half * 0.7, r * 0.62)] + zig_l
    d.polygon(_rot(pts, x, y, rot), fill=body, outline=L.dark(body, 0.45), width=lw)
    for sg in (-1, 1):
        a, b = sg * half * 0.62, sg * half * 0.55
        d.polygon(_rot([(a, -r * 0.44), (b, -r * 0.98), (b, r * 0.98), (a, r * 0.44)], x, y, rot), fill=band)
        a, b = sg * half * 0.7, sg * half * 0.76
        d.polygon(_rot([(a, -r * 0.64), (b, -r * 0.72), (b, r * 0.72), (a, r * 0.64)], x, y, rot), fill=band)
    d.polygon(_rot([(-half * 0.12, -r), (half * 0.12, -r), (half * 0.12, r), (-half * 0.12, r)], x, y, rot), fill=band)
    star = []
    for k in range(10):
        a = -math.pi / 2 + k * math.pi / 5
        q = r * (0.75 if k % 2 == 0 else 0.32)
        star.append((math.cos(a) * q, math.sin(a) * q))
    d.polygon(_rot(star, x, y, rot), fill=body, outline=L.dark(band, 0.3), width=1)
    d.line(_rot([(-half * 0.5, -r * 0.6), (-half * 0.16, -r * 0.6)], x, y, rot), fill=L.light(body, 0.35), width=max(2, int(Ln / 60)))
    d.line(_rot([(half * 0.16, -r * 0.6), (half * 0.5, -r * 0.6)], x, y, rot), fill=L.light(body, 0.35), width=max(2, int(Ln / 60)))


def m_crackers(d, box, g):
    """Two Christmas crackers crossed, red and gold and green and gold, with a sprig of holly."""
    _lab()
    x0, y0, x1, y1, w, h, S, cx, cy = L._bx(box)
    lw = _lw(S)
    Ln = min(w * 0.95, S * 1.25)
    gold = (226, 184, 76)
    _cracker(d, cx, cy - S * 0.04, Ln, 18, (40, 110, 60), gold, lw)
    _cracker(d, cx, cy + S * 0.04, Ln, -18, (200, 32, 44), gold, lw)
    _holly(d, cx - S * 0.06, cy + S * 0.34, S * 0.22, -20, lw)
    _holly(d, cx + S * 0.12, cy + S * 0.34, S * 0.2, 25, lw)
    _berries(d, cx + S * 0.03, cy + S * 0.31, S * 0.03, lw)


# ------------------------------------------------------------------------------------------------ which good gets which

MOTIFS = {
    'cornflour': m_corn, 'sweetcorn': m_corn, 'yeast': m_loaf, 'baking_powder': m_cake, 'vanilla': m_vanilla, 'golden_syrup': m_syrup,
    'brown_sugar': m_sugar, 'glace_cherries': m_cherries, 'ground_almonds': m_ground_almonds, 'marzipan': m_marzipan,
    'ready_icing': m_iced_cake, 'suet': m_suet, 'mixed_dried_fruit': m_dried_fruit,
    'mixed_spice': m_mixed_spice, 'cinnamon': m_cinnamon, 'nutmeg': m_nutmeg, 'cloves': m_cloves, 'paprika': m_paprika,
    'curry_powder': m_curry, 'salt': m_salt,
    'chicken_stock': m_chicken, 'veg_stock': m_veg, 'gravy_granules': m_gravy, 'bread_sauce': m_bread_sauce,
    'olive_oil': m_olives, 'vegetable_oil': m_sunflower, 'malt_vinegar': m_fish_chips,
    'tomato_puree': m_tomatoes, 'ketchup': m_tomatoes, 'chopped_tomatoes': m_chopped_tomatoes,
    'peanut_butter': m_peanuts, 'strawberry_jam': m_strawberries, 'cranberry_sauce': m_cranberries,
    'peas_fresh': m_peas, 'chestnuts': m_chestnuts, 'mince_pies': m_mince_pies, 'christmas_pudding': m_xmas_pudding,
    'oven_chips': m_chips, 'roast_potatoes_frozen': m_roast_potatoes, 'goose_fat': m_goose_fat, 'yorkshire_puddings': m_yorkshire,
    'fish_fingers': m_fish_fingers, 'frozen_pizza': m_pizza,
    'orange_juice': m_oranges, 'apple_juice': m_apples, 'cranberry_juice': m_cranberries, 'sparkling_water': m_water,
    'lemonade': m_lemons, 'cola': m_cola,
    'crisps': m_crisps, 'popcorn': m_popcorn, 'dinner_mints': m_mints, 'crackers': m_crackers,
}
