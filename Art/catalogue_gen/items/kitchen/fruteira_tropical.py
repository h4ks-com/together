import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('fruteira_tropical')
M = tk.mat
c = tk.col('item')
random.seed(67)

# A fruteira on the table: a wide shallow bowl of turned wood (a dark rim, a lighter body) heaped with tropical
# fruit: a pineapple standing up with its crown, a papaya cut in half showing the orange flesh and black seeds,
# a whole papaya, two mangoes (green going red), a hand of short bananas-prata, passion fruit and a couple of
# limes. Each fruit can be taken.
wood = M('wood_bowl_light', '#B98A58', rough=0.45, paint=0.05, scale=4)
wood_dk = M('wood_bowl_rim', '#6E4428', rough=0.45, paint=0.05, scale=4)
pine = M('plant_pineapple', '#C9952E', rough=0.6, paint=0.07, scale=6)
pine_dk = M('plant_pineapple_eye', '#6E5222', rough=0.6, paint=0.04)
crown = M('plant_pineapple_crown', '#4E7A3A', rough=0.5, paint=0.06, scale=6)
papaya = M('plant_papaya_skin', '#E8A02E', rough=0.4, paint=0.06, scale=6)
papaya_g = M('plant_papaya_green', '#8AA83A', rough=0.4, paint=0.05)
flesh = M('plant_papaya_flesh', '#F2753A', rough=0.4, paint=0.04)
seed = M('plant_papaya_seed', '#1E1A16', rough=0.3, paint=0.03)
mango = M('plant_fruit_mango_green', '#7AA040', rough=0.35, paint=0.05, scale=6)
mango_r = M('plant_fruit_mango_blush', '#C8452E', rough=0.35, paint=0.04)
banana = M('plant_fruit_banana', '#E9C944', rough=0.4, paint=0.05, scale=6)
stalk = M('plant_banana_stalk', '#5E6E2E', rough=0.6, paint=0.05)
maracuja = M('plant_fruit_maracuja', '#D9C24A', rough=0.4, paint=0.07, scale=8)
lime = M('plant_fruit_lime', '#6EA537', rough=0.45, paint=0.05, scale=8)

parts = [tk.lathe('bowl', [(0.0, 0.0), (0.07, 0.0), (0.075, 0.01), (0.17, 0.05), (0.2, 0.075), (0.195, 0.08), (0.165, 0.058), (0.07, 0.02), (0.0, 0.02)], (0, 0, 0), wood, c, segs=48, resample=3)]
parts.append(tk.arc('rim', (0, 0, 0.078), 0.197, 0, 360, 0.005, wood_dk, c, plane='xy', steps=48, segs=5))
# pineapple
px, py = -0.06, 0.05
pa = [tk.blob('pineapple', (px, py, 0.115), (0.055, 0.055, 0.09), pine, c, segs=18, rings=12)]
for row in range(9):
    z = 0.04 + row * 0.019
    rr = 0.055 * math.sqrt(max(0.0, 1 - ((z - 0.115) / 0.09) ** 2))
    for k in range(10):
        a = 2 * math.pi * (k + 0.5 * (row % 2)) / 10
        pa.append(tk.blob('eye', (px + math.cos(a) * rr, py + math.sin(a) * rr, z), (0.005, 0.005, 0.005), pine_dk, c, segs=6, rings=4))
for k in range(16):
    a = 2 * math.pi * k / 16
    t = math.radians(15 + 25 * (k % 3))
    L = 0.08 + 0.04 * (k % 3)
    base = (px, py, 0.2)
    pa.append(K.sweep('crown_leaf', [base, (px + math.cos(a) * L * 0.5 * math.sin(t), py + math.sin(a) * L * 0.5 * math.sin(t), 0.2 + L * 0.6), (px + math.cos(a) * L * math.sin(t) * 1.2, py + math.sin(a) * L * math.sin(t) * 1.2, 0.2 + L * 0.95)], [0.012, 0.008, 0.001], [0.0015, 0.0015, 0.001], crown, c, n=5, resample=2))
K.piece('pineapple', pa)
# papaya halves and a whole one
hx, hy = 0.08, -0.06
ph = [tk.blob('papaya_half', (hx, hy, 0.05), (0.1, 0.05, 0.035), papaya, c, segs=18, rings=10)]
ph.append(W.flat('papaya_flesh', (hx, hy, 0.083), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.095, 0.045, flesh), ('disc', 0, 0, 0.06, 0.02, M('plant_papaya_cavity', '#E86A2E'))], c))
for k in range(26):
    ph.append(tk.blob('papaya_seed', (hx + random.uniform(-0.05, 0.05), hy + random.uniform(-0.015, 0.015), 0.085), (0.004, 0.004, 0.003), seed, c, segs=6, rings=4))
for o in ph:
    tk.rot(o, rx=0, pivot=(hx, hy, 0.05))
# cut the half: a box mask isn't available, so the half is a squashed blob with its cut face painted on top
K.piece('papaya_half', ph)
pw = [tk.blob('papaya', (0.1, 0.06, 0.08), (0.11, 0.055, 0.05), papaya, c, segs=18, rings=10)]
pw.append(tk.blob('papaya_green', (0.18, 0.07, 0.085), (0.04, 0.04, 0.035), papaya_g, c, segs=12, rings=8))
K.piece('papaya', pw)
for k, (x, y) in enumerate(((-0.13, -0.05), (-0.04, -0.12))):
    mg = [tk.blob('mango', (x, y, 0.06), (0.055, 0.04, 0.035), mango, c, segs=14, rings=10)]
    mg.append(tk.blob('mango_blush', (x + 0.02, y, 0.07), (0.035, 0.032, 0.028), mango_r, c, segs=12, rings=8))
    K.piece('mango_%d' % (k + 1), mg)
# bananas-prata over the rim
b = []
for k in range(6):
    a = (k - 2.5) * 0.15
    pts = []
    for j in range(7):
        t = j / 6
        pts.append((0.0 + math.sin(a) * 0.13 * t, 0.12 + math.cos(a) * 0.0 + 0.12 * t * 0.3, 0.15 - 0.08 * t * t + 0.03 * math.sin(math.pi * t)))
        pts[-1] = (pts[-1][0] - 0.05 + 0.01 * k, pts[-1][1], pts[-1][2])
    b.append(tk.tube_path('banana', pts, [0.008, 0.014, 0.017, 0.017, 0.015, 0.011, 0.005], banana, c, segs=6))
b.append(tk.rod('banana_crown', (-0.05, 0.12, 0.15), (-0.03, 0.11, 0.17), 0.012, stalk, c, segs=8))
K.piece('bananas', b)
for k, (x, y) in enumerate(((0.0, -0.02), (0.05, 0.02), (-0.12, 0.06))):
    K.piece('maracuja_%d' % (k + 1), [tk.blob('maracuja', (x, y, 0.1), (0.035, 0.032, 0.032), maracuja, c, segs=14, rings=10)])
for k, (x, y) in enumerate(((0.15, -0.0), (0.13, 0.03))):
    K.piece('lime_%d' % (k + 1), [tk.blob('lime', (x, y, 0.07), (0.025, 0.022, 0.022), lime, c, segs=12, rings=8)])
tk.join(parts, 'fruteira_tropical')
K.finish()
