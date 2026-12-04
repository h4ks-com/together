import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('snowman')
M = tk.mat
c = tk.col('item')
snow = M('paint_snow_white', '#FFFFFF', rough=0.9, paint=0.02, scale=6)
carrot = M('paint_carrot', '#FF8A3D', rough=0.6, paint=0.03)
coal = M('plastic_coal_black', '#2B2730', rough=0.5, paint=0.02)
scarf = M('fabric_scarf_red', '#E85D5D', rough=0.9, paint=0.05, scale=8)
hat_m = M('fabric_top_hat_black', '#2F2D36', rough=0.6, paint=0.03)
twig = M('wood_snowman_stick', '#8C6446', rough=0.8, paint=0.05, scale=6)
parts = []
# three packed snowballs, bottom to head, slightly squashed so they sit on each other
parts.append(tk.blob('base', (0.0, 0.0, 0.33), (0.33, 0.33, 0.31), snow, c, segs=24, rings=14))
parts.append(tk.blob('middle', (0.0, 0.0, 0.8), (0.23, 0.23, 0.22), snow, c, segs=20, rings=12))
parts.append(tk.blob('head', (0.0, 0.0, 1.1), (0.16, 0.16, 0.15), snow, c, segs=18, rings=12))
# a row of coal buttons, coal eyes and a carrot nose
for z in (0.7, 0.8):
    parts.append(tk.blob('button', (0.0, -0.225, z), (0.02, 0.02, 0.02), coal, c, segs=8, rings=5))
for sx in (-0.055, 0.055):
    parts.append(tk.blob('eye', (sx, -0.148, 1.13), (0.015, 0.012, 0.015), coal, c, segs=8, rings=5))
parts.append(tk.rod('nose', (0.0, -0.16, 1.1), (0.0, -0.3, 1.09), 0.02, carrot, c, segs=8))
# the mouth: a row of coal pebbles in a shallow curve
for i, x in enumerate((-0.07, -0.035, 0.0, 0.035, 0.07)):
    parts.append(tk.blob('mouth', (x, -0.15, 1.06 + 0.012 * (abs(x) > 0.03)), (0.01, 0.01, 0.01), coal, c, segs=6, rings=4))
# top hat with a band
parts.append(tk.lathe('hat', [(0.0, 0.0), (0.2, 0.0), (0.2, 0.025), (0.12, 0.03), (0.12, 0.2), (0.0, 0.2)], (0, 0, 1.22), hat_m, c,
                      segs=32, resample=0))
parts.append(tk.lathe('hat_band', [(0.0, 0.0), (0.122, 0.0), (0.122, 0.03), (0.0, 0.03)], (0, 0, 1.25), scarf, c, segs=32, resample=0))
# scarf ring around the neck, and a tail hanging down the front
parts.append(tk.arc('scarf', (0.0, 0.0, 0.98), 0.2, 0, 360, 0.045, scarf, c, plane='xy', steps=28, segs=8))
parts.append(tk.tube_path('scarf_tail', [(0.14, -0.2, 0.97), (0.17, -0.27, 0.88), (0.19, -0.3, 0.76)], 0.04, scarf, c, segs=8))
# twig arms, reaching out from the middle ball
for sx in (-1, 1):
    parts.append(tk.tube_path('arm', [(sx * 0.2, 0.0, 0.84), (sx * 0.38, 0.0, 0.94), (sx * 0.5, 0.0, 1.05)], [0.02, 0.018, 0.012],
                              twig, c, segs=6))
K.finish()
