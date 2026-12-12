# -*- coding: utf-8 -*-
"""Label pictures and shapes for the Brazil and Russia shelves (and their dairy and frozen goods), used by labels.py.

MOTIFS = {id: draw(d, box, g)}: the drawn picture of what is inside, in place of labels.py's generic one (a cake slice
for honey, wheat ears for cornmeal...). SHAPES = {id: {...}}: windows in the clear-fronted bags and the proportions of
the tall jars, merged over labels.SHAPE (so packkit builds the same window and size the picture leaves room for).

Nothing here imports PIL or labels at the top: packkit imports labels (and so this file) inside Blender, where there is
no PIL. The drawing helpers come from labels when a picture is drawn.
"""
import math

# ------------------------------------------------------------------------------------------------ shapes

SHAPES = {
    # clear-fronted bags: the beans, grains and flour show through the film
    'black_beans': dict(window=(0.12, 0.08, 0.88, 0.5)),
    'carioca_beans': dict(window=(0.12, 0.08, 0.88, 0.5)),
    'buckwheat': dict(window=(0.12, 0.08, 0.88, 0.5)),
    'cassava_flour': dict(window=(0.14, 0.08, 0.86, 0.44)),
    'semolina': dict(window=(0.14, 0.08, 0.86, 0.44)),
    'chocolate_sprinkles': dict(window=(0.2, 0.1, 0.8, 0.42)),
    # clear bags with a printed band across the top
    'sushki': dict(window=(0.08, 0.06, 0.92, 0.6)),
    'pryaniki': dict(window=(0.08, 0.06, 0.92, 0.6)),
    # frozen bags with a small window low on the front
    'pelmeni': dict(window=(0.22, 0.08, 0.78, 0.3)),
    'pao_de_queijo': dict(window=(0.22, 0.08, 0.78, 0.3)),
    # tall jars
    'hearts_of_palm': dict(props=(0.5, 0.5, 1.0)),
    'pickled_cucumbers': dict(props=(0.56, 0.56, 1.0)),
}


# ------------------------------------------------------------------------------------------------ helpers

def _L():
    import labels
    return labels


def _bx(box):
    x0, y0, x1, y1 = box
    return min(x1 - x0, y1 - y0), (x0 + x1) / 2, (y0 + y1) / 2


def _lw(S, k=80):
    return max(2, int(S / k))


def _bez(p0, p1, p2, n=12):
    out = []
    for k in range(n + 1):
        t = k / n
        a, b, c = (1 - t) ** 2, 2 * (1 - t) * t, t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def _rot_rect(d, cx, cy, L, W, rot, fill, outline=None, width=1):
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    pts = []
    for (u, v) in ((-L / 2, -W / 2), (L / 2, -W / 2), (L / 2, W / 2), (-L / 2, W / 2)):
        pts.append((cx + u * c - v * s, cy + u * s + v * c))
    d.polygon(pts, fill=fill, outline=outline, width=width)
    return pts


def _heap(d, cx, cy, rw, hh, col, seed, dots=60, dot=None):
    """A mound of something poured out (flour, powder, meal), its base at cy."""
    Lb = _L()
    pts = [(cx - rw, cy)]
    for k in range(25):
        a = math.pi * k / 24
        pts.append((cx - rw * math.cos(a), cy - hh * math.sin(a) ** 0.85))
    d.polygon(pts, fill=col, outline=Lb.dark(col, 0.3), width=max(2, int(rw / 40)))
    r = Lb.Rng(seed)
    q = dot or rw * 0.025
    for k in range(dots):
        a = r.u(0.15, math.pi - 0.15)
        rr = math.sqrt(r.r())
        x = cx - rw * 0.9 * math.cos(a) * rr
        y = cy - hh * 0.88 * math.sin(a) * rr
        Lb.ell(d, x, y, q, q * 0.7, fill=Lb.dark(col, 0.16) if k % 2 else Lb.light(col, 0.35), n=8)


def _root(d, x, y, L, W, rot, colour, flesh, bend=0.06, marks=5):
    """A tapering root (cassava, horseradish) from its cut end at (x, y), turned rot degrees."""
    Lb = _L()
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    pts = []
    for k in range(13):
        t = k / 12
        u, v = t * L, bend * L * math.sin(math.pi * t)
        pts.append((x + u * c - v * s, y + u * s + v * c))
    Lb.curve_band(d, pts, W, W * 0.12, colour, Lb.dark(colour, 0.4), max(2, int(W / 18)))
    for k in range(1, marks + 1):                 # the bark's rings
        t = k / (marks + 1)
        px, py = pts[int(t * 12)]
        ww = W * (1 - 0.75 * t) * 0.36
        d.line([(px - s * ww, py + c * ww), (px + s * ww * 0.4, py - c * ww * 0.4)], fill=Lb.dark(colour, 0.3), width=max(1, int(W / 22)))
    Lb.ell(d, x, y, W * 0.15, W * 0.33, fill=flesh, outline=Lb.dark(colour, 0.35), width=max(2, int(W / 20)), rot=rot)
    Lb.ell(d, x, y, W * 0.05, W * 0.1, fill=Lb.dark(flesh, 0.12), rot=rot)


def _drop(d, x, y, R, col):
    """A drop of oil: round below, pointed above, with a shine."""
    Lb = _L()
    pts = []
    for k in range(25):
        a = math.pi * 2 * k / 24
        px, py = math.sin(a), -math.cos(a)
        if py < -0.2:                              # the upper half narrows to a point
            f = (py + 1) / 0.8
            px *= f ** 1.3
            py = -0.2 - (1 - f) * 1.4
        pts.append((x + px * R, y + py * R))
    d.polygon(pts, fill=col, outline=Lb.dark(col, 0.35), width=max(2, int(R / 14)))
    Lb.ell(d, x - R * 0.35, y + R * 0.05, R * 0.14, R * 0.26, fill=Lb.light(col, 0.6), rot=-20)


def _leaf(d, x, y, L, W, rot, col, vein=True):
    Lb = _L()
    Lb.lens(d, x, y, L, W, rot, col, Lb.dark(col, 0.35), max(2, int(L / 40)))
    if vein:
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        d.line([(x - c * L * 0.45, y - s * L * 0.45), (x + c * L * 0.45, y + s * L * 0.45)], fill=Lb.dark(col, 0.25), width=max(1, int(L / 60)))


def _sunflower(d, x, y, R, seed):
    Lb = _L()
    pet = (246, 196, 40)
    for k in range(18):
        a = 360 * k / 18
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        Lb.lens(d, x + c * R * 0.95, y + s * R * 0.95, R * 0.75, R * 0.3, a, pet, Lb.dark(pet, 0.3), max(1, int(R / 30)))
    Lb.ell(d, x, y, R * 0.62, R * 0.62, fill=(104, 66, 30), outline=(60, 36, 16), width=max(2, int(R / 25)))
    for k in range(90):                            # the seeds in their spiral
        rr = R * 0.58 * math.sqrt(k / 90)
        a = k * 2.39996
        Lb.ell(d, x + math.cos(a) * rr, y + math.sin(a) * rr, R * 0.028, R * 0.028, fill=(70, 44, 20) if k % 3 else (150, 110, 50), n=8)


def _seed(d, x, y, L, rot):
    """A striped sunflower seed."""
    Lb = _L()
    Lb.lens(d, x, y, L, L * 0.5, rot, (40, 36, 34), (20, 18, 16), 1)
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for k in (-1, 1):
        d.line([(x - c * L * 0.35 - s * k * L * 0.08, y - s * L * 0.35 + c * k * L * 0.08),
                (x + c * L * 0.35 - s * k * L * 0.08, y + s * L * 0.35 + c * k * L * 0.08)], fill=(200, 196, 186), width=max(1, int(L / 14)))


def _bowl(d, cx, cy, rw, depth, col, rim=None, band=None):
    """A bowl seen a little from above; cy is the rim's middle. Returns the rim's half height."""
    Lb = _L()
    rh = rw * 0.28
    body = [(cx - rw, cy)]
    for k in range(21):
        a = math.pi * k / 20
        body.append((cx - rw * math.cos(a) * (1 - 0.2 * math.sin(a) ** 4), cy + depth * math.sin(a) ** 0.85))
    d.polygon(body, fill=col, outline=Lb.dark(col, 0.35), width=_lw(rw * 2))
    if band:
        d.arc((cx - rw * 0.96, cy - depth * 0.6, cx + rw * 0.96, cy + depth * 0.62), 20, 160, fill=band, width=max(2, int(rw / 18)))
    Lb.ell(d, cx, cy, rw, rh, fill=rim or Lb.dark(col, 0.1), outline=Lb.dark(col, 0.35), width=_lw(rw * 2))
    return rh


# ------------------------------------------------------------------------------------------------ Brazil

def m_cassava(d, box, g):
    """Cassava roots, one cut, and a heap of the flour (or starch) made from them."""
    Lb = _L()
    S, cx, cy = _bx(box)
    bark, flesh = (126, 80, 48), (250, 246, 232)
    _root(d, cx - S * 0.36, cy - S * 0.22, S * 0.74, S * 0.2, 10, bark, flesh)
    _root(d, cx - S * 0.3, cy - S * 0.03, S * 0.66, S * 0.18, -6, Lb.dark(bark, 0.08), flesh)
    _heap(d, cx + S * 0.04, cy + S * 0.36, S * 0.34, S * 0.2, Lb.rgb(g['raw']), Lb._h(g, 'heap'))


