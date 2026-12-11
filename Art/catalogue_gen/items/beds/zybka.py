import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('zybka')
M = tk.mat
c = tk.col('item')

# A zybka: the traditional hanging cradle of the izba: an oval box of bent bast (lime bark) on a wooden
# bottom, its sides painted with a band of flowers, hung on four ropes from a springy birch pole (the ochep)
# that runs from a ring in the ceiling beam; a little patchwork quilt and a pillow inside, a canopy cloth thrown
# over one end, and a ribbon loop at the foot to rock it by. The top of the pole hook is the top.
bast = M('wood_lime_bast', '#D2AE7A', rough=0.6, paint=0.06, scale=5)
bast_dk = M('wood_bast_seam', '#9A7A4E', rough=0.6, paint=0.05)
red = M('paint_folk_red', '#C8202A', rough=0.5, paint=0.04)
green = M('paint_folk_green', '#2E8A3A', rough=0.5, paint=0.04)
yellow = M('paint_folk_yellow', '#E6B83A', rough=0.5, paint=0.04)
rope = M('fabric_rope', '#C9B48A', rough=0.85, paint=0.05, scale=8)
pole = M('wood_birch_pole', '#D2B48A', rough=0.55, paint=0.06, scale=4)
bark = M('wood_birch_bark', '#EDE8DC', rough=0.7, paint=0.06)
quilt = [M('fabric_patch_%d' % i, h, rough=0.85, paint=0.05) for i, h in enumerate(('#C8202A', '#2E4E9E', '#E6B83A', '#F1E9D6', '#2E8A3A'))]
pillow = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)
canopy = M('fabric_chintz_canopy', '#E9DCC0', rough=0.85, paint=0.04, scale=6)
iron = M('metal_iron_black', '#2E2C2B', rough=0.6, paint=0.05)

A, B = 0.42, 0.24     # half-length, half-width of the oval
HB = 0.24
Z0 = 0.35             # cradle bottom above the floor
parts = []
prof = [(1.0, 0.0), (1.02, HB)]
# the oval box: an elliptical ring built as a lathe scaled in y
box = tk.lathe('box', [(A - 0.008, 0.0), (A, 0.0), (A + 0.01, HB), (A + 0.002, HB)], (0, 0, Z0), bast, c, segs=48, resample=0, closed=True)
for v in box.data.vertices:
    v.co.y *= B / A
parts.append(box)
bottom = tk.lathe('bottom', [(0.0, 0.0), (A - 0.004, 0.0), (A - 0.004, 0.015), (0.0, 0.015)], (0, 0, Z0), pole, c, segs=48, resample=0)
for v in bottom.data.vertices:
    v.co.y *= B / A
parts.append(bottom)
for k in range(40):
    a = 2 * math.pi * k / 40
    x, y = math.cos(a) * (A + 0.006), math.sin(a) * (B + 0.006)
    nx, ny = math.cos(a) / A, math.sin(a) / B
    ln = math.hypot(nx, ny)
    nx, ny = nx / ln, ny / ln
    right = (-ny, nx, 0)
    sh = [('rect', 0, 0, 0.07, 0.07, yellow)]
    if k % 2 == 0:
        sh += W.flower_flat(0, 0, 0.025, red, yellow, n=5)
    else:
        sh += [('disc', -0.012, 0.0, 0.016, 0.006, green), ('disc', 0.012, 0.0, 0.016, 0.006, green)]
    parts.append(W.flat('band', (x + nx * 0.001, y + ny * 0.001, Z0 + HB * 0.55), right, (0, 0, 1), sh, c))
for z in (Z0 + 0.01, Z0 + HB - 0.01):
    ring = tk.arc('rim', (0, 0, z), A + 0.006, 0, 360, 0.006, bast_dk, c, plane='xy', steps=48, segs=5)
    for v in ring.data.vertices:
        v.co.y = v.co.y * B / A
    parts.append(ring)
# bedding
patches = []
for i in range(6):
    for j in range(4):
        patches.append(('rect', -A * 0.55 + i * 0.1, -B * 0.5 + j * 0.09 + 0.045, 0.098, 0.088, quilt[(i + j * 2) % 5]))
parts.append(W.bevbox('mattress', -A + 0.04, -B + 0.04, Z0 + 0.015, A - 0.04, B - 0.04, Z0 + 0.08, pillow, bevel=0.02, segs=3))
parts.append(W.flat('quilt', (-0.05, 0, Z0 + 0.1), (1, 0, 0), (0, 1, 0), patches, c))
parts.append(W.bevbox('quilt_body', -A + 0.06, -B + 0.05, Z0 + 0.08, A - 0.15, B - 0.05, Z0 + 0.0995, quilt[3], bevel=0.008, segs=2))
parts.append(tk.blob('pillow', (A - 0.11, 0, Z0 + 0.1), (0.08, 0.15, 0.035), pillow, c, segs=14, rings=8))
# canopy cloth over the head end
cp = [(A - 0.02, -B - 0.02, Z0 + HB), (A - 0.05, -B * 0.6, Z0 + HB + 0.18), (A - 0.06, 0.0, Z0 + HB + 0.22), (A - 0.05, B * 0.6, Z0 + HB + 0.18), (A - 0.02, B + 0.02, Z0 + HB)]
parts.append(K.sweep('canopy', tk.densify(cp, 3), [0.22] * 13, [0.003] * 13, canopy, c, n=4, resample=1))
# four ropes up to the pole's end, and the pole up to the ceiling ring
PZ = Z0 + 1.05
for sx in (-1, 1):
    for sy in (-1, 1):
        a = (sx * A * 0.85, sy * B * 0.85, Z0 + HB)
        parts.append(tk.rod('rope', a, (sx * 0.02, 0.0, PZ), 0.005, rope, c, segs=6))
parts.append(tk.tube_path('ochep', [(0.0, 0.0, PZ), (-0.4, 0.0, PZ + 0.06), (-0.9, 0.0, PZ + 0.1)], [0.022, 0.026, 0.03], pole, c, segs=10))
for k in range(10):
    x = -0.1 - k * 0.08
    parts.append(W.flat('pole_bark', (x, -0.026, PZ + 0.06 * (-x / 0.4) * 0.8), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.02, 0.006, M('paint_bark_mark', '#2A2420'))], c))
parts.append(tk.arc('ceiling_ring', (-0.55, 0.0, PZ + 0.12), 0.035, 0, 360, 0.005, iron, c, plane='xz', steps=14, segs=5))
parts.append(tk.rod('ceiling_hook', (-0.55, 0.0, PZ + 0.155), (-0.55, 0.0, PZ + 0.3), 0.005, iron, c, segs=6))
# ribbon loop at the foot for rocking
parts.append(tk.tube_path('rock_loop', [(-A, 0.0, Z0 + HB * 0.4), (-A - 0.08, 0.0, Z0 + 0.0), (-A - 0.12, 0.0, Z0 - 0.15), (-A - 0.1, 0.03, Z0 - 0.22)], 0.004, red, c, segs=5))
K.mark('lie_head', (A - 0.1, 0, Z0 + 0.1))
K.mark('lie_foot', (-A + 0.1, 0, Z0 + 0.1))
K.mark('swing', (0.0, 0.0, PZ))
parts.append(W.floor_anchor('anchor', rope))
tk.join(parts, 'zybka')
K.finish()
