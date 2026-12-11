import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('cuscuzeira')
M = tk.mat
c = tk.col('item')

# A cuscuzeira for the Northeastern cuscuz de milho: a white enamelled pot with a blue rim, the water pot below
# with two little side handles, the perforated steaming tray (a disc full of holes) sitting in its waist, the
# upper body where the moistened flocão sits, and a domed lid with a knob; a few chips in the enamel showing dark
# steel. It cooks on the hob; the lid and tray come out.
enamel = M('metal_enamel_white', '#F1EFEA', rough=0.25, paint=0.04, scale=5)
blue = M('metal_enamel_blue', '#2D4E8C', rough=0.25, paint=0.03)
chip = M('metal_enamel_chip', '#2A2A2C', rough=0.5, paint=0.03)
alu = M('metal_aluminium_brushed', '#B9BEC2', rough=0.3, paint=0.06, scale=6)

prof = [(0.0, 0.0), (0.075, 0.0), (0.085, 0.01), (0.09, 0.06), (0.08, 0.085), (0.085, 0.095), (0.09, 0.17), (0.092, 0.175)]
parts = [tk.lathe('body', prof + [(0.088, 0.175), (0.084, 0.1), (0.0, 0.01)], (0, 0, 0), enamel, c, segs=36, resample=3)]
r_at = W.radius_fn(prof)
parts.append(tk.arc('rim', (0, 0, 0.175), 0.09, 0, 360, 0.0035, blue, c, plane='xy', steps=36, segs=5))
parts.append(tk.arc('waist_band', (0, 0, 0.088), 0.083, 0, 360, 0.003, blue, c, plane='xy', steps=36, segs=5))
import random
random.seed(3)
for k in range(5):
    parts.append(W.on_turned('chip', r_at, (0, 0, 0), random.uniform(0, 6.28), random.uniform(0.02, 0.16), [('disc', 0, 0, random.uniform(0.003, 0.007), random.uniform(0.002, 0.005), chip)]))
for s in (-1, 1):
    parts.append(tk.arc('handle', (s * 0.1, 0, 0.13), 0.018, -90 if s > 0 else 90, 90 if s > 0 else 270, 0.004, blue, c, plane='xz', steps=10, segs=6))
tray = [tk.lathe('tray', [(0.0, 0.0), (0.082, 0.0), (0.082, 0.004), (0.0, 0.004)], (0, 0, 0.092), alu, c, segs=36, resample=0)]
sh = []
for ring in range(1, 6):
    n = 6 * ring
    for k in range(n):
        a = 2 * math.pi * k / n
        sh.append(('disc', math.cos(a) * ring * 0.014, math.sin(a) * ring * 0.014, 0.0025, 0.0025, chip))
tray.append(W.flat('tray_holes', (0, 0, 0.0962), (1, 0, 0), (0, 1, 0), sh, c))
K.piece('tray', tray)
lid = [tk.lathe('lid', [(0.0, 0.0), (0.095, 0.0), (0.094, 0.008), (0.07, 0.03), (0.02, 0.042), (0.016, 0.044), (0.02, 0.06), (0.0, 0.062)], (0, 0, 0.175), enamel, c, segs=36, resample=3)]
lid.append(tk.arc('lid_rim', (0, 0, 0.176), 0.095, 0, 360, 0.003, blue, c, plane='xy', steps=36, segs=4))
K.part('lid', lid, kind='lid', hinge=(0, 0.095, 0.175), angle=95)
K.inside('pot', (-0.06, -0.06, 0.1), (0.06, 0.06, 0.17), part='lid')
K.mark('floor', (0, 0, 0.098))
K.mark('rim', (0.086, 0, 0.174))
tk.join(parts, 'cuscuzeira')
K.finish()
