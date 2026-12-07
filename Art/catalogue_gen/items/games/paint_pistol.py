"""Paintball pistol (12 shots). Built like the real thing: a rounded two-tone receiver, a ported barrel with a muzzle
brake, a stippled rubber grip raked back with the magazine and its baseplate, a trigger guard and curved trigger, sights
on a top rail, a cocking knob at the back, and a clear window in the side showing the paintballs (material paint_load,
which the game recolours to the shooter's colour). Upright, muzzle at -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_pistol')
M = tk.mat
c = tk.col('item')

body = M('plastic_lilac', '#B9A6E8', paint=0.04, rough=0.45)
accent = M('plastic_mint', '#A7E3CF', paint=0.04, rough=0.45)
grip_m = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
metal = M('metal_gunmetal', '#6E7480', rough=0.35)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
load = M('paint_load', '#FF7FB3', rough=0.3)
white = M('plastic_ivory', '#F3EEE2', rough=0.4)

ZB = 0.15                     # the barrel's axis height (grip below)
# receiver: a rounded box tapering a little toward the front, its top a touch narrower
tk.loft_y('receiver', [(0.10, 0, ZB + 0.004, 0.016, 0.026), (0.085, 0, ZB + 0.004, 0.017, 0.028), (0.0, 0, ZB + 0.004, 0.017, 0.028),
                       (-0.09, 0, ZB + 0.002, 0.016, 0.025), (-0.112, 0, ZB, 0.014, 0.021)], body, c, n=28, p=3.2)
# mint side panels with the window cut into the left one
for sx in (-1, 1):
    tk.loft_y('side', [(0.06, sx * 0.0165, ZB - 0.004, 0.0015, 0.014), (-0.06, sx * 0.0165, ZB - 0.004, 0.0015, 0.014)], accent, c, n=12, p=4)
# window: clear plastic over a row of paintballs inside
tk.loft_y('window', [(0.035, -0.0172, ZB - 0.003, 0.0012, 0.008), (-0.035, -0.0172, ZB - 0.003, 0.0012, 0.008)], glass, c, n=12, p=4)
for k in range(5):
    tk.blob('ball', (-0.011, -0.028 + k * 0.014, ZB - 0.003), (0.0068, 0.0068, 0.0068), load, c, segs=12, rings=8)
# top rail with grooves and sights
tk.box('rail', -0.008, -0.1, ZB + 0.028, 0.008, 0.09, ZB + 0.034, metal, c, bevel=0.0015, segs=2)
for k in range(9):
    y = -0.08 + k * 0.019
    tk.box('slot', -0.0085, y, ZB + 0.032, 0.0085, y + 0.006, ZB + 0.0345, body, c)
tk.box('front_sight', -0.002, -0.098, ZB + 0.034, 0.002, -0.088, ZB + 0.045, metal, c, bevel=0.001, segs=2)
rs = tk.box('rear_sight', -0.008, 0.07, ZB + 0.034, 0.008, 0.08, ZB + 0.046, metal, c, bevel=0.0015, segs=2)
tk.cut(rs, tk.box('notch', -0.0025, 0.06, ZB + 0.04, 0.0025, 0.09, ZB + 0.06))
tk.blob('dot', (0, -0.093, ZB + 0.043), (0.0016, 0.0016, 0.0016), accent, c, segs=8, rings=5)
# barrel: shroud, ported barrel, muzzle brake
tk.lathe('shroud', [(0.0, -0.112), (0.013, -0.112), (0.0135, -0.118), (0.0, -0.118)], (0, 0, ZB), metal, c, segs=28, axis='y', resample=0)
tk.lathe('barrel', [(0.0, -0.118), (0.0105, -0.118), (0.0102, -0.17), (0.0, -0.17)], (0, 0, ZB), metal, c, segs=28, axis='y', resample=0)
tk.lathe('brake', [(0.0, -0.17), (0.0125, -0.17), (0.0128, -0.176), (0.012, -0.19), (0.0118, -0.196), (0.0, -0.196)], (0, 0, ZB), body, c, segs=28, axis='y', resample=0)
bore = tk.lathe('bore', [(0.0, -0.197), (0.0072, -0.197), (0.0072, -0.14), (0.0, -0.14)], (0, 0, ZB), grip_m, c, segs=20, axis='y', resample=0)
for k in range(3):       # ports along the barrel's top
    tk.blob('port', (0, -0.13 - k * 0.012, ZB + 0.0102), (0.0024, 0.004, 0.0012), grip_m, c, segs=10, rings=5)
# cocking knob at the back
tk.lathe('knob', [(0.0, 0.1), (0.008, 0.1), (0.009, 0.106), (0.0085, 0.114), (0.0, 0.116)], (0, 0, ZB + 0.01), metal, c, segs=20, axis='y')
for sx in (-1, 1):
    tk.blob('wing', (sx * 0.011, 0.108, ZB + 0.01), (0.004, 0.003, 0.005), metal, c, segs=10, rings=6)
# grip: raked back, rubber, with stippling and finger grooves on the front; magazine baseplate at the bottom
rake = 0.32                        # how far back the grip leans (y per z)
def gy(z):
    return 0.045 + (ZB - 0.02 - z) * rake
sections = []
for z, hw, hd in ((ZB - 0.02, 0.0155, 0.022), (ZB - 0.05, 0.016, 0.021), (ZB - 0.08, 0.0162, 0.0205), (ZB - 0.11, 0.016, 0.021), (ZB - 0.135, 0.0155, 0.022)):
    sections.append(((0, gy(z), z), hw, hd))
grip = tk.loft('grip', list(reversed(sections)), grip_m, c, n=28, p=3.0)
for k in range(3):                 # finger grooves: soft ridges on the front strap
    z = ZB - 0.045 - k * 0.026
    tk.blob('ridge', (0, gy(z) - 0.021, z), (0.0135, 0.004, 0.004), grip_m, c, segs=12, rings=6)
for k in range(30):                # stippling on the sides
    z = ZB - 0.035 - (k // 5) * 0.016
    yo = -0.012 + (k % 5) * 0.006
    for sx in (-1, 1):
        tk.blob('stip', (sx * 0.0162, gy(z) + yo, z), (0.0009, 0.0018, 0.0018), grip_m, c, segs=6, rings=4)
zb = ZB - 0.135
tk.loft('baseplate', [((0, gy(zb) + 0.002, zb - 0.01), 0.017, 0.025), ((0, gy(zb), zb), 0.0175, 0.025)], accent, c, n=24, p=3.0)
tk.box('mag_lip', -0.006, gy(zb) - 0.02, zb - 0.012, 0.006, gy(zb) - 0.016, zb - 0.002, white, c, bevel=0.001, segs=2)
# trigger guard and trigger
tk.tube_path('guard', [(0, 0.03, ZB - 0.022), (0, -0.005, ZB - 0.024), (0, -0.03, ZB - 0.035), (0, -0.032, ZB - 0.055),
                       (0, -0.02, ZB - 0.062), (0, 0.008, ZB - 0.058), (0, gy(ZB - 0.058) - 0.02, ZB - 0.058)], 0.0035, body, c, segs=10)
tk.tube_path('trigger', [(0, 0.0, ZB - 0.022), (0, -0.008, ZB - 0.03), (0, -0.01, ZB - 0.04), (0, -0.006, ZB - 0.048)],
             [0.0028, 0.0032, 0.0032, 0.0026], metal, c, segs=8)
# a little lanyard ring at the bottom of the grip
tk.arc('lanyard', (0, gy(zb) + 0.022, zb - 0.004), 0.005, 0, 360, 0.0012, metal, c, plane='yz', steps=12, segs=6)

K.finish()
