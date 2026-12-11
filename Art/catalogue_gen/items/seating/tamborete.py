import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('tamborete')
M = tk.mat
c = tk.col('item')

# A Brazilian tamborete: a low country stool of heavy wood, four square legs splayed outwards, joined by rails
# just under the seat and stretchers lower down, the seat a hide of cowhide (brown and white, hair on) stretched
# over the frame and held down round its edge with domed brass nails.
wood = M('wood_peroba', '#7A4E2C', rough=0.6, paint=0.07, scale=3)
wood_dk = M('wood_peroba_dark', '#5E3B21', rough=0.6, paint=0.07, scale=3)
hide_w = M('fabric_cowhide_white', '#EFE6D6', rough=0.95, paint=0.06, scale=12)
hide_b = M('fabric_cowhide_brown', '#6B3E22', rough=0.95, paint=0.06, scale=12)
brass = M('metal_brass_nail', '#C9A24A', rough=0.35, paint=0.03, scale=6)

S, H = 0.17, 0.45        # half the seat's side, height
parts = []
# legs, splayed: square in section, lofted from a wider foot to the seat corner
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.loft('leg', [((sx * (S + 0.04), sy * (S + 0.04), 0.0), 0.021, 0.021), ((sx * (S + 0.02), sy * (S + 0.02), 0.2), 0.02, 0.02),
                                    ((sx * (S - 0.01), sy * (S - 0.01), H - 0.03), 0.019, 0.019)], wood, c, n=12, p=4.5))
# rails under the seat and stretchers lower down
for sx, sy, rx in ((0, -1, True), (0, 1, True), (-1, 0, False), (1, 0, False)):
    for z, inset, r in ((H - 0.06, -0.012, 0.014), (0.14, 0.028, 0.011)):
        if rx:
            parts.append(tk.rod('rail', (-(S + inset), sy * (S + inset), z), ((S + inset), sy * (S + inset), z), r, wood_dk if z < 0.3 else wood, c, segs=8))
        else:
            parts.append(tk.rod('rail', (sx * (S + inset), -(S + inset), z), (sx * (S + inset), (S + inset), z), r, wood_dk if z < 0.3 else wood, c, segs=8))
# the seat frame and the hide over it, domed a little, wrapping down over the edge
parts.append(W.bevbox('seat_frame', -S - 0.01, -S - 0.01, H - 0.05, S + 0.01, S + 0.01, H - 0.02, wood, bevel=0.006, segs=2))
parts.append(tk.soft('hide', -S - 0.016, -S - 0.016, H - 0.045, S + 0.016, S + 0.016, H, hide_w, c, r=0.012, puff=0.008, cuts=8))
random.seed(11)
patches = []
for k in range(6):
    x, y = random.uniform(-S + 0.03, S - 0.03), random.uniform(-S + 0.03, S - 0.03)
    patches.append(('disc', x, y, random.uniform(0.03, 0.07), random.uniform(0.025, 0.055), hide_b))
    patches.append(('disc', x + random.uniform(-0.03, 0.03), y + random.uniform(-0.03, 0.03), random.uniform(0.02, 0.04), random.uniform(0.02, 0.04), hide_b))
parts.append(W.flat('patches', (0, 0, H + 0.0012), (1, 0, 0), (0, 1, 0), patches, c))
# brass nails round the edge of the hide
for side in range(4):
    for k in range(9):
        t = -S + 0.02 + k * (2 * S - 0.04) / 8
        if side == 0: p = (t, -S - 0.017, H - 0.03)
        elif side == 1: p = (t, S + 0.017, H - 0.03)
        elif side == 2: p = (-S - 0.017, t, H - 0.03)
        else: p = (S + 0.017, t, H - 0.03)
        parts.append(tk.blob('nail', p, (0.0055, 0.0055, 0.0055), brass, c, segs=8, rings=5))

tk.join(parts, 'tamborete')
K.finish()
