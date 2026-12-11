import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('palekh_box')
M = tk.mat
c = tk.col('item')
random.seed(83)

# A Palekh lacquer box: papier-mâché lacquered deep black outside and red inside, its hinged lid painted in
# tempera with a fairy tale (the Firebird: a glowing gold-and-orange bird with a sweeping tail over a dark
# forest, Ivan Tsarevich reaching for it, a castle with onion domes in the distance), framed by a fine gold
# ornamental border; gold leaf scrolls round the sides.
black = M('paint_palekh_black', '#0E0B0A', rough=0.12, paint=0.03, scale=5)
red = M('paint_palekh_red', '#9E1A1E', rough=0.2, paint=0.03)
gold = M('paint_palekh_gold', '#E0B24A', rough=0.25, paint=0.03)
orange = M('paint_firebird_orange', '#F07A1E', rough=0.3, paint=0.02)
yellow = M('paint_firebird_yellow', '#F6D24A', rough=0.3, paint=0.02)
green = M('paint_palekh_green', '#2E6A3A', rough=0.4, paint=0.02)
dkgreen = M('paint_palekh_forest', '#1E3A26', rough=0.4, paint=0.02)
blue = M('paint_palekh_blue', '#2A5AA8', rough=0.4, paint=0.02)
white = M('paint_palekh_white', '#F1ECE0', rough=0.4, paint=0.02)
skin = M('paint_palekh_skin', '#E8B890', rough=0.4, paint=0.02)

Wd, D, H = 0.2, 0.14, 0.06
LH = 0.018
parts = [W.bevbox('box', -Wd / 2, -D / 2, 0.0, Wd / 2, D / 2, H - LH, black, bevel=0.003, segs=2)]
parts.append(W.flat('inside', (0, 0, H - LH + 0.0002), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, Wd - 0.012, D - 0.012, red)], c))
for s in (-1, 1):
    sh = []
    for k in range(9):
        x = -Wd / 2 + 0.015 + k * (Wd - 0.03) / 8
        sh += [('disc', x, 0.02, 0.007, 0.004, gold), ('disc', x + 0.008, 0.024, 0.003, 0.003, gold)]
    parts.append(W.flat('side_gold', (0, s * (D / 2 + 0.0003), 0), (1, 0, 0) if s < 0 else (-1, 0, 0), (0, 0, 1), sh, c))
lid = [W.bevbox('lid', -Wd / 2 - 0.001, -D / 2 - 0.001, H - LH, Wd / 2 + 0.001, D / 2 + 0.001, H, black, bevel=0.004, segs=2)]
sh = [('rect', 0, 0, Wd - 0.016, D - 0.016, gold), ('rect', 0, 0, Wd - 0.02, D - 0.02, black)]
for k in range(24):
    t = k / 24
    sh.append(('disc', -Wd / 2 + 0.012 + t * (Wd - 0.024), D / 2 - 0.006, 0.003, 0.0015, gold))
    sh.append(('disc', -Wd / 2 + 0.012 + t * (Wd - 0.024), -D / 2 + 0.006, 0.003, 0.0015, gold))
# scene: night forest, distant castle, the firebird, Ivan
for k in range(9):
    x = -0.08 + k * 0.02
    sh.append(('disc', x, -0.025 + random.uniform(-0.005, 0.01), 0.014, 0.03, dkgreen if k % 2 else green, 0, 180))
sh += [('rect', 0.055, 0.02, 0.03, 0.02, white), ('disc', 0.045, 0.034, 0.006, 0.009, gold), ('disc', 0.065, 0.036, 0.007, 0.011, gold), ('disc', 0.055, 0.03, 0.005, 0.007, red)]
sh += [('disc', -0.02, 0.02, 0.018, 0.011, orange), ('disc', -0.005, 0.03, 0.008, 0.007, yellow), ('disc', -0.0, 0.034, 0.002, 0.004, red)]
for k in range(6):
    a = math.radians(190 + k * 12)
    sh.append(('disc', -0.02 + math.cos(a) * 0.04, 0.012 + math.sin(a) * 0.02 + 0.03, 0.02, 0.004, yellow if k % 2 else orange))
    sh.append(('disc', -0.02 + math.cos(a) * 0.058, 0.012 + math.sin(a) * 0.03 + 0.03, 0.006, 0.006, red))
sh += [('disc', 0.025, -0.02, 0.007, 0.018, blue), ('disc', 0.025, 0.002, 0.005, 0.005, skin), ('disc', 0.025, 0.007, 0.006, 0.003, red), ('rect', 0.015, 0.0, 0.015, 0.003, blue)]
lid.append(W.flat('lid_painting', (0, 0, H + 0.0002), (1, 0, 0), (0, 1, 0), sh, c, step=0.0002))
K.part('lid', lid, kind='lid', hinge=(0, D / 2, H - LH), angle=100)
K.inside('box', (-Wd / 2 + 0.008, -D / 2 + 0.008, 0.006), (Wd / 2 - 0.008, D / 2 - 0.008, H - LH - 0.002), part='lid')
tk.join(parts, 'palekh_box')
K.finish()
