import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('wok')
M = tk.mat
c = tk.col('item')

# A carbon-steel wok: a deep round bowl seasoned black-bronze inside, hammered (a ring pattern of dimples), a long
# hollow steel handle with a wooden grip, a little helper handle on the far side; it sits on a wok ring.
steel = M('metal_wok_seasoned', '#3A332E', rough=0.45, paint=0.08, scale=5)
steel_in = M('metal_wok_patina', '#5A4535', rough=0.35, paint=0.1, scale=6)
wood = M('wood_wok_handle', '#8A5A34', rough=0.6, paint=0.05, scale=4)
iron = M('metal_iron_black', '#2E2C2B', rough=0.6, paint=0.05, scale=5)

R = 0.18
Z = 0.035
prof = [(0.0, Z), (0.06, Z + 0.004), (0.11, Z + 0.018), (0.15, Z + 0.045), (R, Z + 0.085), (R + 0.004, Z + 0.09)]
outer = [(r, z) for r, z in prof]
parts = [tk.lathe('wok', outer + [(R, Z + 0.092)] + [(r * 0.985, z + 0.003) for r, z in reversed(prof)], (0, 0, 0), steel, c, segs=56, resample=3, closed=True)]
# hammered rings inside
for k in range(4):
    r = 0.04 + k * 0.035
    z = Z + 0.004 + 0.085 * (r / R) ** 2 + 0.004
    n = 10 + k * 6
    for j in range(n):
        a = 2 * math.pi * j / n + k * 0.3
        parts.append(W.flat('dimple', (math.cos(a) * r, math.sin(a) * r, z), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.007, 0.007, steel_in)], c))
parts.append(W.flat('patina', (0, 0, Z + 0.006), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.06, 0.06, steel_in)], c))
# long handle: a steel tube riveted to the side, with a wooden grip
parts.append(tk.rod('handle_tube', (0, -R + 0.01, Z + 0.075), (0, -R - 0.12, Z + 0.1), 0.011, steel, c, segs=10))
parts.append(tk.lathe('grip', [(0.0, 0.0), (0.014, 0.0), (0.016, 0.02), (0.016, 0.18), (0.014, 0.2), (0.0, 0.2)], (0, -R - 0.12, Z + 0.1), wood, c, segs=14, axis='y', resample=2))
tk.rot(parts[-1], rx=180 - 7.5, pivot=(0, -R - 0.12, Z + 0.1))
for x in (-0.012, 0.012):
    parts.append(tk.blob('rivet', (x, -R + 0.006, Z + 0.075), (0.005, 0.004, 0.005), steel, c, segs=8, rings=4))
# helper handle
parts.append(tk.arc('helper', (0, R + 0.02, Z + 0.08), 0.03, 0, 180, 0.006, steel, c, plane='yz', steps=10, segs=6))
# the wok ring it sits in
parts.append(tk.lathe('ring', [(0.09, 0.0), (0.11, 0.0), (0.105, 0.035), (0.085, 0.035), (0.09, 0.0)], (0, 0, 0), iron, c, segs=32, resample=0, closed=True))
K.centre(0, 0)
K.inside('pan', (-0.1, -0.1, Z + 0.01), (0.1, 0.1, Z + 0.09))
K.mark('floor', (0, 0, Z + 0.006))      # what the kitchen cooks in: the bottom of the bowl and its rim
K.mark('rim', (R * 0.92, 0, Z + 0.088))
tk.join(parts, 'wok')
K.finish()
