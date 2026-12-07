"""Pump paint shotgun (8 blasts of 6 pellets). A wide-bore pump gun: a long barrel over a magazine tube, a grooved pump
grip that slides on the tube, a receiver with a loading port showing a round of paint (paint_load), a bead sight on a
ventilated rib, a pistol-gripped stock with a thick recoil pad, and a side saddle holding four spare rounds.
Upright, muzzle at -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_shotgun')
M = tk.mat
c = tk.col('item')

body = M('plastic_butter', '#F6DE8D', paint=0.04, rough=0.45)
accent = M('plastic_teal', '#6CC7C0', paint=0.04, rough=0.45)
wood = M('wood_honey', '#C8894E', paint=0.08, scale=14, rough=0.5)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
metal = M('metal_gunmetal', '#6E7480', rough=0.35)
steel = M('metal_steel', '#A9B0BA', rough=0.3)
load = M('paint_load', '#FF7FB3', rough=0.3)
brass = M('metal_brass', '#D9B36A', rough=0.3)

ZB = 0.17          # barrel axis
ZT = ZB - 0.03     # magazine tube axis
# receiver
tk.loft_y('receiver', [(0.13, 0, ZB - 0.014, 0.021, 0.036), (0.1, 0, ZB - 0.016, 0.022, 0.04), (-0.08, 0, ZB - 0.016, 0.022, 0.04), (-0.1, 0, ZB - 0.014, 0.02, 0.036)],
          body, c, n=28, p=3.6)
# loading port underneath and ejection port on the right, a round showing in it
tk.loft_y('port', [(0.04, 0.0225, ZB - 0.008, 0.001, 0.012), (-0.04, 0.0225, ZB - 0.008, 0.001, 0.012)], dark, c, n=12, p=4)
tk.lathe('round', [(0.0, -0.025), (0.011, -0.025), (0.011, 0.02), (0.0, 0.02)], (0.014, 0, ZB - 0.008), load, c, segs=20, axis='y', resample=0)
tk.lathe('round_base', [(0.0, 0.02), (0.0118, 0.02), (0.0118, 0.028), (0.0, 0.028)], (0.014, 0, ZB - 0.008), brass, c, segs=20, axis='y', resample=0)
# barrel, rib and bead
L = 0.5
tk.lathe('barrel', [(0.0, -0.1), (0.0145, -0.1), (0.0138, -0.1 - L), (0.0, -0.1 - L)], (0, 0, ZB), metal, c, segs=32, axis='y', resample=0)
tk.lathe('bore', [(0.0, -0.1 - L - 0.001), (0.0105, -0.1 - L - 0.001), (0.0105, -0.1 - L + 0.02), (0.0, -0.1 - L + 0.02)], (0, 0, ZB), dark, c, segs=24, axis='y', resample=0)
tk.lathe('choke', [(0.0, -0.1 - L + 0.012), (0.0158, -0.1 - L + 0.012), (0.0158, -0.1 - L - 0.002), (0.0, -0.1 - L - 0.002)], (0, 0, ZB), accent, c, segs=32, axis='y', resample=0)
tk.box('rib', -0.005, -0.1 - L + 0.004, ZB + 0.016, 0.005, -0.1, ZB + 0.02, steel, c, bevel=0.001, segs=2)
for k in range(22):
    y = -0.115 - k * 0.022
    tk.box('rib_post', -0.0035, y - 0.003, ZB + 0.013, 0.0035, y + 0.003, ZB + 0.017, steel, c)
tk.blob('bead', (0, -0.1 - L + 0.01, ZB + 0.024), (0.0035, 0.0035, 0.0035), brass, c, segs=12, rings=8)
# magazine tube under the barrel, with its cap and a barrel clamp
tk.lathe('tube', [(0.0, -0.1), (0.0115, -0.1), (0.0115, -0.48), (0.0, -0.48)], (0, 0, ZT), metal, c, segs=28, axis='y', resample=0)
tk.lathe('cap', [(0.0, -0.48), (0.0125, -0.48), (0.013, -0.49), (0.012, -0.505), (0.0, -0.508)], (0, 0, ZT), accent, c, segs=28, axis='y')
tk.loft_y('clamp', [(-0.46, 0, (ZB + ZT) / 2, 0.016, 0.03), (-0.47, 0, (ZB + ZT) / 2, 0.016, 0.03)], steel, c, n=20, p=3.5)
# the pump: a grooved wooden fore-end round the tube
pump = [(-0.17, 0, ZT - 0.002, 0.022, 0.022), (-0.18, 0, ZT - 0.003, 0.024, 0.025), (-0.32, 0, ZT - 0.003, 0.024, 0.025), (-0.33, 0, ZT - 0.002, 0.022, 0.022)]
tk.loft_y('pump', pump, wood, c, n=28, p=2.6, resample=0)
for k in range(9):
    y = -0.19 - k * 0.015
    tk.lathe('groove', [(0.0, y), (0.0255, y), (0.0255, y - 0.005), (0.0, y - 0.005)], (0, 0, ZT - 0.003), dark, c, segs=28, axis='y', resample=0)
# stock: a pistol grip flowing into the butt, a thick recoil pad
rake = 0.42
def gy(z):
    return 0.14 + (ZB - 0.05 - z) * rake
tk.loft('grip', [((0, gy(ZB - 0.15), ZB - 0.15), 0.016, 0.022), ((0, gy(ZB - 0.11), ZB - 0.11), 0.0165, 0.021), ((0, gy(ZB - 0.07), ZB - 0.07), 0.017, 0.022),
                 ((0, gy(ZB - 0.05), ZB - 0.05), 0.018, 0.026)], wood, c, n=28, p=2.8)
tk.loft_y('stock', [(0.12, 0, ZB - 0.016, 0.02, 0.036), (0.2, 0, ZB - 0.03, 0.019, 0.04), (0.3, 0, ZB - 0.05, 0.02, 0.052), (0.38, 0, ZB - 0.06, 0.021, 0.062),
                    (0.4, 0, ZB - 0.062, 0.021, 0.064)], wood, c, n=32, p=2.8)
tk.loft_y('pad', [(0.4, 0, ZB - 0.062, 0.022, 0.066), (0.43, 0, ZB - 0.062, 0.021, 0.064)], dark, c, n=32, p=2.8)
tk.loft_y('pad_line', [(0.398, 0, ZB - 0.062, 0.0225, 0.0665), (0.403, 0, ZB - 0.062, 0.0225, 0.0665)], accent, c, n=32, p=2.8, resample=0)
# trigger guard and trigger
tk.tube_path('guard', [(0, 0.12, ZB - 0.052), (0, 0.085, ZB - 0.056), (0, 0.065, ZB - 0.07), (0, 0.065, ZB - 0.088), (0, 0.085, ZB - 0.094),
                       (0, gy(ZB - 0.092) - 0.02, ZB - 0.092)], 0.0038, body, c, segs=10)
tk.tube_path('trigger', [(0, 0.092, ZB - 0.054), (0, 0.084, ZB - 0.064), (0, 0.083, ZB - 0.074), (0, 0.087, ZB - 0.082)], [0.003, 0.0034, 0.0032, 0.0026], steel, c, segs=8)
# side saddle on the left: four spare rounds
tk.box('saddle', -0.03, -0.05, ZB - 0.04, -0.022, 0.07, ZB + 0.012, accent, c, bevel=0.003, segs=2)
for k in range(4):
    y = -0.035 + k * 0.03
    tk.lathe('spare', [(0.0, ZB - 0.035), (0.0105, ZB - 0.035), (0.0105, ZB + 0.02), (0.0, ZB + 0.02)], (-0.036, y, 0), load, c, segs=18, resample=0)
    tk.lathe('spare_base', [(0.0, ZB - 0.043), (0.0112, ZB - 0.043), (0.0112, ZB - 0.035), (0.0, ZB - 0.035)], (-0.036, y, 0), brass, c, segs=18, resample=0)
# sling loops
tk.arc('sling_front', (0, -0.44, ZT - 0.016), 0.008, 0, 360, 0.0018, metal, c, plane='yz', steps=12, segs=6)
tk.arc('sling_back', (0, 0.36, ZB - 0.115), 0.008, 0, 360, 0.0018, metal, c, plane='yz', steps=12, segs=6)

K.mark('grip', (0, gy(ZB - 0.09), ZB - 0.09))
K.mark('fore', (0, -0.25, ZT - 0.01))
K.mark('muzzle', (0, -0.1 - L, ZB))
K.finish()
