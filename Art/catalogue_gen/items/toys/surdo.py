import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('surdo')
M = tk.mat
c = tk.col('item')

# A surdo, the big bass drum that carries the samba: a tall aluminium shell (brushed, a little dented), two
# white heads held by chrome hoops tightened with eight long tension rods running the whole height between the
# hoops; a webbing shoulder strap clipped to two lugs; standing on end on the floor with its mallet (a stick with
# a felt-covered head) resting across the top, and a soft cloth tucked under the strap.
alu = M('metal_aluminium_brushed', '#B9BEC2', rough=0.3, paint=0.06, scale=6)
dent = M('metal_aluminium_dent', '#9EA3A8', rough=0.35, paint=0.04)
head = M('plastic_drumhead_white', '#F1EFE9', rough=0.45, paint=0.04, scale=5)
head_dk = M('plastic_drumhead_worn', '#D8D4CA', rough=0.5, paint=0.04)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
strap = M('fabric_webbing_black', '#202020', rough=0.85, paint=0.04, scale=8)
wood = M('wood_mallet', '#C9A066', rough=0.5, paint=0.05, scale=4)
felt = M('fabric_felt_mallet', '#3A3A3A', rough=0.95, paint=0.04)
cloth = M('fabric_towel_green', '#2E8A4A', rough=0.95, paint=0.05, scale=6)

R, H = 0.25, 0.55
parts = [tk.lathe('shell', [(R - 0.002, 0.02), (R, 0.02), (R, H - 0.02), (R - 0.002, H - 0.02)], (0, 0, 0), alu, c, segs=64, resample=0, closed=True)]
import random
random.seed(3)
for k in range(6):
    a = random.uniform(0, 6.28)
    parts.append(W.on_turned('dent', lambda z: R, (0, 0, 0), a, random.uniform(0.1, 0.45), [('disc', 0, 0, random.uniform(0.01, 0.025), random.uniform(0.01, 0.02), dent)]))
for z, up in ((0.02, False), (H - 0.02, True)):
    parts.append(tk.lathe('head', [(0.0, 0.0), (R + 0.004, 0.0), (R + 0.004, 0.003), (0.0, 0.003)], (0, 0, z if up else z - 0.003), head, c, segs=64, resample=0))
    parts.append(tk.lathe('hoop', [(R + 0.002, -0.012), (R + 0.014, -0.012), (R + 0.014, 0.012), (R + 0.006, 0.014), (R + 0.002, 0.012)], (0, 0, z), chrome, c, segs=64, resample=0, closed=True))
parts.append(W.flat('worn', (0, 0, H - 0.0165), (1, 0, 0), (0, 1, 0), [('disc', 0.06, -0.04, 0.08, 0.07, head_dk)], c))
for k in range(8):
    a = 2 * math.pi * (k + 0.5) / 8
    x, y = math.cos(a) * (R + 0.012), math.sin(a) * (R + 0.012)
    parts.append(tk.rod('rod', (x, y, 0.01), (x, y, H - 0.01), 0.0035, chrome, c, segs=6))
    for z in (0.025, H - 0.025):
        parts.append(tk.blob('claw', (x, y, z), (0.008, 0.008, 0.01), chrome, c, segs=8, rings=5))
    parts.append(tk.lathe('key_nut', [(0.0, 0.0), (0.006, 0.0), (0.006, 0.012), (0.0, 0.012)], (x, y, H - 0.006), chrome, c, segs=6, resample=0))
# strap lugs and the strap looping up off one side
for a in (math.radians(80), math.radians(100)):
    x, y = math.cos(a) * R, math.sin(a) * R
    parts.append(tk.arc('strap_lug', (x, y + 0.006, H * 0.72), 0.012, 0, 360, 0.003, chrome, c, plane='xz', steps=10, segs=4))
sp = [(math.cos(math.radians(80)) * R, R + 0.01, H * 0.72), (0.1, R + 0.09, H * 0.85), (0.0, R + 0.12, H * 0.9), (-0.1, R + 0.09, H * 0.85), (math.cos(math.radians(100)) * R, R + 0.01, H * 0.72)]
parts.append(K.sweep('strap', tk.densify(sp, 3), [0.022] * 13, [0.0015] * 13, strap, c, n=4, resample=1))
parts.append(K.sweep('cloth', [(-0.05, R + 0.02, H * 0.86), (-0.03, R + 0.05, H * 0.75), (-0.04, R + 0.05, H * 0.6)], [0.06, 0.08, 0.07], [0.006, 0.006, 0.005], cloth, c, n=6, resample=2))
# mallet resting across the top
ml = [tk.rod('mallet_stick', (-0.2, 0.06, H + 0.012), (0.16, -0.05, H + 0.02), 0.008, wood, c, segs=8)]
ml.append(tk.blob('mallet_head', (0.18, -0.056, H + 0.03), (0.03, 0.03, 0.03), felt, c, segs=14, rings=8))
K.piece('mallet', ml)
tk.join(parts, 'surdo')
K.finish()
