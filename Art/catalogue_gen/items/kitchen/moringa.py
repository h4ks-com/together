import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('moringa')
M = tk.mat
c = tk.col('item')

# A moringa: an unglazed terracotta water jug that keeps water cool by sweating, round-bellied with a narrow
# neck, a little incised wavy line round the shoulder, a bottom slightly darker where it stands damp; its cup sits
# upside down over the neck as a lid. On a small round crocheted doily.
clay = M('ceramic_terracotta', '#B86A43', rough=0.8, paint=0.08, scale=5)
clay_dk = M('ceramic_terracotta_damp', '#8C4A2C', rough=0.7, paint=0.06)
line = M('ceramic_terracotta_incised', '#7C3E22', rough=0.8, paint=0.04)
doily = M('fabric_crochet_white', '#F1ECE0', rough=0.9, paint=0.04, scale=8)

prof = [(0.0, 0.0), (0.05, 0.0), (0.07, 0.015), (0.09, 0.06), (0.092, 0.1), (0.075, 0.15), (0.035, 0.18), (0.022, 0.2), (0.02, 0.215), (0.026, 0.222), (0.0, 0.222)]
parts = [tk.lathe('jug', prof, (0, 0, 0.003), clay, c, segs=36, resample=4)]
r_at = W.radius_fn([(r, z + 0.003) for r, z in prof])
for k in range(48):
    a = 2 * math.pi * k / 48
    parts.append(W.on_turned('wave', r_at, (0, 0, 0), a, 0.14 + 0.006 * math.sin(k * 1.2), [('disc', 0, 0, 0.007, 0.0012, line)]))
for k in range(24):
    a = 2 * math.pi * k / 24
    parts.append(W.on_turned('damp', r_at, (0, 0, 0), a, 0.025, [('disc', 0, 0, 0.016, 0.022, clay_dk)]))
cup = [tk.lathe('cup', [(0.0, 0.0), (0.033, 0.0), (0.04, 0.005), (0.036, 0.06), (0.03, 0.065), (0.0, 0.065)], (0, 0, 0.003 + 0.195), clay, c, segs=28, resample=3)]
K.piece('cup', cup)
sh = [('disc', 0, 0, 0.12, 0.12, doily)]
for k in range(16):
    a = 2 * math.pi * k / 16
    sh.append(('disc', math.cos(a) * 0.12, math.sin(a) * 0.12, 0.016, 0.016, doily))
sh.append(('ring', 0, 0, 0.1, 0.004, M('fabric_crochet_shadow', '#D9D2C2', rough=0.9)))
parts.append(W.flat('doily', (0, 0, 0.0005), (1, 0, 0), (0, 1, 0), sh, c))
tk.join(parts, 'moringa')
K.finish()
