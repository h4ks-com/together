import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('kamenka')
M = tk.mat
c = tk.col('item')
random.seed(149)

# A kamenka: the banya stove: a squat black steel firebox with a cast-iron door and glass window (fire
# behind it), legs and a raised base of firebrick, topped by an open steel cage heaped with rounded grey
# gabbro-diabase stones that hold the heat; a stainless water tank on one side with a tap; the flue pipe rising
# from the back. Throw water on the stones to make steam.
steel = M('metal_steel_black', '#2A2827', rough=0.5, paint=0.08, scale=5)
iron = M('metal_cast_iron', '#2E2C2B', rough=0.55, paint=0.08, scale=5)
brick = M('ceramic_firebrick', '#B98A5E', rough=0.8, paint=0.08, scale=5)
mortar = M('ceramic_mortar', '#D8CDBA', rough=0.9, paint=0.04)
stones = [M('ceramic_gabbro_%d' % i, h, rough=0.7, paint=0.1, scale=6) for i, h in enumerate(('#4E4E52', '#6A6A6E', '#3E3E42', '#7A766E'))]
glass = M('glass_stove', '#2A1E18', rough=0.1, paint=0.02)
fire = M('lamp_fire', '#FF6A1E', rough=0.6, emit='#FF6A1E', emit_strength=3.5)
inox = M('metal_stainless', '#B9BDC0', rough=0.25, paint=0.04, scale=5)

Wd, D = 0.5, 0.6
BZ = 0.12
FB = 0.55
parts = [W.bevbox('base', -Wd / 2 - 0.08, -D / 2 - 0.05, 0.0, Wd / 2 + 0.08, D / 2 + 0.05, BZ, brick, bevel=0.004, segs=1)]
sh = []
for row in range(3):
    for k in range(6):
        sh.append(('rect', -0.3 + k * 0.12 + (0.06 if row % 2 else 0), 0.02 + row * 0.04, 0.003, 0.04, mortar))
    sh.append(('rect', 0, 0.04 * (row + 1), 0.66, 0.003, mortar))
parts.append(W.flat('base_mortar', (0, -D / 2 - 0.0502, 0), (1, 0, 0), (0, 0, 1), sh, c))
parts.append(W.bevbox('firebox', -Wd / 2, -D / 2, BZ, Wd / 2, D / 2, BZ + FB, steel, bevel=0.01, segs=2))
# door with window and the fire behind
dr = [W.bevbox('door', -0.15, -D / 2 - 0.02, BZ + 0.12, 0.15, -D / 2, BZ + 0.42, iron, bevel=0.006, segs=2)]
dr.append(W.flat('door_window', (0, -D / 2 - 0.0205, BZ + 0.28), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.2, 0.15, glass)], c))
dr.append(tk.rod('door_handle', (0.12, -D / 2 - 0.045, BZ + 0.24), (0.12, -D / 2 - 0.045, BZ + 0.33), 0.007, steel, c, segs=8))
for z in (BZ + 0.25, BZ + 0.32):
    dr.append(tk.rod('handle_post', (0.12, -D / 2 - 0.02, z), (0.12, -D / 2 - 0.045, z), 0.004, steel, c, segs=6))
K.part('door', dr, kind='door', hinge=(-0.15, -D / 2 - 0.01, 0), angle=100)
fl = []
for k in range(6):
    fl.append(tk.lathe('flame', [(0.0, 0.0), (0.025, 0.01), (0.02, 0.05), (0.0, 0.11 + 0.03 * (k % 2))], (-0.08 + k * 0.032, -D / 2 + 0.06, BZ + 0.16), fire, c, segs=8, resample=2))
K.piece('fire', fl)
K.mark('fire', (0, -D / 2 + 0.1, BZ + 0.22))
# the stone cage and the stones
CZ = BZ + FB
CH = 0.32
for sx in (-1, 1):
    for k in range(7):
        y = -D / 2 + 0.03 + k * (D - 0.06) / 6
        parts.append(tk.rod('cage_bar', (sx * (Wd / 2 - 0.01), y, CZ), (sx * (Wd / 2 - 0.01), y, CZ + CH), 0.007, steel, c, segs=6))
for sy in (-1, 1):
    for k in range(6):
        x = -Wd / 2 + 0.04 + k * (Wd - 0.08) / 5
        parts.append(tk.rod('cage_bar', (x, sy * (D / 2 - 0.01), CZ), (x, sy * (D / 2 - 0.01), CZ + CH), 0.007, steel, c, segs=6))
for z in (CZ + 0.1, CZ + CH):
    for sy in (-1, 1):
        parts.append(tk.rod('cage_rail', (-Wd / 2 + 0.01, sy * (D / 2 - 0.01), z), (Wd / 2 - 0.01, sy * (D / 2 - 0.01), z), 0.008, steel, c, segs=6))
    for sx in (-1, 1):
        parts.append(tk.rod('cage_rail', (sx * (Wd / 2 - 0.01), -D / 2 + 0.01, z), (sx * (Wd / 2 - 0.01), D / 2 - 0.01, z), 0.008, steel, c, segs=6))
for layer in range(5):
    n = 22 - layer * 2
    for k in range(n):
        x = random.uniform(-Wd / 2 + 0.06, Wd / 2 - 0.06) * (1 - 0.1 * layer)
        y = random.uniform(-D / 2 + 0.06, D / 2 - 0.06) * (1 - 0.1 * layer)
        r = random.uniform(0.04, 0.06)
        parts.append(tk.blob('stone', (x, y, CZ + 0.04 + layer * 0.07), (r, r * random.uniform(0.75, 1.0), r * 0.7), stones[random.randrange(4)], c, segs=10, rings=6))
K.mark('stones', (0, 0, CZ + CH + 0.02))
# water tank on the right side with a tap
TX = Wd / 2
parts.append(W.bevbox('tank', TX, -0.2, BZ + 0.05, TX + 0.18, 0.2, BZ + 0.6, inox, bevel=0.01, segs=2))
parts.append(W.bevbox('tank_lid', TX + 0.005, -0.195, BZ + 0.6, TX + 0.175, 0.195, BZ + 0.615, inox, bevel=0.004, segs=1))
parts.append(tk.rod('tap', (TX + 0.09, -0.2, BZ + 0.1), (TX + 0.09, -0.24, BZ + 0.1), 0.008, inox, c, segs=8))
parts.append(tk.rod('tap_spout', (TX + 0.09, -0.24, BZ + 0.1), (TX + 0.09, -0.245, BZ + 0.07), 0.006, inox, c, segs=8))
parts.append(tk.blob('tap_handle', (TX + 0.09, -0.225, BZ + 0.125), (0.015, 0.005, 0.006), iron, c, segs=8, rings=5))
K.mark('tap', (TX + 0.09, -0.245, BZ + 0.06))
# flue
parts.append(tk.lathe('flue', [(0.0, 0.0), (0.06, 0.0), (0.06, 0.6), (0.0, 0.6)], (0, D / 2 - 0.09, CZ), steel, c, segs=20, resample=0))
tk.join(parts, 'kamenka')
K.finish()
