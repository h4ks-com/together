import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fire_pit')
M = tk.mat
c = tk.col('item')
stone = M('stone_fire_pit', '#C6BDB0', rough=0.9, paint=0.06, scale=4)
rim = M('stone_fire_pit_rim', '#B5ABA0', rough=0.9, paint=0.06, scale=4)
coal = M('stone_fire_coal', '#3A3230', rough=0.9, paint=0.05, scale=8)
wood = M('wood_fire_log', '#8C6446', rough=0.85, paint=0.06, scale=6)
flame = M('lamp_fire_flame', '#FFB04D', paint=0.05, emit='#FF8A2E', emit_strength=3.0)
ember = M('lamp_fire_ember', '#FFD27A', paint=0.05, emit='#FFC24A', emit_strength=2.0)
parts = []
# a round stone bowl with a rolled rim and a sunken, coal-filled hearth
parts.append(tk.lathe('bowl', [(0.0, 0.0), (0.26, 0.0), (0.36, 0.06), (0.42, 0.18), (0.45, 0.28), (0.45, 0.31), (0.0, 0.31)],
                      (0, 0, 0), stone, c, segs=56, smooth_angle=50))
parts.append(tk.lathe('rim', [(0.0, 0.0), (0.45, 0.0), (0.465, 0.015), (0.455, 0.035), (0.44, 0.035), (0.0, 0.035)], (0, 0, 0.29), rim, c, segs=56, resample=0))
parts.append(tk.lathe('coal', [(0.0, 0.0), (0.36, 0.0), (0.37, 0.01), (0.0, 0.01)], (0, 0, 0.305), coal, c, segs=48, resample=0))
# logs crossing the hearth, with embers
for ang in (0, 60, 120):
    a = math.radians(ang)
    cx, cy = math.cos(a), math.sin(a)
    parts.append(tk.rod('log', (-0.3 * cx, -0.3 * cy, 0.33), (0.3 * cx, 0.3 * cy, 0.33), 0.045, wood, c, segs=10))
# flames: a cluster of teardrops over the logs, glowing
for i in range(9):
    a = i * 2 * math.pi / 9
    r = 0.12 + 0.04 * (i % 3)
    x, y = math.cos(a) * r, math.sin(a) * r
    h = 0.12 + 0.04 * (i % 2)
    parts.append(tk.blob('flame', (x, y, 0.36 + h * 0.5), (0.05, 0.05, h), flame if i % 3 else ember, c, segs=8, rings=6))
parts.append(tk.blob('flame_tip', (0.0, 0.0, 0.55), (0.06, 0.06, 0.12), flame, c, segs=8, rings=6))
K.finish()
