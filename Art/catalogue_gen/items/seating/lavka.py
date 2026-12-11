import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lavka')
M = tk.mat
c = tk.col('item')
random.seed(97)

# A lavka: the long wide bench fixed along the wall of an izba: one thick adzed plank of pine, its front edge
# carved with a simple notched border (a 'opushka' hem), on three sturdy turned-and-squared legs and wall
# brackets at the back; worn pale where people sit, and a striped homespun runner (half-length) laid along it.
# Its back goes against the wall (+y).
wood = M('wood_pine_old', '#B98A56', rough=0.6, paint=0.08, scale=4)
wood_w = M('wood_pine_worn', '#D2A874', rough=0.55, paint=0.05)
dark = M('wood_pine_dark', '#7A5634', rough=0.6, paint=0.05)
r1 = M('fabric_homespun_red', '#A8302A', rough=0.9, paint=0.05, scale=6)
r2 = M('fabric_homespun_cream', '#E9DFC6', rough=0.9, paint=0.05, scale=6)
r3 = M('fabric_homespun_blue', '#2E4E7E', rough=0.9, paint=0.05, scale=6)

L, D, H = 2.0, 0.38, 0.46
T = 0.06
parts = [W.bevbox('seat', -L / 2, -D / 2, H - T, L / 2, D / 2, H, wood, bevel=0.008, segs=2)]
sh = [('rect', random.uniform(-0.6, 0.6), random.uniform(-0.15, 0.15), random.uniform(0.3, 1.0), random.uniform(0.002, 0.005), dark) for _ in range(10)]
for x in (-0.6, 0.0, 0.6):
    sh.append(('disc', x, -0.04, 0.2, 0.12, wood_w))
parts.append(W.flat('wear', (0, 0, H + 0.0004), (1, 0, 0), (0, 1, 0), sh, c))
# carved hem on the front edge
for k in range(40):
    x = -L / 2 + 0.025 + k * (L - 0.05) / 39
    parts.append(W.slab('notch', [(-0.018, 0.0), (0.018, 0.0), (0.0, -0.03)], (x, -D / 2 + 0.015, H - T), (1, 0, 0), (0, 0, 1), 0.015, wood, bev=0.002))
for x in (-L / 2 + 0.15, 0.0, L / 2 - 0.15):
    parts.append(tk.lathe('leg', [(0.0, 0.0), (0.035, 0.0), (0.032, 0.05), (0.04, 0.07), (0.03, 0.12), (0.03, 0.3), (0.038, 0.34), (0.034, H - T), (0.0, H - T)], (x, -0.04, 0.0), wood, c, segs=8, resample=2))
    parts.append(W.slab('wall_bracket', [(0.0, 0.0), (0.0, -0.2), (-0.2, 0.0)], (x - 0.02, D / 2, H - T), (0, -1, 0), (0, 0, 1), 0.04, wood, bev=0.003))
# runner
RL = 1.0
parts.append(W.bevbox('runner', -0.1 - RL / 2, -D / 2 + 0.02, H, -0.1 + RL / 2, D / 2 - 0.02, H + 0.004, r2, bevel=0.001, segs=1))
sh = []
for k in range(10):
    x = -RL / 2 + 0.05 + k * (RL - 0.1) / 9
    sh.append(('rect', x, 0, 0.02, D - 0.04, r1 if k % 3 else r3))
parts.append(W.flat('runner_stripes', (-0.1, 0, H + 0.0042), (1, 0, 0), (0, 1, 0), sh, c))
for k in range(3):
    K.mark('seat_%d' % (k + 1), ((k - 1) * 0.6, -0.02, H))
K.mark('lie_head', (L / 2 - 0.25, 0.0, H))
K.mark('lie_foot', (-L / 2 + 0.25, 0.0, H))
tk.join(parts, 'lavka')
K.finish()
