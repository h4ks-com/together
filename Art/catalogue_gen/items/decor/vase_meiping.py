import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('vase_meiping')
M = tk.mat
c = tk.col('item')

# A meiping ("plum vase"): high broad shoulders, a body tapering to a narrow foot, a tiny lipped mouth made to hold
# a single branch of plum blossom; painted in cobalt with a band of ruyi heads on the shoulder, a dragon among
# clouds on the body (here peonies and scrolling leaves), and upright petals round the foot. In it, a plum branch.
porc = M('ceramic_porcelain_white', '#F4F1EA', rough=0.2, paint=0.02, scale=6)
blue = M('ceramic_cobalt', '#25478F', rough=0.2, paint=0.04, scale=8)
blue_lt = M('ceramic_cobalt_wash', '#6C8CC8', rough=0.2, paint=0.04, scale=8)
bark = M('wood_plum_branch', '#4A3326', rough=0.8, paint=0.06, scale=6)
bloss = M('plant_plum_blossom', '#F2B6C2', rough=0.7, paint=0.04, scale=6)
bud = M('plant_plum_bud', '#C9496A', rough=0.7, paint=0.04, scale=6)

prof = [(0.0, 0.0), (0.06, 0.0), (0.062, 0.01), (0.07, 0.06), (0.09, 0.15), (0.115, 0.25), (0.125, 0.3), (0.12, 0.33), (0.09, 0.36),
        (0.035, 0.38), (0.025, 0.39), (0.032, 0.4), (0.028, 0.41), (0.02, 0.41), (0.0, 0.405)]
parts = [tk.lathe('vase', prof, (0, 0, 0), porc, c, segs=48, resample=6)]
r_at = W.radius_fn(prof)
for k in range(12):
    a = 2 * math.pi * k / 12
    parts.append(W.on_turned('ruyi', r_at, (0, 0, 0), a, 0.335, [('disc', 0, 0, 0.018, 0.014, blue), ('disc', 0, -0.003, 0.011, 0.008, porc), ('disc', 0, 0.004, 0.006, 0.005, blue)]))
    parts.append(W.on_turned('petal', r_at, (0, 0, 0), a + math.pi / 12, 0.045, [('disc', 0, 0, 0.01, 0.024, blue), ('disc', 0, 0.004, 0.006, 0.016, blue_lt)]))
for k in range(5):
    a = 2 * math.pi * k / 5
    parts.append(W.on_turned('peony', r_at, (0, 0, 0), a, 0.19 + 0.03 * (k % 2), W.flower_flat(0, 0, 0.035, blue_lt, blue, n=7) +
                             [('disc', 0.045, 0.02, 0.025, 0.009, blue), ('disc', -0.045, -0.015, 0.025, 0.009, blue)]))
for z in (0.3, 0.07):
    parts.append(tk.arc('band', (0, 0, z), r_at(z) + 0.0007, 0, 360, 0.0022, blue, c, plane='xy', steps=64, segs=5))
# the plum branch: a crooked stem with side twigs, blossoms and buds
random.seed(3)
stem = [(0.0, 0.0, 0.38), (0.01, 0.0, 0.46), (-0.02, 0.01, 0.54), (0.03, -0.01, 0.6), (0.08, 0.0, 0.66)]
parts.append(tk.tube_path('stem', tk.densify(stem, 3), [0.008, 0.007, 0.006, 0.006, 0.005, 0.005, 0.004, 0.004, 0.004, 0.003, 0.003, 0.003, 0.003], bark, c, segs=6))
twigs = [((-0.02, 0.01, 0.54), (-0.09, 0.02, 0.6)), ((0.01, 0.0, 0.47), (0.08, -0.02, 0.5)), ((0.03, -0.01, 0.6), (0.0, -0.03, 0.68))]
for a, b in twigs:
    parts.append(tk.rod('twig', a, b, 0.003, bark, c, segs=5))
pts = [stem[2], stem[3], stem[4]] + [b for a, b in twigs]
for p in pts:
    for k in range(3):
        q = (p[0] + random.uniform(-0.02, 0.02), p[1] + random.uniform(-0.02, 0.02), p[2] + random.uniform(-0.02, 0.01))
        for j in range(5):
            ang = 2 * math.pi * j / 5
            parts.append(tk.blob('petal', (q[0] + math.cos(ang) * 0.006, q[1] + math.sin(ang) * 0.006, q[2]), (0.006, 0.006, 0.002), bloss, c, segs=6, rings=4))
        parts.append(tk.blob('centre', q, (0.003, 0.003, 0.003), bud, c, segs=6, rings=4))
    parts.append(tk.blob('bud', (p[0] + 0.012, p[1], p[2] + 0.015), (0.004, 0.004, 0.005), bud, c, segs=6, rings=4))

tk.join(parts, 'vase_meiping')
K.finish()
