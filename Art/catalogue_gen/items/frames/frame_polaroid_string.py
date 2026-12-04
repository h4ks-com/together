import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_polaroid_string')
M = tk.mat
c = tk.col('item')
random.seed(4)

cord = M('fabric_cord_cream', '#EFE3CC', paint=0.03, scale=8)
paper = M('paper_polaroid', '#FBF8F1', paint=0.02)
peg = M('wood_peg', '#DDB58A', scale=3)
hook = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

# a string between two wall hooks, sagging a little
Z = 0.92
span = 0.5
sag = 0.05
pts = []
for k in range(21):
    t = k / 20
    x = -span + 2 * span * t
    pts.append((x, 0.0, Z - sag * math.sin(math.pi * t)))
tk.tube_path('string', pts, 0.003, cord, c, segs=6)
for x in (-span - 0.02, span + 0.02):
    tk.arc('hook', (x, 0.0, Z + 0.03), 0.02, 180, 360, 0.004, hook, c, plane='xz', steps=10, segs=6)
    tk.rod('hook_post', (x, 0.0, Z), (x, 0.0, Z + 0.03), 0.004, hook, c, segs=6)

# five polaroids, each clipped to the string with a peg and hanging at a small angle
for k, xc in enumerate((-0.4, -0.2, 0.0, 0.2, 0.4)):
    t = (xc + span) / (2 * span)
    sz = Z - sag * math.sin(math.pi * t)
    # the card, a box about 11 by 13 cm, 4 mm thick, hanging below the peg (kept square to the front so the photo quad sits flat on it)
    cw, ch, ct = 0.11, 0.135, 0.004
    top = sz - 0.012
    card = tk.box('card_%d' % k, xc - cw / 2, -ct / 2, top - ch, xc + cw / 2, ct / 2, top, paper, c, bevel=0.002, segs=2)
    # the photo area: a flat quad on the card's front face, facing -y
    qx, qz = xc, top - ch / 2 + 0.012
    tk.flat('photo_%d' % k, (qx, -ct / 2 - 0.0008, qz), (1, 0, 0), (0, 0, 1),
            [('rect', 0, 0, cw - 0.02, ch - 0.04, photo)], c)
    # the clothes peg clipping the card to the string
    tk.box('peg_%d' % k, xc - 0.008, -0.006, sz - 0.02, xc + 0.008, 0.006, sz + 0.008, peg, c, bevel=0.002, segs=2)

K.finish()
