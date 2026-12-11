import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('ginger_jar')
M = tk.mat
c = tk.col('item')

# A blue-and-white ginger jar: an ovoid body on a short foot, a domed cap of a lid; painted with prunus blossom on a
# "cracked ice" ground of deep cobalt (the classic pattern: white blossoms scattered on blue broken by fine white
# lines), the lid to match.
porc = M('ceramic_porcelain_white', '#F4F1EA', rough=0.2, paint=0.02, scale=6)
blue = M('ceramic_cobalt', '#25478F', rough=0.2, paint=0.04, scale=8)

prof = [(0.0, 0.0), (0.07, 0.0), (0.072, 0.012), (0.1, 0.05), (0.125, 0.11), (0.128, 0.15), (0.118, 0.19), (0.09, 0.22), (0.075, 0.228), (0.074, 0.235), (0.0, 0.235)]
parts = [tk.lathe('jar', prof, (0, 0, 0), blue, c, segs=48, resample=6)]
lid = [(0.0, 0.228), (0.082, 0.228), (0.083, 0.236), (0.078, 0.25), (0.06, 0.275), (0.03, 0.29), (0.022, 0.292), (0.02, 0.3), (0.012, 0.305), (0.0, 0.305)]
parts.append(tk.lathe('lid', lid, (0, 0, 0), blue, c, segs=48, resample=5))
r_at = W.radius_fn(prof)
lr_at = W.radius_fn(lid)
import random
random.seed(8)
# cracked ice: fine white lines; prunus: five-petalled white blossoms
for k in range(30):
    a = random.uniform(0, 2 * math.pi)
    z = random.uniform(0.03, 0.21)
    sh = [('rect', 0, 0, random.uniform(0.02, 0.05), 0.0012, porc), ('rect', 0.01, 0.006, 0.0012, random.uniform(0.015, 0.03), porc)]
    parts.append(W.on_turned('ice', r_at, (0, 0, 0), a, z, sh))
for k in range(16):
    a = random.uniform(0, 2 * math.pi)
    z = random.uniform(0.04, 0.2)
    parts.append(W.on_turned('prunus', r_at, (0, 0, 0), a, z, W.flower_flat(0, 0, random.uniform(0.014, 0.022), porc, blue, n=5)))
for k in range(6):
    a = 2 * math.pi * k / 6
    parts.append(W.on_turned('lid_prunus', lr_at, (0, 0, 0), a, 0.258, W.flower_flat(0, 0, 0.012, porc, blue, n=5)))
parts.append(tk.arc('foot_band', (0, 0, 0.012), 0.0725, 0, 360, 0.002, porc, c, plane='xy', steps=48, segs=4))
parts.append(tk.arc('lid_band', (0, 0, 0.234), 0.0835, 0, 360, 0.002, porc, c, plane='xy', steps=48, segs=4))

tk.join(parts, 'ginger_jar')
K.finish()