def m_tapioca(d, box, g):
    """A folded tapioca pancake on a plate, cheese and coconut peeping out."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    Lb.ell(d, cx, cy + S * 0.14, S * 0.45, S * 0.2, fill=(250, 250, 246), outline=(150, 150, 150), width=lw)
    Lb.ell(d, cx, cy + S * 0.14, S * 0.33, S * 0.13, fill=(238, 238, 232))
    d.rounded_rectangle((cx - S * 0.31, cy + S * 0.06, cx + S * 0.31, cy + S * 0.13), radius=S * 0.03, fill=(246, 210, 100), outline=(200, 160, 60), width=lw)
    pts = []
    for k in range(25):
        a = math.pi * k / 24
        pts.append((cx - S * 0.35 * math.cos(a), cy + S * 0.09 - S * 0.32 * math.sin(a)))
    d.polygon(pts, fill=(252, 250, 244), outline=(186, 176, 156), width=lw)
    r = Lb.Rng(Lb._h(g, 't'))
    for k in range(50):                           # the granules of the goma, set in the pan
        a = r.u(0.2, math.pi - 0.2)
        rr = math.sqrt(r.r()) * 0.9
        Lb.ell(d, cx - S * 0.33 * math.cos(a) * rr, cy + S * 0.08 - S * 0.3 * math.sin(a) * rr, S * 0.012, S * 0.009, fill=(226, 220, 204), n=8)
    for k in range(5):                            # toasted spots
        Lb.ell(d, cx + r.u(-0.22, 0.22) * S, cy - r.u(0.02, 0.2) * S, S * 0.03, S * 0.018, fill=(236, 214, 170), n=10)


def m_brigadeiro(d, box, g):
    """Brigadeiros rolled in chocolate sprinkles, in paper cups."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    choc, cup = (74, 42, 26), (176, 120, 60)
    r = Lb.Rng(Lb._h(g, 'b'))
    for (ox, oy, R) in ((0.0, -0.14, 0.17), (-0.21, 0.1, 0.17), (0.21, 0.1, 0.17)):
        x, y, Rr = cx + ox * S, cy + oy * S, R * S
        top, bot = y + Rr * 0.35, y + Rr * 1.1
        d.polygon([(x - Rr * 1.12, top), (x + Rr * 1.12, top), (x + Rr * 0.8, bot), (x - Rr * 0.8, bot)], fill=cup, outline=Lb.dark(cup, 0.35), width=lw)
        for k in range(1, 8):
            t = k / 8
            d.line([(x - Rr * 1.12 + 2.24 * Rr * t, top), (x - Rr * 0.8 + 1.6 * Rr * t, bot)], fill=Lb.dark(cup, 0.25), width=max(1, lw // 2))
        Lb.ell(d, x, y, Rr, Rr, fill=choc, outline=Lb.dark(choc, 0.4), width=lw)
        for k in range(34):
            a = r.u(0, 2 * math.pi)
            rr = Rr * 0.86 * math.sqrt(r.r())
            px, py = x + math.cos(a) * rr, y + math.sin(a) * rr
            an = r.u(0, math.pi)
            Ls = Rr * 0.17
            d.line([(px - math.cos(an) * Ls / 2, py - math.sin(an) * Ls / 2), (px + math.cos(an) * Ls / 2, py + math.sin(an) * Ls / 2)],
                   fill=(38, 20, 12) if k % 3 else (120, 78, 50), width=max(2, int(Rr / 12)))
        Lb.ell(d, x - Rr * 0.4, y - Rr * 0.42, Rr * 0.18, Rr * 0.1, fill=(140, 100, 80), rot=-35)


def m_cocoa(d, box, g):
    """A cocoa pod, its beans, and a heap of the powder."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    pod = (196, 112, 46)
    Lb.lens(d, cx - S * 0.1, cy - S * 0.14, S * 0.66, S * 0.32, -28, pod, Lb.dark(pod, 0.4), lw)
    for f in (0.62, 0.28):                        # the pod's ridges
        Lb.lens(d, cx - S * 0.1, cy - S * 0.14, S * 0.62, S * 0.32 * f, -28, None, Lb.dark(pod, 0.3), max(1, lw - 1))
    Lb.ell(d, cx - S * 0.2, cy - S * 0.22, S * 0.06, S * 0.03, fill=Lb.light(pod, 0.35), rot=-28)
    d.line([(cx + S * 0.18, cy - S * 0.3), (cx + S * 0.28, cy - S * 0.38)], fill=(90, 70, 40), width=max(3, int(S / 45)))
    for (ox, oy, rot) in ((-0.36, 0.2, 20), (-0.26, 0.3, -30), (-0.4, 0.34, 60)):
        bean = (110, 62, 38)
        Lb.ell(d, cx + ox * S, cy + oy * S, S * 0.065, S * 0.04, fill=bean, outline=Lb.dark(bean, 0.4), width=max(1, lw - 1), rot=rot)
    _heap(d, cx + S * 0.12, cy + S * 0.38, S * 0.3, S * 0.2, Lb.rgb(g['raw']), Lb._h(g, 'c'))


def m_guava(d, box, g):
    """A whole guava, a half with its pink flesh and seeds, and a slab of goiabada with a slice of cheese."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    skin = (182, 200, 86)
    Lb.ell(d, cx + S * 0.2, cy - S * 0.2, S * 0.2, S * 0.18, fill=skin, outline=Lb.dark(skin, 0.4), width=lw)
    Lb.ell(d, cx + S * 0.36, cy - S * 0.24, S * 0.035, S * 0.03, fill=Lb.dark(skin, 0.4))
    Lb.ell(d, cx + S * 0.13, cy - S * 0.27, S * 0.05, S * 0.03, fill=Lb.light(skin, 0.4), rot=-20)
    # the half
    hx, hy = cx - S * 0.17, cy - S * 0.1
    Lb.ell(d, hx, hy, S * 0.2, S * 0.19, fill=skin, outline=Lb.dark(skin, 0.4), width=lw)
    Lb.ell(d, hx, hy, S * 0.175, S * 0.165, fill=(238, 112, 122))
    Lb.ell(d, hx, hy, S * 0.1, S * 0.095, fill=(212, 78, 94))
    for k in range(12):
        a = 2 * math.pi * k / 12
        Lb.ell(d, hx + math.cos(a) * S * 0.07, hy + math.sin(a) * S * 0.065, S * 0.012, S * 0.01, fill=(246, 226, 170), n=8)
    # the slab of paste, and a slice of white cheese on it (Romeu e Julieta)
    paste = Lb.rgb(g['raw'])
    x0, x1, yt, yb, dp = cx - S * 0.34, cx + S * 0.26, cy + S * 0.16, cy + S * 0.36, S * 0.1
    d.polygon([(x0, yt), (x1, yt), (x1, yb), (x0, yb)], fill=Lb.dark(paste, 0.12), outline=Lb.dark(paste, 0.45), width=lw)
    d.polygon([(x0, yt), (x0 + dp, yt - dp * 0.6), (x1 + dp, yt - dp * 0.6), (x1, yt)], fill=paste, outline=Lb.dark(paste, 0.45), width=lw)
    d.polygon([(x1, yt), (x1 + dp, yt - dp * 0.6), (x1 + dp, yb - dp * 0.6), (x1, yb)], fill=Lb.dark(paste, 0.3), outline=Lb.dark(paste, 0.45), width=lw)
    ch = (250, 246, 228)
    d.polygon([(x0 + S * 0.06, yt - S * 0.01), (x0 + S * 0.1, yt - S * 0.06), (x0 + S * 0.36, yt - S * 0.06), (x0 + S * 0.32, yt - S * 0.01)], fill=ch, outline=(200, 190, 160), width=max(1, lw - 1))
    d.rectangle((x0 + S * 0.06, yt - S * 0.01, x0 + S * 0.32, yt + S * 0.02), fill=Lb.dark(ch, 0.06), outline=(200, 190, 160), width=max(1, lw - 1))


def m_coconut(d, box, g):
    """A whole coconut and a half one: for the milk, the half holds the milk; for the grated, a heap of flakes."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    shell, flesh = (122, 80, 48), (252, 250, 244)
    wx, wy, R = cx + S * 0.18, cy - S * 0.16, S * 0.22
    Lb.ell(d, wx, wy, R, R * 0.95, fill=shell, outline=Lb.dark(shell, 0.4), width=lw)
    r = Lb.Rng(Lb._h(g, 'co'))
    for k in range(26):                            # the husk's fibres
        a = r.u(0, 2 * math.pi)
        rr = R * r.u(0.2, 0.9)
        px, py = wx + math.cos(a) * rr, wy + math.sin(a) * rr * 0.95
        d.line([(px, py), (px + math.cos(a + 1.3) * R * 0.16, py + math.sin(a + 1.3) * R * 0.16)], fill=Lb.dark(shell, 0.3), width=max(1, lw // 2))
    for (ex, ey) in ((-0.06, -0.55), (0.06, -0.55), (0.0, -0.45)):
        Lb.ell(d, wx + ex * R * 2.2, wy + ey * R, R * 0.07, R * 0.07, fill=(52, 34, 22))
    # the half, cut face up
    hx, hy = cx - S * 0.12, cy + S * 0.12
    milk = g['id'] == 'coconut_milk'
    Lb.ell(d, hx, hy + S * 0.04, S * 0.3, S * 0.2, fill=shell, outline=Lb.dark(shell, 0.4), width=lw)
    Lb.ell(d, hx, hy, S * 0.3, S * 0.13, fill=Lb.dark(shell, 0.15), outline=Lb.dark(shell, 0.4), width=lw)
    Lb.ell(d, hx, hy, S * 0.27, S * 0.11, fill=flesh, outline=(210, 204, 190), width=max(1, lw - 1))
    Lb.ell(d, hx, hy + S * 0.005, S * 0.2, S * 0.075, fill=(246, 246, 240) if milk else (236, 232, 220))
    if milk:
        Lb.ell(d, hx - S * 0.06, hy - S * 0.01, S * 0.06, S * 0.015, fill=(255, 255, 255))
        for (dx, dy, rr) in ((0.24, 0.3, 0.03), (0.3, 0.24, 0.02), (0.33, 0.33, 0.015)):
            Lb.ell(d, cx + dx * S, cy + dy * S, S * rr, S * rr, fill=(252, 252, 248), outline=(200, 200, 196), width=1)
    else:
        for k in range(46):                        # grated flakes heaped in front
            x = cx + S * 0.2 + r.u(-0.2, 0.2) * S
            y = cy + S * 0.34 - r.u(0, 0.14) * S * (1 - abs(x - cx - S * 0.2) / (S * 0.22))
            Lb.lens(d, x, y, S * 0.05, S * 0.018, r.u(0, 180), (252, 250, 244), (200, 194, 180), 1, n=6)


def m_dende(d, box, g):
    """A bunch of oil-palm fruits and a drop of the red oil."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    bx_, by_ = cx - S * 0.08, cy - S * 0.02
    for k in range(9):                             # spiky bracts behind
        a = math.radians(-160 + k * 18)
        d.line([(bx_, by_), (bx_ + math.cos(a) * S * 0.42, by_ + math.sin(a) * S * 0.36)], fill=(70, 80, 40), width=max(2, lw))
    r = Lb.Rng(Lb._h(g, 'd'))
    fruits = []
    for k in range(30):
        a = r.u(0, 2 * math.pi)
        rr = math.sqrt(r.r())
        fruits.append((bx_ + math.cos(a) * rr * S * 0.27, by_ + math.sin(a) * rr * S * 0.24, r.r()))
    fruits.sort(key=lambda f: f[1])
    for (x, y, t) in fruits:
        c = Lb.mix((236, 96, 24), (130, 30, 14), t * 0.8)
        Lb.ell(d, x, y, S * 0.055, S * 0.045, fill=c, outline=Lb.dark(c, 0.4), width=max(1, lw - 1), rot=r.u(0, 180))
        Lb.ell(d, x + S * 0.02, y - S * 0.015, S * 0.018, S * 0.014, fill=(60, 20, 12))
        Lb.ell(d, x - S * 0.02, y - S * 0.015, S * 0.015, S * 0.008, fill=Lb.light(c, 0.45))
    _drop(d, cx + S * 0.3, cy + S * 0.26, S * 0.12, (224, 96, 26))


def m_palmito(d, box, g):
    """Hearts of palm: three stems standing, a slice, and a palm frond behind."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    green = (88, 150, 72)
    pts = _bez((cx - S * 0.42, cy + S * 0.36), (cx - S * 0.1, cy - S * 0.5), (cx + S * 0.42, cy - S * 0.28), 14)
    d.line(pts, fill=Lb.dark(green, 0.35), width=max(2, lw), joint='curve')
    for k in range(2, 14):
        x, y = pts[k]
        for sd in (-1, 1):
            Lb.lens(d, x + sd * S * 0.04, y - S * 0.05, S * 0.2, S * 0.04, -60 + sd * 40 + k * 6, green, Lb.dark(green, 0.3), 1)
    cream = (244, 238, 214)
    for (ox, top, w) in ((-0.2, -0.2, 0.12), (0.0, -0.28, 0.13), (0.2, -0.16, 0.12)):
        x0, x1 = cx + (ox - w / 2) * S, cx + (ox + w / 2) * S
        yt, yb = cy + top * S, cy + S * 0.3
        d.rectangle((x0, yt, x1, yb), fill=cream, outline=Lb.dark(cream, 0.3), width=lw)
        d.line([(x0 + (x1 - x0) * 0.72, yt + S * 0.03), (x0 + (x1 - x0) * 0.72, yb - S * 0.02)], fill=Lb.dark(cream, 0.08), width=max(2, lw))
        Lb.ell(d, (x0 + x1) / 2, yb, (x1 - x0) / 2, S * 0.025, fill=cream, outline=Lb.dark(cream, 0.3), width=lw)
        Lb.ell(d, (x0 + x1) / 2, yt, (x1 - x0) / 2, S * 0.03, fill=Lb.light(cream, 0.4), outline=Lb.dark(cream, 0.3), width=lw)
        Lb.ell(d, (x0 + x1) / 2, yt, (x1 - x0) / 4, S * 0.015, fill=None, outline=Lb.dark(cream, 0.15), width=1)
    for (sx, sy) in ((-0.3, 0.38), (0.26, 0.4)):   # slices lying in front
        Lb.ell(d, cx + sx * S, cy + sy * S, S * 0.07, S * 0.035, fill=Lb.light(cream, 0.3), outline=Lb.dark(cream, 0.3), width=lw)
        Lb.ell(d, cx + sx * S, cy + sy * S, S * 0.035, S * 0.017, fill=None, outline=Lb.dark(cream, 0.15), width=1)


def m_corn(d, box, g):
    """A cob of maize in its husk, and a heap of the fine yellow meal."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    husk = (150, 180, 80)
    for (rot, dx) in ((-50, -0.06), (-20, 0.06), (-75, -0.14)):
        Lb.lens(d, cx - S * 0.12 + dx * S, cy - S * 0.08, S * 0.7, S * 0.18, rot, husk, Lb.dark(husk, 0.35), lw)
    kc = (242, 196, 64)
    ox, oy, Lc, Wc, rot = cx - S * 0.08, cy - S * 0.1, S * 0.58, S * 0.22, -40
    Lb.ell(d, ox, oy, Lc / 2, Wc / 2, fill=Lb.dark(kc, 0.1), outline=Lb.dark(kc, 0.4), width=lw, rot=rot)
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for i in range(-7, 8):
        t = i / 8
        span = math.sqrt(max(0.0, 1 - t * t))
        for j in range(-3, 4):
            v = j / 4 * span
            u_ = t * Lc / 2
            w_ = v * Wc / 2
            Lb.ell(d, ox + u_ * c - w_ * s, oy + u_ * s + w_ * c, Lc * 0.035, Wc * 0.075 * span + 1, fill=kc, outline=Lb.dark(kc, 0.3), width=1, rot=rot, n=10)
    _heap(d, cx + S * 0.18, cy + S * 0.38, S * 0.28, S * 0.18, Lb.rgb(g['raw']), Lb._h(g, 'f'))


def m_caramel(d, box, g):
    """A bowl of doce de leite, a spoon lifting a ribbon of it."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    car = Lb.rgb(g['raw'])
    rh = _bowl(d, cx - S * 0.04, cy + S * 0.05, S * 0.38, S * 0.3, (250, 248, 242), band=(70, 110, 170))
    Lb.ell(d, cx - S * 0.04, cy + S * 0.05, S * 0.34, rh * 0.85, fill=car, outline=Lb.dark(car, 0.3), width=lw)
    d.arc((cx - S * 0.25, cy, cx + S * 0.1, cy + S * 0.09), 200, 330, fill=Lb.light(car, 0.4), width=max(2, lw))
    wood = (200, 150, 90)
    d.line([(cx + S * 0.12, cy - S * 0.2), (cx + S * 0.44, cy - S * 0.42)], fill=wood, width=max(4, int(S / 22)))
    Lb.ell(d, cx + S * 0.05, cy - S * 0.15, S * 0.1, S * 0.06, fill=wood, outline=Lb.dark(wood, 0.35), width=lw, rot=-30)
    Lb.ell(d, cx + S * 0.05, cy - S * 0.155, S * 0.075, S * 0.04, fill=car, rot=-30)
    Lb.curve_band(d, [(cx + S * 0.0, cy - S * 0.13), (cx - S * 0.01, cy - S * 0.06), (cx - S * 0.0, cy + S * 0.0), (cx + S * 0.01, cy + S * 0.04)],
                  S * 0.04, S * 0.06, car, Lb.dark(car, 0.3), 1)


def m_coffee(d, box, g):
    """A cafezinho on its saucer, coffee beans round it."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    white = (250, 250, 248)
    Lb.ell(d, cx, cy + S * 0.2, S * 0.38, S * 0.11, fill=white, outline=(130, 130, 130), width=lw)
    body = [(cx - S * 0.22, cy - S * 0.08)]
    for k in range(13):
        a = math.pi * k / 12
        body.append((cx - S * 0.22 * math.cos(a) * (1 - 0.15 * math.sin(a)), cy - S * 0.08 + S * 0.3 * math.sin(a) ** 0.7))
    d.arc((cx + S * 0.12, cy - S * 0.04, cx + S * 0.34, cy + S * 0.14), 270, 90, fill=(130, 130, 130), width=max(3, int(S / 30)))
    d.polygon(body, fill=white, outline=(130, 130, 130), width=lw)
    Lb.ell(d, cx, cy - S * 0.08, S * 0.22, S * 0.06, fill=(150, 98, 56), outline=(130, 130, 130), width=lw)
    Lb.ell(d, cx, cy - S * 0.075, S * 0.17, S * 0.042, fill=(62, 36, 22))
    Lb._steam(d, cx - S * 0.08, cy - S * 0.16, S, colour=(200, 200, 200))
    bean = (96, 56, 32)
    for (bx2, by2, rot) in ((-0.36, 0.3, 30), (-0.26, 0.38, -20), (0.3, 0.36, 60), (0.38, 0.26, 10), (-0.4, 0.14, -60)):
        x, y = cx + bx2 * S, cy + by2 * S
        Lb.ell(d, x, y, S * 0.06, S * 0.042, fill=bean, outline=Lb.dark(bean, 0.4), width=max(1, lw - 1), rot=rot)
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        d.line(_bez((x - c * S * 0.045, y - s * S * 0.045), (x + s * S * 0.012, y - c * S * 0.012), (x + c * S * 0.045, y + s * S * 0.045), 6),
               fill=Lb.dark(bean, 0.5), width=max(1, lw - 1))


def m_mate(d, box, g):
    """A tall glass of iced chá mate with lemon, and mate leaves."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    gx, top, bot, wt, wb = cx + S * 0.06, cy - S * 0.36, cy + S * 0.36, S * 0.2, S * 0.16
    tea = (196, 120, 40)
    yl = top + S * 0.12
    d.polygon([(gx - wt * 0.95, yl), (gx + wt * 0.95, yl), (gx + wb * 0.95, bot - S * 0.02), (gx - wb * 0.95, bot - S * 0.02)], fill=tea)
    for (ix, iy) in ((-0.06, 0.1), (0.05, 0.16), (-0.02, 0.26)):
        _rot_rect(d, gx + ix * S, yl + iy * S, S * 0.09, S * 0.08, 15 + ix * 200, (236, 214, 170), Lb.dark(tea, 0.2), 1)
    d.line([(gx + S * 0.05, top - S * 0.06), (gx - S * 0.02, bot - S * 0.08)], fill=(220, 60, 60), width=max(3, int(S / 40)))
    d.polygon([(gx - wt, top), (gx + wt, top), (gx + wb, bot), (gx - wb, bot)], outline=(150, 170, 180), width=lw)
    Lb.ell(d, gx, top, wt, S * 0.03, outline=(150, 170, 180), width=lw)
    lem = (240, 214, 60)
    Lb.ell(d, gx + wt * 0.9, top + S * 0.02, S * 0.09, S * 0.09, fill=lem, outline=Lb.dark(lem, 0.35), width=lw)
    Lb.ell(d, gx + wt * 0.9, top + S * 0.02, S * 0.07, S * 0.07, fill=(250, 240, 160))
    for k in range(6):
        a = math.pi * k / 3
        d.line([(gx + wt * 0.9, top + S * 0.02), (gx + wt * 0.9 + math.cos(a) * S * 0.065, top + S * 0.02 + math.sin(a) * S * 0.065)], fill=(230, 200, 60), width=1)
    for (lx, ly, rot, col) in ((-0.34, 0.2, -40, (96, 132, 62)), (-0.3, 0.34, 10, (128, 104, 50)), (-0.4, 0.04, -80, (110, 146, 70))):
        _leaf(d, cx + lx * S, cy + ly * S, S * 0.26, S * 0.11, rot, col)


def m_coalho(d, box, g):
    """Queijo coalho on a skewer over the grill, with its golden grill marks."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    for k in range(5):                             # coals glowing under the bars
        Lb.ell(d, cx - S * 0.3 + k * S * 0.15, cy + S * 0.36, S * 0.08, S * 0.04, fill=(230, 110, 40) if k % 2 else (200, 70, 30))
    for k in range(6):
        y = cy + S * 0.22 + k * S * 0.0 + (k % 2) * 0
        d.line([(cx - S * 0.42 + k * S * 0.17, cy + S * 0.2), (cx - S * 0.46 + k * S * 0.17, cy + S * 0.3)], fill=(70, 70, 70), width=max(2, lw))
    d.line([(cx - S * 0.45, cy + S * 0.22), (cx + S * 0.45, cy + S * 0.22)], fill=(60, 60, 60), width=max(3, int(S / 40)))
    wood = (196, 156, 104)
    rot = -24
    d.line([(cx - S * 0.46, cy + S * 0.1), (cx + S * 0.44, cy - S * 0.3)], fill=wood, width=max(3, int(S / 40)))
    ch = Lb.rgb(g['raw'])
    pts = _rot_rect(d, cx + S * 0.04, cy - S * 0.12, S * 0.5, S * 0.17, rot, ch, Lb.dark(ch, 0.35), lw)
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for k in range(5):                             # grill marks across it
        u = -0.2 + k * 0.1
        x, y = cx + S * 0.04 + u * S * c, cy - S * 0.12 + u * S * s
        d.line([(x - s * S * 0.075 - c * S * 0.02, y + c * S * 0.075 - s * S * 0.02), (x + s * S * 0.075 + c * S * 0.02, y - c * S * 0.075 + s * S * 0.02)],
               fill=(184, 120, 50), width=max(3, int(S / 35)))
    _rot_rect(d, cx + S * 0.04 - S * 0.25 * c, cy - S * 0.12 - S * 0.25 * s, S * 0.012, S * 0.17, rot, Lb.dark(ch, 0.1))


def m_pacoca(d, box, g):
    """Round paçocas (paçoca de rolha) and peanuts."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    tan = Lb.rgb(g['raw'])
    r = Lb.Rng(Lb._h(g, 'p'))
    for (ox, oy, R) in ((0.08, -0.18, 0.17), (-0.16, 0.06, 0.18), (0.2, 0.1, 0.17)):
        x, y, Rr = cx + ox * S, cy + oy * S, R * S
        hh = Rr * 0.7
        d.rectangle((x - Rr, y, x + Rr, y + hh), fill=Lb.dark(tan, 0.12))
        Lb.ell(d, x, y + hh, Rr, Rr * 0.35, fill=Lb.dark(tan, 0.12), outline=Lb.dark(tan, 0.4), width=lw)
        d.rectangle((x - Rr, y, x + Rr, y + hh), fill=Lb.dark(tan, 0.12))
        d.line([(x - Rr, y), (x - Rr, y + hh)], fill=Lb.dark(tan, 0.4), width=lw)
        d.line([(x + Rr, y), (x + Rr, y + hh)], fill=Lb.dark(tan, 0.4), width=lw)
        Lb.ell(d, x, y, Rr, Rr * 0.35, fill=Lb.light(tan, 0.15), outline=Lb.dark(tan, 0.4), width=lw)
        for k in range(22):                        # crumbly ground peanut
            a = r.u(0, 2 * math.pi)
            rr = math.sqrt(r.r()) * 0.9
            Lb.ell(d, x + math.cos(a) * rr * Rr, y + math.sin(a) * rr * Rr * 0.33, Rr * 0.05, Rr * 0.03, fill=Lb.dark(tan, 0.2) if k % 2 else Lb.light(tan, 0.4), n=8)
    shell = (216, 186, 136)
    for (ox, oy, rot) in ((-0.34, 0.34, 20), (0.36, 0.36, -30)):
        x, y = cx + ox * S, cy + oy * S
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        for sd in (-1, 1):
            Lb.ell(d, x + sd * c * S * 0.045, y + sd * s * S * 0.045, S * 0.055, S * 0.042, fill=shell, outline=Lb.dark(shell, 0.4), width=max(1, lw - 1), rot=rot)
    for (ox, oy) in ((-0.06, 0.38), (0.06, 0.41), (0.16, 0.39)):
        Lb.ell(d, cx + ox * S, cy + oy * S, S * 0.03, S * 0.022, fill=(180, 100, 70), outline=(120, 60, 40), width=1)


def m_guarana(d, box, g):
    """Guaraná fruit: red husks split open on white flesh and a black seed, like eyes, on a leafy stem."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    green = (60, 130, 70)
    _leaf(d, cx - S * 0.26, cy - S * 0.22, S * 0.42, S * 0.17, -35, green)
    _leaf(d, cx + S * 0.28, cy - S * 0.26, S * 0.38, S * 0.15, 30, Lb.dark(green, 0.1))
    stem = (110, 80, 50)
    d.line(_bez((cx, cy - S * 0.4), (cx + S * 0.02, cy - S * 0.15), (cx - S * 0.02, cy + S * 0.05), 8), fill=stem, width=max(3, int(S / 40)))
    r = Lb.Rng(Lb._h(g, 'gu'))
    spots = [(-0.14, -0.02), (0.12, -0.04), (0.0, 0.1), (-0.2, 0.2), (0.2, 0.18), (0.0, 0.3)]
    for k, (ox, oy) in enumerate(spots):
        x, y, R = cx + ox * S, cy + oy * S, S * 0.105
        d.line([(cx - S * 0.01, cy + S * 0.02), (x, y - R * 0.6)], fill=stem, width=max(2, lw))
        red = (204, 40, 36) if k % 2 else (186, 30, 30)
        Lb.ell(d, x, y, R, R * 1.05, fill=red, outline=Lb.dark(red, 0.4), width=lw)
        if k != 4:                                 # split open: white aril, black seed
            Lb.ell(d, x, y + R * 0.12, R * 0.62, R * 0.7, fill=(252, 250, 244), outline=Lb.dark(red, 0.3), width=1)
            Lb.ell(d, x, y + R * 0.18, R * 0.38, R * 0.4, fill=(30, 22, 20))
            Lb.ell(d, x - R * 0.12, y + R * 0.06, R * 0.1, R * 0.08, fill=(220, 220, 220))
        else:
            Lb.ell(d, x - R * 0.35, y - R * 0.35, R * 0.2, R * 0.14, fill=Lb.light(red, 0.4), rot=-30)


# ------------------------------------------------------------------------------------------------ Russia

def m_gherkins(d, box, g):
    """Little cucumbers with dill flowers and a clove of garlic."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    dill = (96, 146, 60)
    for (bx2, a0) in ((-0.22, -100), (0.24, -80)):
        x0, y0 = cx + bx2 * S, cy + S * 0.3
        tip = (x0 + math.cos(math.radians(a0)) * S * 0.62, y0 + math.sin(math.radians(a0)) * S * 0.62)
        d.line([(x0, y0), tip], fill=dill, width=max(2, lw))
        for k in range(9):                         # the umbel: rays, each with a yellow-green head
            a = math.radians(a0 - 60 + k * 15)
            ex, ey = tip[0] + math.cos(a) * S * 0.13, tip[1] + math.sin(a) * S * 0.13
            d.line([tip, (ex, ey)], fill=dill, width=max(1, lw // 2))
            Lb.ell(d, ex, ey, S * 0.018, S * 0.018, fill=(196, 196, 70), n=10)
        for k in range(4):                         # feathery leaves
            t = 0.25 + k * 0.15
            px, py = x0 + (tip[0] - x0) * t, y0 + (tip[1] - y0) * t
            for sd in (-1, 1):
                d.line([(px, py), (px + sd * S * 0.09, py - S * 0.05)], fill=dill, width=max(1, lw // 2))
    cuc = Lb.rgb(g['raw'])
    r = Lb.Rng(Lb._h(g, 'g'))
    for (ox, oy, rot) in ((-0.12, 0.02, -62), (0.08, 0.06, -100), (0.0, 0.24, -12)):
        x, y = cx + ox * S, cy + oy * S
        Lb.ell(d, x, y, S * 0.26, S * 0.09, fill=cuc, outline=Lb.dark(cuc, 0.45), width=lw, rot=rot)
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        for sd in (-0.4, 0.3):
            Lb.lens(d, x - s * S * 0.09 * sd, y + c * S * 0.09 * sd, S * 0.4, S * 0.025, rot, Lb.light(cuc, 0.25))
        for k in range(14):                        # pimples
            u, v = r.u(-0.22, 0.22), r.u(-0.06, 0.06)
            Lb.ell(d, x + (u * c - v * s) * S, y + (u * s + v * c) * S, S * 0.009, S * 0.009, fill=Lb.dark(cuc, 0.35), n=8)
    gar = (246, 240, 226)
    Lb.lens(d, cx + S * 0.32, cy + S * 0.36, S * 0.16, S * 0.09, -20, gar, (190, 180, 160), lw)


def m_sauerkraut(d, box, g):
    """A cabbage, and a bowl heaped with shredded sauerkraut, carrot and a few cranberries."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    cab = (186, 212, 128)
    hx, hy, R = cx + S * 0.18, cy - S * 0.16, S * 0.24
    Lb.ell(d, hx, hy, R, R * 0.95, fill=cab, outline=Lb.dark(cab, 0.4), width=lw)
    for k in range(5):
        a = math.radians(200 + k * 35)
        d.arc((hx - R * (0.9 - k * 0.1), hy - R * (0.85 - k * 0.1), hx + R * (0.9 - k * 0.1), hy + R * (0.85 - k * 0.1)), 190 + k * 12, 300 + k * 10,
              fill=Lb.dark(cab, 0.25), width=max(1, lw - 1))
    d.line([(hx - R * 0.1, hy + R * 0.9), (hx + R * 0.3, hy - R * 0.5)], fill=Lb.light(cab, 0.4), width=max(2, lw))
    bx_, by_ = cx - S * 0.08, cy + S * 0.12
    wood = (176, 116, 64)
    rh = _bowl(d, bx_, by_, S * 0.34, S * 0.24, wood, rim=Lb.dark(wood, 0.15))
    kraut = Lb.rgb(g['raw'])
    mound = [(bx_ - S * 0.32, by_)]
    for k in range(17):
        a = math.pi * k / 16
        mound.append((bx_ - S * 0.32 * math.cos(a), by_ - S * 0.16 * math.sin(a) ** 0.8))
    d.polygon(mound, fill=kraut)
    r = Lb.Rng(Lb._h(g, 's'))
    for k in range(60):                            # shreds
        a = r.u(0.15, math.pi - 0.15)
        rr = math.sqrt(r.r())
        x, y = bx_ - S * 0.3 * math.cos(a) * rr, by_ - S * 0.15 * math.sin(a) * rr
        an = r.u(-0.6, 0.6)
        col = (230, 120, 40) if k % 9 == 0 else Lb.dark(kraut, 0.12) if k % 2 else Lb.light(kraut, 0.3)
        Lb.wave(d, x - S * 0.05, x + S * 0.05, y + an * S * 0.02, S * 0.008, S * 0.05, col, max(2, lw))
    for (ox, oy) in ((-0.06, -0.12), (0.08, -0.06), (-0.16, -0.04)):
        Lb.ell(d, bx_ + ox * S, by_ + oy * S, S * 0.022, S * 0.022, fill=(190, 30, 40), outline=(120, 20, 26), width=1)


def m_mayo(d, box, g):
    """Eggs, one halved, a dollop of mayonnaise in a bowl and a sprig of olives (Provençal)."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    egg = (250, 244, 230)
    olive = (110, 130, 60)
    d.line(_bez((cx + S * 0.1, cy - S * 0.42), (cx + S * 0.3, cy - S * 0.3), (cx + S * 0.44, cy - S * 0.04), 8), fill=(110, 100, 70), width=max(2, lw))
    for (ox, oy, rot) in ((0.2, -0.36, 20), (0.36, -0.2, 70), (0.28, -0.26, -30)):
        _leaf(d, cx + ox * S, cy + oy * S, S * 0.18, S * 0.05, rot, (120, 150, 100), vein=False)
    for (ox, oy) in ((0.32, -0.1), (0.4, -0.02)):
        Lb.ell(d, cx + ox * S, cy + oy * S, S * 0.04, S * 0.05, fill=olive, outline=Lb.dark(olive, 0.4), width=1)
    Lb.ell(d, cx - S * 0.28, cy - S * 0.18, S * 0.13, S * 0.17, fill=egg, outline=(180, 170, 150), width=lw, rot=-10)
    Lb.ell(d, cx - S * 0.08, cy - S * 0.2, S * 0.12, S * 0.16, fill=Lb.dark(egg, 0.04), outline=(180, 170, 150), width=lw, rot=12)
    Lb.ell(d, cx - S * 0.32, cy + S * 0.1, S * 0.13, S * 0.09, fill=(252, 252, 248), outline=(180, 170, 150), width=lw)
    Lb.ell(d, cx - S * 0.32, cy + S * 0.1, S * 0.06, S * 0.045, fill=(246, 196, 50), outline=(210, 150, 30), width=1)
    bx_, by_ = cx + S * 0.12, cy + S * 0.2
    rh = _bowl(d, bx_, by_, S * 0.26, S * 0.18, (250, 250, 248), band=(70, 110, 170))
    mayo = (252, 244, 214)
    for (k, (w_, h_)) in enumerate(((0.2, 0.06), (0.15, 0.05), (0.1, 0.045), (0.05, 0.04))):
        Lb.ell(d, bx_, by_ - S * 0.01 - k * S * 0.045, S * w_, S * h_, fill=mayo if k % 2 == 0 else Lb.light(mayo, 0.3), outline=(210, 196, 150), width=max(1, lw - 1))
    d.polygon([(bx_ - S * 0.02, by_ - S * 0.17), (bx_ + S * 0.03, by_ - S * 0.25), (bx_ + S * 0.025, by_ - S * 0.16)], fill=mayo, outline=(210, 196, 150))


def m_sunflower_oil(d, box, g):
    """A sunflower, seeds, and a golden drop of the oil."""
    Lb = _L()
    S, cx, cy = _bx(box)
    green = (90, 140, 60)
    d.line([(cx - S * 0.1, cy + S * 0.45), (cx - S * 0.1, cy - S * 0.1)], fill=green, width=max(3, int(S / 30)))
    _leaf(d, cx - S * 0.3, cy + S * 0.22, S * 0.34, S * 0.16, 30, green)
    _sunflower(d, cx - S * 0.1, cy - S * 0.12, S * 0.2, Lb._h(g, 'sf'))
    _drop(d, cx + S * 0.26, cy + S * 0.18, S * 0.14, (242, 196, 60))
    for (ox, oy, rot) in ((0.0, 0.36, 20), (0.08, 0.42, -40), (0.38, 0.4, 60), (-0.4, 0.38, -10)):
        _seed(d, cx + ox * S, cy + oy * S, S * 0.07, rot)


def m_honey(d, box, g):
    """Honeycomb, a honey dipper dripping, and the little white flowers of buckwheat."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    amber = Lb.rgb(g['raw'])
    R = S * 0.07
    for i in range(5):
        for j in range(4):
            x = cx - S * 0.36 + i * R * 1.5
            y = cy - S * 0.3 + j * R * 1.73 + (R * 0.866 if i % 2 else 0)
            if (x - cx + S * 0.2) ** 2 / (S * 0.3) ** 2 + (y - cy + S * 0.1) ** 2 / (S * 0.28) ** 2 > 1:
                continue
            hexp = [(x + R * math.cos(math.pi / 3 * k), y + R * math.sin(math.pi / 3 * k)) for k in range(6)]
            d.polygon(hexp, fill=amber, outline=Lb.dark(amber, 0.4), width=lw)
            hexi = [(x + R * 0.62 * math.cos(math.pi / 3 * k), y + R * 0.62 * math.sin(math.pi / 3 * k)) for k in range(6)]
            d.polygon(hexi, fill=Lb.light(amber, 0.25))
    wood = (196, 146, 86)
    d.line([(cx + S * 0.44, cy - S * 0.4), (cx + S * 0.18, cy - S * 0.1)], fill=wood, width=max(4, int(S / 26)))
    hx, hy = cx + S * 0.14, cy - S * 0.05
    for k in range(4):
        Lb.ell(d, hx - k * S * 0.025, hy + k * S * 0.03, S * 0.07, S * 0.05, fill=wood if k % 2 else Lb.dark(wood, 0.12), outline=Lb.dark(wood, 0.4), width=max(1, lw - 1), rot=-40)
    Lb.curve_band(d, [(hx - S * 0.07, hy + S * 0.12), (hx - S * 0.075, hy + S * 0.2), (hx - S * 0.07, hy + S * 0.3)], S * 0.045, S * 0.02, amber, Lb.dark(amber, 0.3), 1)
    Lb.ell(d, hx - S * 0.07, cy + S * 0.36, S * 0.12, S * 0.035, fill=amber, outline=Lb.dark(amber, 0.3), width=1)
    stem = (170, 70, 60)
    for (ox, a) in ((-0.36, -80), (-0.26, -95), (-0.16, -70)):
        x0, y0 = cx + ox * S, cy + S * 0.44
        tip = (x0 + math.cos(math.radians(a)) * S * 0.24, y0 + math.sin(math.radians(a)) * S * 0.24)
        d.line([(x0, y0), tip], fill=stem, width=max(2, lw))
        for k in range(7):
            Lb.ell(d, tip[0] + math.cos(k * 2.4) * S * 0.035, tip[1] + math.sin(k * 2.4) * S * 0.03, S * 0.018, S * 0.018,
                   fill=(252, 240, 240) if k % 3 else (240, 190, 196), outline=(200, 160, 160), width=1, n=10)


def m_roe(d, box, g):
    """Salmon roe heaped on buttered bread, with dill."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    crust, crumb, butter = (176, 116, 56), (238, 214, 170), (250, 234, 160)
    d.rounded_rectangle((cx - S * 0.4, cy - S * 0.02, cx + S * 0.4, cy + S * 0.3), radius=S * 0.08, fill=crust, outline=Lb.dark(crust, 0.35), width=lw)
    d.rounded_rectangle((cx - S * 0.37, cy - S * 0.05, cx + S * 0.37, cy + S * 0.22), radius=S * 0.07, fill=crumb, outline=Lb.dark(crust, 0.2), width=lw)
    d.rounded_rectangle((cx - S * 0.33, cy - S * 0.07, cx + S * 0.33, cy + S * 0.1), radius=S * 0.06, fill=butter)
    roe = Lb.rgb(g['raw'])
    r = Lb.Rng(Lb._h(g, 'r'))
    eggs = []
    for k in range(80):
        a = r.u(0, math.pi)
        rr = math.sqrt(r.r())
        eggs.append((cx - S * 0.28 * math.cos(a) * rr, cy + S * 0.06 - S * 0.26 * math.sin(a) * rr ** 1.2))
    eggs.sort(key=lambda p: p[1])
    q = S * 0.032
    for (x, y) in eggs:
        Lb.ell(d, x, y, q, q, fill=roe, outline=Lb.dark(roe, 0.35), width=1, n=14)
        Lb.ell(d, x - q * 0.35, y - q * 0.35, q * 0.28, q * 0.28, fill=(255, 236, 210), n=8)
        Lb.ell(d, x + q * 0.2, y + q * 0.2, q * 0.25, q * 0.25, fill=Lb.dark(roe, 0.25), n=8)
    dill = (80, 140, 60)
    x0, y0 = cx + S * 0.28, cy - S * 0.24
    d.line([(x0, y0), (x0 + S * 0.14, y0 - S * 0.14)], fill=dill, width=max(2, lw))
    for k in range(6):
        t = k / 6
        px, py = x0 + S * 0.14 * t, y0 - S * 0.14 * t
        for sd in (-1, 1):
            d.line([(px, py), (px + sd * S * 0.05 + S * 0.03, py - S * 0.02 + sd * S * 0.03)], fill=dill, width=max(1, lw // 2))


def m_mustard(d, box, g):
    """A little pot of hot mustard with a wooden spoon, mustard seeds and a sprig of its yellow flowers."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    green, yel = (96, 140, 60), (246, 210, 50)
    x0, y0 = cx - S * 0.34, cy + S * 0.2
    d.line([(x0, y0), (x0 + S * 0.08, y0 - S * 0.56)], fill=green, width=max(2, lw))
    for k in range(10):
        a = k * 2.4
        rr = S * (0.03 + 0.06 * (k / 10))
        tx, ty = x0 + S * 0.08 + math.cos(a) * rr, y0 - S * 0.58 + math.sin(a) * rr * 0.8 + k * S * 0.012
        for p in range(4):
            Lb.ell(d, tx + math.cos(p * math.pi / 2) * S * 0.012, ty + math.sin(p * math.pi / 2) * S * 0.012, S * 0.011, S * 0.011, fill=yel, n=8)
    _leaf(d, x0 + S * 0.08, y0 - S * 0.16, S * 0.2, S * 0.08, -30, green)
    must = Lb.rgb(g['raw'])
    px, py = cx + S * 0.1, cy - S * 0.02
    rh = _bowl(d, px, py, S * 0.3, S * 0.34, (250, 248, 240), band=(180, 50, 50))
    Lb.ell(d, px, py, S * 0.27, rh * 0.82, fill=must, outline=Lb.dark(must, 0.3), width=lw)
    d.arc((px - S * 0.15, py - rh * 0.5, px + S * 0.05, py + rh * 0.4), 200, 320, fill=Lb.light(must, 0.35), width=max(2, lw))
    wood = (196, 150, 96)
    d.line([(px + S * 0.04, py + S * 0.01), (px + S * 0.36, py - S * 0.36)], fill=wood, width=max(4, int(S / 26)))
    r = Lb.Rng(Lb._h(g, 'm'))
    for k in range(26):
        x = cx + S * r.u(-0.42, -0.08)
        y = cy + S * r.u(0.34, 0.42)
        Lb.ell(d, x, y, S * 0.014, S * 0.014, fill=(214, 170, 70) if k % 2 else (190, 140, 50), outline=(150, 100, 40), width=1, n=10)


def m_horseradish(d, box, g):
    """A horseradish root with its long leaves, and a heap of it grated."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    green = (88, 146, 66)
    for (rot, L_, dx) in ((-70, 0.66, 0.06), (-100, 0.6, -0.02), (-50, 0.5, 0.14)):
        x0, y0 = cx + dx * S, cy - S * 0.02
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        mx, my = x0 + c * S * L_ / 2, y0 + s * S * L_ / 2
        Lb.lens(d, mx, my, S * L_, S * 0.16, rot, green, Lb.dark(green, 0.35), lw)
        d.line([(x0, y0), (x0 + c * S * L_ * 0.9, y0 + s * S * L_ * 0.9)], fill=Lb.light(green, 0.3), width=max(1, lw))
    root = (206, 176, 124)
    _root(d, cx + S * 0.12, cy - S * 0.02, S * 0.62, S * 0.15, 150, root, (250, 246, 232), bend=-0.08, marks=7)
    white = Lb.rgb(g['raw'])
    _heap(d, cx + S * 0.18, cy + S * 0.4, S * 0.24, S * 0.14, white, Lb._h(g, 'h'), dots=40)


def m_cherries(d, box, g):
    """Cherries in pairs on their stalks, with a leaf."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    stalk = (110, 120, 50)
    green = (80, 140, 60)
    tx, ty = cx + S * 0.04, cy - S * 0.38
    _leaf(d, tx + S * 0.16, ty + S * 0.04, S * 0.34, S * 0.14, 20, green)
    cher = (156, 18, 36)
    for (ox, oy, R) in ((-0.26, 0.1, 0.13), (-0.04, 0.2, 0.13), (0.14, 0.06, 0.12), (0.32, 0.2, 0.12)):
        x, y = cx + ox * S, cy + oy * S
        d.line(_bez((tx, ty), ((tx + x) / 2 + S * 0.05, ty + S * 0.1), (x, y - R * S * 0.8), 10), fill=stalk, width=max(2, lw))
    for (ox, oy, R) in ((-0.26, 0.1, 0.13), (-0.04, 0.2, 0.13), (0.14, 0.06, 0.12), (0.32, 0.2, 0.12)):
        x, y, Rr = cx + ox * S, cy + oy * S, R * S
        Lb.ell(d, x, y, Rr, Rr * 0.95, fill=cher, outline=Lb.dark(cher, 0.45), width=lw)
        d.arc((x - Rr * 0.3, y - Rr * 1.0, x + Rr * 0.3, y - Rr * 0.6), 0, 180, fill=Lb.dark(cher, 0.4), width=max(1, lw - 1))
        Lb.ell(d, x - Rr * 0.38, y - Rr * 0.3, Rr * 0.2, Rr * 0.13, fill=(236, 120, 130), rot=-35)
    for k in range(3):                            # drops of syrup
        Lb.ell(d, cx - S * 0.3 + k * S * 0.28, cy + S * 0.42, S * 0.03, S * 0.02, fill=Lb.rgb(g['raw']))


def m_samovar(d, box, g):
    """A brass samovar with a teapot on its crown."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    brass = (214, 166, 72)
    out = Lb.dark(brass, 0.45)
    # legs and base
    for sx in (-1, 1):
        d.polygon([(cx + sx * S * 0.12, cy + S * 0.3), (cx + sx * S * 0.2, cy + S * 0.43), (cx + sx * S * 0.15, cy + S * 0.43), (cx + sx * S * 0.08, cy + S * 0.32)],
                  fill=Lb.dark(brass, 0.15), outline=out, width=max(1, lw - 1))
    d.polygon([(cx - S * 0.14, cy + S * 0.22), (cx + S * 0.14, cy + S * 0.22), (cx + S * 0.1, cy + S * 0.33), (cx - S * 0.1, cy + S * 0.33)], fill=brass, outline=out, width=lw)
    # the urn: a profile turned round
    prof = [(0.12, 0.22), (0.2, 0.16), (0.25, 0.05), (0.26, -0.04), (0.23, -0.12), (0.16, -0.17), (0.12, -0.19)]
    pts = [(cx + S * r_, cy + S * z) for r_, z in prof] + [(cx - S * r_, cy + S * z) for r_, z in prof[::-1]]
    d.polygon(pts, fill=brass, outline=out, width=lw)
    d.polygon([(cx - S * 0.1, cy - S * 0.15), (cx - S * 0.04, cy - S * 0.15), (cx - S * 0.06, cy + S * 0.18), (cx - S * 0.14, cy + S * 0.16)], fill=Lb.light(brass, 0.4))
    for k in range(5):                             # the medals stamped round its shoulder
        Lb.ell(d, cx - S * 0.12 + k * S * 0.06, cy - S * 0.09, S * 0.022, S * 0.022, fill=Lb.light(brass, 0.25), outline=out, width=1)
    for sx in (-1, 1):                             # handles
        d.arc((cx + sx * S * 0.24 - S * 0.07, cy - S * 0.14, cx + sx * S * 0.24 + S * 0.07, cy - S * 0.02), 90 if sx < 0 else 270, 270 if sx < 0 else 90,
              fill=(40, 30, 24), width=max(3, int(S / 32)))
    # the tap
    d.polygon([(cx - S * 0.03, cy + S * 0.08), (cx + S * 0.03, cy + S * 0.08), (cx + S * 0.03, cy + S * 0.16), (cx + S * 0.01, cy + S * 0.21), (cx - S * 0.01, cy + S * 0.21),
               (cx - S * 0.03, cy + S * 0.16)], fill=Lb.dark(brass, 0.1), outline=out, width=max(1, lw - 1))
    d.line([(cx - S * 0.06, cy + S * 0.1), (cx + S * 0.06, cy + S * 0.1)], fill=(40, 30, 24), width=max(2, lw))
    # the crown and the teapot on it
    d.rectangle((cx - S * 0.06, cy - S * 0.24, cx + S * 0.06, cy - S * 0.18), fill=brass, outline=out, width=max(1, lw - 1))
    tp = (248, 248, 244)
    Lb.ell(d, cx, cy - S * 0.32, S * 0.11, S * 0.08, fill=tp, outline=(120, 120, 120), width=lw)
    d.polygon([(cx + S * 0.09, cy - S * 0.32), (cx + S * 0.18, cy - S * 0.4), (cx + S * 0.19, cy - S * 0.38), (cx + S * 0.1, cy - S * 0.28)], fill=tp, outline=(120, 120, 120))
    d.arc((cx - S * 0.18, cy - S * 0.38, cx - S * 0.06, cy - S * 0.27), 90, 270, fill=(120, 120, 120), width=max(2, lw))
    Lb.ell(d, cx, cy - S * 0.4, S * 0.05, S * 0.015, fill=tp, outline=(120, 120, 120), width=1)
    Lb.ell(d, cx, cy - S * 0.42, S * 0.015, S * 0.015, fill=(60, 90, 160))
    for k in range(3):
        Lb.ell(d, cx - S * 0.05 + k * S * 0.05, cy - S * 0.31, S * 0.015, S * 0.015, fill=(60, 90, 160))


def m_sushki(d, box, g):
    """Little dry bread rings with poppy seeds, strung on a cord."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    bread = Lb.rgb(g['raw'])
    cord = (150, 110, 70)
    d.line(_bez((cx - S * 0.38, cy - S * 0.05), (cx, cy - S * 0.62), (cx + S * 0.38, cy - S * 0.05), 14), fill=cord, width=max(2, lw))
    r = Lb.Rng(Lb._h(g, 'su'))
    for k, (ox, oy) in enumerate(((-0.27, 0.02), (0.27, 0.02), (-0.13, 0.16), (0.13, 0.16), (0.0, 0.3))):
        x, y, R = cx + ox * S, cy + oy * S, S * 0.13
        th = R * 0.45
        Lb.ell(d, x, y, R, R * 0.8, fill=None, outline=Lb.dark(bread, 0.45), width=max(2, lw))
        d.ellipse((x - R + lw, y - R * 0.8 + lw, x + R - lw, y + R * 0.8 - lw), outline=bread, width=int(th))
        d.ellipse((x - R + th, y - R * 0.8 + th, x + R - th, y + R * 0.8 - th), outline=Lb.dark(bread, 0.45), width=max(1, lw - 1))
        d.arc((x - R * 0.78, y - R * 0.66, x + R * 0.78, y + R * 0.4), 200, 320, fill=Lb.light(bread, 0.35), width=max(2, int(th * 0.3)))
        for j in range(18):                        # poppy seeds
            a = r.u(0, 2 * math.pi)
            rr = r.u(0.62, 0.92)
            Lb.ell(d, x + math.cos(a) * R * rr, y + math.sin(a) * R * 0.8 * rr, S * 0.006, S * 0.006, fill=(40, 40, 50), n=6)


def m_halva(d, box, g):
    """A block of sunflower halva, cut, with its flaky grain; a sunflower and seeds."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    _sunflower(d, cx + S * 0.22, cy - S * 0.24, S * 0.15, Lb._h(g, 'sf'))
    hv = Lb.rgb(g['raw'])
    x0, x1, yt, yb, dp = cx - S * 0.4, cx + S * 0.18, cy + S * 0.02, cy + S * 0.34, S * 0.14
    d.polygon([(x0, yt), (x1, yt), (x1, yb), (x0, yb)], fill=hv, outline=Lb.dark(hv, 0.45), width=lw)
    d.polygon([(x0, yt), (x0 + dp, yt - dp * 0.6), (x1 + dp, yt - dp * 0.6), (x1, yt)], fill=Lb.light(hv, 0.2), outline=Lb.dark(hv, 0.45), width=lw)
    d.polygon([(x1, yt), (x1 + dp, yt - dp * 0.6), (x1 + dp, yb - dp * 0.6), (x1, yb)], fill=Lb.dark(hv, 0.15), outline=Lb.dark(hv, 0.45), width=lw)
    r = Lb.Rng(Lb._h(g, 'hv'))
    for k in range(40):                            # the flaky, fibrous cut face
        x = r.u(x0 + S * 0.02, x1 - S * 0.06)
        y = r.u(yt + S * 0.02, yb - S * 0.02)
        d.line([(x, y), (x + S * r.u(0.03, 0.07), y + S * r.u(-0.01, 0.01))], fill=Lb.dark(hv, 0.2) if k % 2 else Lb.light(hv, 0.3), width=max(1, lw - 1))
    for (ox, oy, rot) in ((0.32, 0.3, 30), (0.4, 0.38, -20), (0.28, 0.42, 70)):
        _seed(d, cx + ox * S, cy + oy * S, S * 0.07, rot)


def m_pryaniki(d, box, g):
    """Domed honey-spice cakes with their white sugar glaze."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    cake = Lb.rgb(g['raw'])
    glaze = Lb.mix(cake, (250, 244, 232), 0.55)
    for (ox, oy, R) in ((-0.16, -0.12, 0.2), (0.18, -0.1, 0.19), (-0.2, 0.18, 0.2), (0.16, 0.2, 0.21), (0.0, 0.04, 0.2)):
        x, y, Rr = cx + ox * S, cy + oy * S, R * S
        Lb.ell(d, x, y + Rr * 0.22, Rr, Rr * 0.5, fill=Lb.dark(cake, 0.12), outline=Lb.dark(cake, 0.45), width=lw)
        Lb.ell(d, x, y, Rr * 0.96, Rr * 0.62, fill=glaze, outline=Lb.dark(cake, 0.3), width=lw)
        Lb.ell(d, x, y - Rr * 0.08, Rr * 0.62, Rr * 0.36, fill=Lb.light(glaze, 0.2))
        Lb.ell(d, x - Rr * 0.3, y - Rr * 0.25, Rr * 0.2, Rr * 0.08, fill=(252, 250, 246), rot=-15)


def m_cranberry(d, box, g):
    """A glass of cranberry mors, and cranberries on a sprig."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    drink = Lb.rgb(g['raw'])
    gx, top, bot, wt, wb = cx - S * 0.1, cy - S * 0.32, cy + S * 0.34, S * 0.19, S * 0.15
    d.polygon([(gx - wt * 0.94, top + S * 0.1), (gx + wt * 0.94, top + S * 0.1), (gx + wb * 0.94, bot - S * 0.02), (gx - wb * 0.94, bot - S * 0.02)], fill=drink)
    d.polygon([(gx - wt * 0.7, top + S * 0.13), (gx - wt * 0.5, top + S * 0.13), (gx - wb * 0.4, bot - S * 0.06), (gx - wb * 0.6, bot - S * 0.06)], fill=Lb.light(drink, 0.35))
    d.polygon([(gx - wt, top), (gx + wt, top), (gx + wb, bot), (gx - wb, bot)], outline=(150, 160, 170), width=lw)
    Lb.ell(d, gx, top, wt, S * 0.03, outline=(150, 160, 170), width=lw)
    green = (70, 110, 60)
    d.line(_bez((cx + S * 0.44, cy - S * 0.3), (cx + S * 0.26, cy - S * 0.1), (cx + S * 0.3, cy + S * 0.14), 8), fill=(120, 80, 60), width=max(2, lw))
    for (ox, oy, rot) in ((0.4, -0.24, 30), (0.32, -0.14, -40), (0.38, -0.06, 20)):
        _leaf(d, cx + ox * S, cy + oy * S, S * 0.1, S * 0.05, rot, green, vein=False)
    berry = (196, 28, 44)
    for (ox, oy) in ((0.22, 0.14), (0.34, 0.18), (0.27, 0.26), (0.4, 0.3), (0.16, 0.3), (0.3, 0.38), (0.05, 0.4)):
        x, y, R = cx + ox * S, cy + oy * S, S * 0.055
        Lb.ell(d, x, y, R, R * 0.92, fill=berry, outline=Lb.dark(berry, 0.45), width=max(1, lw - 1))
        Lb.ell(d, x - R * 0.35, y - R * 0.3, R * 0.22, R * 0.15, fill=(246, 150, 150), rot=-30)
        Lb.ell(d, x + R * 0.2, y + R * 0.35, R * 0.12, R * 0.08, fill=Lb.dark(berry, 0.5))


def m_paodequeijo(d, box, g):
    """Cheese breads in a basket, one broken open."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    wick = (196, 150, 90)
    gold = (232, 184, 92)
    bx_, by_ = cx, cy + S * 0.08
    rh = _bowl(d, bx_, by_, S * 0.44, S * 0.28, wick, rim=Lb.dark(wick, 0.25))
    for k in range(9):                             # the weave
        x = bx_ - S * 0.36 + k * S * 0.09
        d.line([(x, by_ + S * 0.06), (x + S * 0.02, by_ + S * 0.22)], fill=Lb.dark(wick, 0.3), width=max(1, lw - 1))
    d.line([(bx_ - S * 0.4, by_ + S * 0.12), (bx_ + S * 0.4, by_ + S * 0.12)], fill=Lb.dark(wick, 0.3), width=max(1, lw - 1))
    for (ox, oy, R) in ((-0.22, -0.06, 0.13), (0.0, -0.12, 0.14), (0.22, -0.06, 0.13), (-0.1, 0.02, 0.13), (0.12, 0.02, 0.13)):
        x, y, Rr = bx_ + ox * S, by_ + oy * S, R * S
        Lb.ell(d, x, y, Rr, Rr * 0.88, fill=gold, outline=Lb.dark(gold, 0.4), width=lw)
        Lb.ell(d, x - Rr * 0.15, y - Rr * 0.3, Rr * 0.55, Rr * 0.35, fill=Lb.light(gold, 0.3))
        d.arc((x - Rr * 0.5, y - Rr * 0.4, x + Rr * 0.4, y + Rr * 0.3), 200, 300, fill=Lb.dark(gold, 0.25), width=max(1, lw - 1))
    # one broken open in front: soft inside, a string of cheese
    x, y, Rr = cx + S * 0.3, cy + S * 0.36, S * 0.1
    Lb.ell(d, x, y, Rr, Rr * 0.8, fill=gold, outline=Lb.dark(gold, 0.4), width=lw)
    Lb.ell(d, x - Rr * 0.1, y, Rr * 0.72, Rr * 0.55, fill=(250, 236, 196), outline=Lb.dark(gold, 0.2), width=1)
    d.line(_bez((x - Rr * 0.6, y), (x - Rr * 1.3, y - Rr * 0.4), (x - Rr * 2.0, y + Rr * 0.2), 8), fill=(252, 240, 200), width=max(2, lw))


def m_acai(d, box, g):
    """A bowl of açaí topped with banana, granola and strawberry, açaí berries beside it."""
    Lb = _L()
    S, cx, cy = _bx(box)
    lw = _lw(S)
    purple = Lb.rgb(g['raw'])
    bx_, by_ = cx - S * 0.04, cy + S * 0.02
    rh = _bowl(d, bx_, by_, S * 0.4, S * 0.32, (250, 248, 242), band=(60, 140, 90))
    Lb.ell(d, bx_, by_, S * 0.37, rh * 0.85, fill=purple, outline=Lb.dark(purple, 0.4), width=lw)
    r = Lb.Rng(Lb._h(g, 'a'))
    for k in range(16):                            # granola
        Lb.ell(d, bx_ - S * 0.28 + r.u(0, 0.18) * S, by_ - S * 0.02 + r.u(-0.04, 0.05) * S, S * 0.025, S * 0.016, fill=(196, 140, 70) if k % 2 else (170, 110, 50),
               rot=r.u(0, 180), n=8)
    for (ox, oy) in ((0.0, -0.03), (0.09, 0.0), (0.04, 0.05)):   # banana slices
        Lb.ell(d, bx_ + ox * S, by_ + oy * S, S * 0.05, S * 0.03, fill=(250, 240, 190), outline=(210, 190, 130), width=1)
        for p in range(3):
            Lb.ell(d, bx_ + ox * S + math.cos(p * 2.1) * S * 0.015, by_ + oy * S + math.sin(p * 2.1) * S * 0.008, S * 0.004, S * 0.004, fill=(150, 120, 80), n=6)
    sx, sy = bx_ + S * 0.22, by_ - S * 0.02           # a strawberry half
    d.polygon([(sx - S * 0.06, sy - S * 0.03), (sx + S * 0.06, sy - S * 0.03), (sx, sy + S * 0.07)], fill=(220, 50, 60), outline=(150, 30, 40))
    d.polygon([(sx - S * 0.04, sy - S * 0.05), (sx + S * 0.04, sy - S * 0.05), (sx, sy - S * 0.02)], fill=(80, 140, 60))
    d.line([(cx + S * 0.44, cy - S * 0.42), (cx + S * 0.26, cy - S * 0.26)], fill=(110, 90, 60), width=max(2, lw))
    for k in range(9):
        a = k * 2.4
        rr = S * 0.025 * math.sqrt(k + 1)
        x, y = cx + S * 0.3 + math.cos(a) * rr, cy - S * 0.3 + math.sin(a) * rr
        Lb.ell(d, x, y, S * 0.035, S * 0.035, fill=(60, 24, 64), outline=(30, 12, 34), width=1)
        Lb.ell(d, x - S * 0.012, y - S * 0.012, S * 0.008, S * 0.008, fill=(160, 120, 170))


MOTIFS = {
    'cassava_flour': m_cassava, 'tapioca_starch': m_cassava, 'tapioca_flakes': m_tapioca, 'chocolate_sprinkles': m_brigadeiro,
    'cocoa': m_cocoa, 'guava_paste': m_guava, 'coconut_milk': m_coconut, 'desiccated_coconut': m_coconut, 'dende_oil': m_dende,
    'hearts_of_palm': m_palmito, 'fuba': m_corn, 'doce_de_leite': m_caramel, 'coffee': m_coffee, 'mate_tea': m_mate,
    'queijo_coalho': m_coalho, 'pacoca': m_pacoca, 'guarana': m_guarana, 'pao_de_queijo': m_paodequeijo, 'acai': m_acai,
    'pickled_cucumbers': m_gherkins, 'sauerkraut': m_sauerkraut, 'mayonnaise': m_mayo, 'sunflower_oil': m_sunflower_oil,
    'honey': m_honey, 'red_caviar': m_roe, 'mustard_ru': m_mustard, 'horseradish': m_horseradish, 'varenye': m_cherries,
    'black_tea': m_samovar, 'sushki': m_sushki, 'halva': m_halva, 'pryaniki': m_pryaniki, 'mors': m_cranberry,
}
