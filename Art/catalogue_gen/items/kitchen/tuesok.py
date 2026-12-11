import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('tuesok')
M = tk.mat
c = tk.col('item')
random.seed(137)

# Tuesoks: three birch-bark boxes of different sizes for keeping salt, flour, honey and berries: each a cylinder
# of birch bark (the creamy outer side with its dark horizontal lenticels, the inner tan side shown at the rim),
# the seam laced with a strip of bark in a zigzag, the outside carved with a band of openwork pattern over a
# darker layer, a fitted lid with a bent-bark carrying handle. Each can be picked up; the lids lift.
bark = M('wood_birch_bark', '#EDE6D2', rough=0.6, paint=0.06, scale=5)
lent = M('wood_birch_lenticel', '#3A3430', rough=0.7, paint=0.04)
inner = M('wood_bark_inner', '#C9965A', rough=0.6, paint=0.05, scale=5)
dark = M('wood_bark_under', '#8A5A30', rough=0.6, paint=0.05)
lid_w = M('wood_lid_pine', '#B98A56', rough=0.6, paint=0.06, scale=4)

def tues(name, x, y, r, h):
    out = [tk.lathe(name, [(0.0, 0.0), (r, 0.0), (r, h), (r - 0.004, h), (r - 0.004, 0.008), (0.0, 0.008)], (x, y, 0), bark, c, segs=28, resample=0)]
    r_at = lambda z: r
    for k in range(int(h / 0.012)):
        a = random.uniform(0, 6.28)
        out.append(W.on_turned('lenticel', r_at, (x, y, 0), a, random.uniform(0.01, h - 0.01), [('rect', 0, 0, random.uniform(0.008, 0.02), 0.0015, lent)]))
    # carved band: a darker layer showing through a row of openwork rhombs
    for k in range(14):
        a = 2 * math.pi * k / 14
        out.append(W.on_turned('carve', r_at, (x, y, 0), a, h * 0.55, [('rect', 0, 0, 2 * math.pi * r / 14 * 0.95, h * 0.28, dark), ('disc', 0, 0, 2 * math.pi * r / 14 * 0.38, h * 0.11, bark, 0, 360), ('disc', 0, 0, 0.004, 0.004, dark)], step=0.0002))
    # laced seam
    for k in range(int(h / 0.018)):
        z = 0.012 + k * 0.018
        out.append(W.on_turned('lace', r_at, (x, y, 0), -math.pi / 2 + 0.4, z, [('rect', (0.004 if k % 2 else -0.004), 0, 0.012, 0.004, inner)]))
    out.append(tk.arc('rim', (x, y, h), r - 0.002, 0, 360, 0.0025, inner, c, plane='xy', steps=28, segs=3))
    lid = [tk.lathe(name + '_lid', [(0.0, 0.0), (r - 0.005, 0.0), (r - 0.005, 0.018), (r + 0.003, 0.018), (r + 0.003, 0.026), (0.0, 0.026)], (x, y, h - 0.012), lid_w, c, segs=28, resample=0)]
    lid.append(tk.arc(name + '_handle', (x, y, h + 0.014), r * 0.6, 0, 180, 0.004, inner, c, plane='xz', steps=12, segs=4))
    K.part(name + '_lid', lid, kind='lid', hinge=(x, y + r, h), angle=100)
    K.inside(name, (x - r * 0.7, y - r * 0.7, 0.01), (x + r * 0.7, y + r * 0.7, h - 0.014), part=name + '_lid')
    return out
parts = tues('tuesok_large', -0.06, 0.02, 0.075, 0.22) + tues('tuesok_medium', 0.08, 0.0, 0.055, 0.15) + tues('tuesok_small', 0.02, -0.11, 0.04, 0.1)
tk.join(parts, 'tuesok')
K.finish()
