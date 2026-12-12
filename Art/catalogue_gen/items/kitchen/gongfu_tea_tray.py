import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('gongfu_tea_tray')
M = tk.mat
c = tk.col('item')

# A gongfu tea set on its tray: a dark wooden tray with a slatted top over a drip well (and a drain spout at one
# end), a little Yixing clay teapot, six thimble cups, a glass fairness pitcher, a gaiwan with its saucer and lid, a
# bamboo tea scoop and tongs in their holder, and a clay tea pet (a golden toad) that gets the spills.
wood = M('wood_ebony_tray', '#3A2518', rough=0.45, paint=0.06, scale=4)
wood_lt = M('wood_tray_slat', '#4E3322', rough=0.45, paint=0.06, scale=4)
clay = M('ceramic_yixing_clay', '#7A3B2A', rough=0.55, paint=0.05, scale=6)
cup = M('ceramic_celadon_cup', '#C9DCC4', rough=0.25, paint=0.03, scale=6)
glass = M('glass_pitcher', '#D9E7E4', rough=0.1, paint=0.02, scale=6)
bamboo = M('wood_bamboo', '#C9A66B', rough=0.5, paint=0.04, scale=5)
gold = M('ceramic_toad_gold', '#C9962F', rough=0.4, paint=0.05, scale=6)
tea = M('paint_tea_amber', '#B5651D', rough=0.2, paint=0.02)

A, B = 0.25, 0.16
parts = [W.bevbox('tray', -A, -B, 0.0, A, B, 0.045, wood, bevel=0.008, segs=3)]
for k in range(14):
    x = -A + 0.03 + k * (2 * A - 0.06) / 13
    parts.append(W.bevbox('slat', x - 0.011, -B + 0.025, 0.045, x + 0.011, B - 0.025, 0.05, wood_lt, bevel=0.002, segs=1))
parts.append(tk.lathe('drain', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.03), (0.0, 0.03)], (A, 0.1, 0.02), wood, c, segs=10, axis='x', resample=0))
T = 0.05
# teapot
pot = (-0.13, 0.02, T)
parts.append(tk.lathe('teapot', [(0.0, 0.0), (0.035, 0.0), (0.045, 0.015), (0.048, 0.035), (0.042, 0.055), (0.028, 0.064), (0.0, 0.066)], pot, clay, c, segs=28, resample=4))
parts.append(tk.lathe('knob', [(0.0, 0.0), (0.01, 0.0), (0.012, 0.008), (0.006, 0.014), (0.0, 0.016)], (pot[0], pot[1], pot[2] + 0.065), clay, c, segs=14, resample=2))
parts.append(K.sweep('spout', [(pot[0], pot[1] - 0.04, pot[2] + 0.025), (pot[0], pot[1] - 0.065, pot[2] + 0.045), (pot[0], pot[1] - 0.075, pot[2] + 0.06)], [0.01, 0.007, 0.005], [0.01, 0.007, 0.005], clay, c, n=12, resample=4))
parts.append(tk.arc('handle', (pot[0], pot[1] + 0.05, pot[2] + 0.035), 0.022, -80, 80, 0.005, clay, c, plane='yz', steps=12, segs=8))
# cups in an arc, with tea in them
for k in range(6):
    a = math.radians(-60 + k * 24)
    x, y = 0.06 + math.cos(a) * 0.1, math.sin(a) * 0.1
    parts.append(tk.lathe('cup', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.004), (0.02, 0.025), (0.022, 0.03), (0.019, 0.03), (0.0, 0.006)], (x, y, T), cup, c, segs=18, resample=3))
    K.mark('cup_%d' % (k + 1), (x, y, T + 0.006))
# fairness pitcher
parts.append(tk.lathe('pitcher', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.04), (0.03, 0.08), (0.036, 0.09), (0.0, 0.086)], (0.02, 0.1, T), glass, c, segs=20, resample=3))
# gaiwan
gw = (-0.19, -0.09, T)
parts.append(tk.lathe('saucer', [(0.0, 0.0), (0.04, 0.0), (0.045, 0.008), (0.0, 0.004)], gw, cup, c, segs=22, resample=2))
parts.append(tk.lathe('gaiwan', [(0.0, 0.006), (0.02, 0.006), (0.032, 0.03), (0.036, 0.05), (0.0, 0.03)], gw, cup, c, segs=22, resample=3))
parts.append(tk.lathe('gaiwan_lid', [(0.0, 0.04), (0.035, 0.044), (0.025, 0.054), (0.008, 0.058), (0.01, 0.066), (0.0, 0.066)], gw, cup, c, segs=22, resample=3))
# tool holder with scoop and tongs
parts.append(tk.lathe('holder', [(0.0, 0.0), (0.018, 0.0), (0.018, 0.09), (0.016, 0.092), (0.0, 0.03)], (0.2, -0.1, T), bamboo, c, segs=16, resample=0))
parts.append(tk.rod('tongs', (0.198, -0.1, T + 0.03), (0.195, -0.104, T + 0.16), 0.003, bamboo, c, segs=4))
parts.append(tk.rod('scoop', (0.203, -0.097, T + 0.03), (0.21, -0.094, T + 0.14), 0.004, bamboo, c, segs=4))
# the tea pet: a golden three-legged toad with a coin in its mouth
parts.append(tk.blob('toad', (-0.03, -0.1, T + 0.018), (0.028, 0.034, 0.018), gold, c, segs=12, rings=8))
parts.append(tk.blob('toad_head', (-0.03, -0.128, T + 0.026), (0.02, 0.014, 0.012), gold, c, segs=10, rings=6))
for sx in (-1, 1):
    parts.append(tk.blob('toad_eye', (-0.03 + sx * 0.012, -0.13, T + 0.036), (0.005, 0.005, 0.005), gold, c, segs=6, rings=4))
tk.join(parts, 'gongfu_tea_tray')
K.mark('floor', (pot[0], pot[1], pot[2] + 0.004))
K.mark('rim', (pot[0] + 0.028, pot[1], pot[2] + 0.064))
K.mark('cuprim', (0.06 + 0.1 * math.cos(math.radians(-60)) + 0.02, 0.1 * math.sin(math.radians(-60)), T + 0.028))
K.finish()
