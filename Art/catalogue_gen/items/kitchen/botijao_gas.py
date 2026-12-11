import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('botijao_gas')
M = tk.mat
c = tk.col('item')

# A Brazilian P13 botijão (13 kg butane): a squat welded steel cylinder with domed top and bottom, painted
# (a well-worn blue, scuffed to bare steel in places), a horizontal weld seam round its middle; a pressed-steel
# collar round the valve with two big hand-holes (the carrying handle), a foot ring at the bottom; the brass valve,
# the regulator screwed onto it (grey body, the round dial), and the clear hose with its yellow stripe running off
# along the floor towards the cooker, ending in a hose clamp. Stamped lettering on the collar.
paint = M('paint_botijao_blue', '#2F5C9A', rough=0.45, paint=0.08, scale=5)
scuff = M('metal_steel_scuff', '#8C9196', rough=0.5, paint=0.05)
steel = M('metal_steel_collar', '#3C6AA8', rough=0.45, paint=0.08, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
reg = M('metal_regulator_grey', '#9AA0A4', rough=0.4, paint=0.05, scale=5)
dial = M('plastic_regulator_dial', '#E8E6E0', rough=0.3, paint=0.03)
hose = M('plastic_hose_clear', '#D9D4BC', rough=0.25, paint=0.03)
stripe = M('plastic_hose_stripe', '#E9C022', rough=0.3, paint=0.02)
dark = M('paint_stamp_dark', '#1E2E4A', rough=0.6, paint=0.02)

R = 0.18
prof = [(0.0, 0.05), (0.1, 0.05), (0.15, 0.065), (0.175, 0.09), (R, 0.12), (R, 0.27), (0.175, 0.3), (0.15, 0.325), (0.1, 0.345), (0.03, 0.352), (0.0, 0.352)]
parts = [tk.lathe('cylinder', prof, (0, 0, 0), paint, c, segs=48, resample=4)]
r_at = W.radius_fn(prof)
parts.append(tk.arc('seam', (0, 0, 0.2), R + 0.001, 0, 360, 0.003, paint, c, plane='xy', steps=48, segs=5))
# scuffs
import random
random.seed(13)
for k in range(18):
    a = random.uniform(0, 6.28)
    z = random.uniform(0.11, 0.29)
    parts.append(W.on_turned('scuff', r_at, (0, 0, 0), a, z, [('disc', 0, 0, random.uniform(0.006, 0.02), random.uniform(0.002, 0.006), scuff)]))
# foot ring
parts.append(tk.lathe('foot', [(0.12, 0.0), (0.135, 0.0), (0.14, 0.06), (0.125, 0.07), (0.12, 0.0)], (0, 0, 0), steel, c, segs=48, resample=0, closed=True))
# collar with two hand-holes (the solid parts are four curved strips: two lower uprights and the upper rim)
CZ0, CZ1, CR = 0.33, 0.45, 0.1
parts.append(tk.lathe('collar_base', [(CR - 0.004, CZ0 - 0.005), (CR + 0.003, CZ0 - 0.005), (CR + 0.003, CZ0 + 0.02), (CR - 0.004, CZ0 + 0.02)], (0, 0, 0), steel, c, segs=40, resample=0, closed=True))
parts.append(tk.lathe('collar_rim', [(CR - 0.004, CZ1 - 0.025), (CR + 0.003, CZ1 - 0.025), (CR + 0.006, CZ1), (CR - 0.002, CZ1), (CR - 0.004, CZ1 - 0.025)], (0, 0, 0), steel, c, segs=40, resample=0, closed=True))
for k in range(4):
    a0 = k * 90 + (25 if k % 2 == 0 else 10)
    span = 40 if k % 2 == 0 else 70
    for j in range(8):
        a = math.radians(a0 + span * j / 7)
        parts.append(tk.rod('collar_web', (math.cos(a) * CR, math.sin(a) * CR, CZ0 + 0.02), (math.cos(a) * CR, math.sin(a) * CR, CZ1 - 0.025), 0.0035, steel, c, segs=4))
for z in (CZ0 + 0.02, CZ1 - 0.025):
    for k in range(2):
        a0 = math.radians(-35 + 180 * k)
        parts.append(tk.arc('hole_edge', (0, 0, z), CR, math.degrees(a0), math.degrees(a0) + 70, 0.004, steel, c, plane='xy', steps=10, segs=4))
parts.append(W.on_turned('stamp', lambda z: CR + 0.0, (0, 0, 0), math.radians(90 + 0), CZ0 + 0.008, [('rect', 0, 0, 0.06, 0.008, dark)]))
parts.append(W.glyphs('stamp_txt', 'P13', (0, -CR - 0.0045, CZ1 - 0.012), (1, 0, 0), (0, 0, 1), 0.014, dark, depth=0.0, font='sans'))
# valve, regulator, hose
parts.append(tk.lathe('valve', [(0.0, 0.0), (0.022, 0.0), (0.022, 0.012), (0.016, 0.016), (0.014, 0.05), (0.0, 0.05)], (0, 0, 0.35), brass, c, segs=16, resample=0))
RZ = 0.41
parts.append(tk.lathe('reg_nut', [(0.0, 0.0), (0.022, 0.0), (0.022, 0.016), (0.0, 0.016)], (0, 0, 0.395), reg, c, segs=6, resample=0))
parts.append(tk.lathe('reg_body', [(0.0, 0.0), (0.04, 0.0), (0.045, 0.01), (0.042, 0.03), (0.0, 0.032)], (0, 0, RZ), reg, c, segs=28, resample=2))
parts.append(tk.lathe('reg_dial', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.015), (0.0, 0.015)], (0, -0.056, RZ + 0.018), reg, c, segs=18, axis='y', resample=0))
parts.append(W.flat('dial_face', (0, -0.0565, RZ + 0.018), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.014, 0.014, dial), ('rect', 0.004, 0.003, 0.009, 0.0015, dark)], c))
parts.append(tk.rod('outlet', (0.04, 0, RZ + 0.012), (0.07, 0, RZ + 0.012), 0.006, brass, c, segs=8))
hp = [(0.07, 0, RZ + 0.012), (0.11, 0, RZ), (0.18, 0.0, 0.3), (0.22, 0.02, 0.1), (0.25, 0.05, 0.012), (0.33, 0.08, 0.01), (0.42, 0.06, 0.01)]
hp = tk.densify(hp, 3)
parts.append(tk.tube_path('hose', hp, 0.0065, hose, c, segs=10))
parts.append(tk.tube_path('hose_stripe', [(x, y - 0.0062, z + 0.0015) for x, y, z in hp], 0.0012, stripe, c, segs=4))
parts.append(tk.lathe('clamp', [(0.0, 0.0), (0.009, 0.0), (0.009, 0.012), (0.0, 0.012)], (0.415, 0.06, 0.01), scuff, c, segs=12, axis='x', resample=0))
K.mark('hose_end', (0.42, 0.06, 0.01))
tk.join(parts, 'botijao_gas')
K.finish()
