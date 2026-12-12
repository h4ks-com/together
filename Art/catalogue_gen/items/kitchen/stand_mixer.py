import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('stand_mixer')
M = tk.mat
c = tk.col('item')

pink = M('paint_pink', '#FFC4D6', rough=0.3, paint=0.04)
pink2 = M('paint_pink_dark', '#F2A7BE', rough=0.3, paint=0.03)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
cream = M('paint_cream', '#F6E7CF', rough=0.35, paint=0.03)

parts = []
# base plinth
parts.append(tk.box('base', -0.14, -0.12, 0.0, 0.14, 0.12, 0.12, pink, c, bevel=0.03, segs=3))
parts.append(tk.box('base_trim', -0.145, -0.125, 0.0, 0.145, 0.125, 0.012, chrome, c, bevel=0.004, segs=2))
# head: the motor unit, bevelled, sits over the back of the base
parts.append(tk.box('head', -0.11, -0.05, 0.14, 0.11, 0.13, 0.3, pink, c, bevel=0.035, segs=3))
# chrome rim band around the head and a front hub for attachments
parts.append(tk.box('head_band', -0.112, -0.05, 0.2, 0.112, 0.13, 0.208, chrome, c, bevel=0.003, segs=2))
parts.append(tk.rod('hub', (0.0, -0.05, 0.24), (0.0, -0.09, 0.24), 0.03, chrome, c, segs=18))
parts.append(tk.blob('hub_cap', (0.0, -0.095, 0.24), (0.022, 0.012, 0.022), pink2, c, rx=90, segs=14, rings=8))
# speed dial on the side
parts.append(tk.blob('dial', (0.112, 0.02, 0.24), (0.008, 0.018, 0.018), dark, c, segs=12, rings=8))
# steel bowl on the base platform, turned with a rolled rim
parts.append(tk.lathe('bowl', [(0.0, 0.0), (0.07, 0.0), (0.09, 0.02), (0.108, 0.09), (0.115, 0.12), (0.1, 0.122),
                               (0.096, 0.1), (0.08, 0.035), (0.0, 0.03)], (0.0, -0.02, 0.12), steel, c, segs=40))
# beater: a rod and a teardrop head, hanging from the head into the bowl (it turns while the mixer runs)
K.piece('beater', [tk.rod('beater_shaft', (0.0, -0.02, 0.3), (0.0, -0.02, 0.16), 0.01, steel, c, segs=8),
                   tk.blob('beater', (0.0, -0.02, 0.2), (0.035, 0.035, 0.045), steel, c, segs=14, rings=10)],
        origin=(0.0, -0.02, 0.3))
# the bowl's floor and rim (the game shows what is in it)
K.mark('floor', (0.0, -0.02, 0.152))
K.mark('rim', (0.098, -0.02, 0.238))
# cream recipe card holder on the back
parts.append(tk.box('card_holder', -0.04, 0.128, 0.12, 0.04, 0.14, 0.2, cream, c, bevel=0.005, segs=2))

tk.join(parts, 'stand_mixer')
K.finish()
