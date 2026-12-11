import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('incense_burner_ding')
M = tk.mat
c = tk.col('item')

# A bronze ding incense burner: a round bellied bowl on three cabriole legs ending in animal paws, two upright loop
# handles on the rim, a band of taotie scroll in low relief round the belly, a pierced domed lid with a lion on top;
# a wisp of smoke curling up from it, and incense sticks standing in the ash.
bronze = M('metal_bronze_patina', '#7A5A2E', rough=0.45, paint=0.08, scale=5)
bronze_lt = M('metal_bronze_worn', '#A8823F', rough=0.35, paint=0.06, scale=5)
verd = M('metal_bronze_verdigris', '#4F8A74', rough=0.6, paint=0.08, scale=6)
smoke = M('paint_smoke_grey', '#C9C6C2', rough=1.0, paint=0.05, scale=4)
stick = M('wood_incense_stick', '#8C3B2A', rough=0.8, paint=0.04)

prof = [(0.0, 0.07), (0.05, 0.07), (0.08, 0.08), (0.1, 0.11), (0.105, 0.14), (0.098, 0.165), (0.09, 0.175), (0.095, 0.18), (0.0, 0.18)]
parts = [tk.lathe('bowl', prof, (0, 0, 0), bronze, c, segs=40, resample=5)]
r_at = W.radius_fn(prof)
for k in range(3):
    a = 2 * math.pi * k / 3 + math.pi / 2
    ca, sa = math.cos(a), math.sin(a)
    parts.append(tk.tube_path('leg', tk.densify([(ca * 0.06, sa * 0.06, 0.09), (ca * 0.085, sa * 0.085, 0.06), (ca * 0.075, sa * 0.075, 0.025), (ca * 0.085, sa * 0.085, 0.004)], 3),
                              [0.016, 0.015, 0.013, 0.011, 0.01, 0.01, 0.011, 0.012, 0.013, 0.014], bronze, c, segs=10))
    parts.append(tk.blob('paw', (ca * 0.09, sa * 0.09, 0.008), (0.016, 0.016, 0.009), bronze_lt, c, segs=10, rings=6))
for s in (-1, 1):
    parts.append(tk.tube_path('handle', [(s * 0.085, -0.03, 0.18), (s * 0.09, -0.03, 0.23), (s * 0.09, 0.03, 0.23), (s * 0.085, 0.03, 0.18)], 0.007, bronze, c, segs=8))
for k in range(10):
    a = 2 * math.pi * k / 10
    parts.append(W.on_turned('taotie', r_at, (0, 0, 0), a, 0.14, [('disc', 0, 0, 0.016, 0.011, bronze_lt), ('disc', -0.006, 0.002, 0.004, 0.004, bronze), ('disc', 0.006, 0.002, 0.004, 0.004, bronze)]))
for k in range(14):
    a = 2 * math.pi * k / 14 + 0.3
    parts.append(W.on_turned('verdigris', r_at, (0, 0, 0), a, 0.1 + 0.01 * (k % 3), [('disc', 0, 0, 0.01, 0.006, verd)]))
# the lid, pierced (dark openings), and a lion knob
parts.append(tk.lathe('lid', [(0.0, 0.18), (0.092, 0.18), (0.09, 0.19), (0.07, 0.215), (0.04, 0.232), (0.0, 0.236)], (0, 0, 0), bronze, c, segs=40, resample=4))
lr = W.radius_fn([(0.092, 0.18), (0.09, 0.19), (0.07, 0.215), (0.04, 0.232), (0.0, 0.236)])
for k in range(8):
    a = 2 * math.pi * k / 8
    parts.append(W.on_turned('hole', lr, (0, 0, 0), a, 0.2, [('disc', 0, 0, 0.008, 0.012, M('metal_bronze_dark', '#2C1E10', rough=0.7))]))
parts.append(tk.blob('lion_body', (0, 0, 0.25), (0.022, 0.032, 0.018), bronze_lt, c, segs=12, rings=8))
parts.append(tk.blob('lion_head', (0, -0.03, 0.268), (0.017, 0.016, 0.017), bronze_lt, c, segs=12, rings=8))
# incense sticks and smoke
for k, (x, y) in enumerate(((0.012, 0.006), (-0.01, 0.01), (0.0, -0.012))):
    parts.append(tk.rod('stick', (x, y, 0.18), (x * 2, y * 2, 0.33 + 0.01 * k), 0.0015, stick, c, segs=4))
sm = [(0.0, 0.0, 0.34), (0.01, 0.005, 0.38), (-0.01, 0.0, 0.42), (0.012, -0.005, 0.47), (0.0, 0.01, 0.53)]
parts.append(tk.tube_path('smoke', tk.densify(sm, 4), [0.002 + 0.0007 * i for i in range(17)], smoke, c, segs=6))
tk.join(parts, 'incense_burner_ding')
K.finish()
