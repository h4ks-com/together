"""Paint rifle (20 shots, accurate). A long, slim marker: a sculpted thumbhole-free stock with a raised cheek rest and a
rubber butt pad, a two-tone receiver, a long fluted barrel inside a vented handguard, a muzzle brake, a scope on two
rings with turrets, a pistol grip, and a curved magazine with a clear strip showing the paintballs (paint_load).
Sling loops front and back. Upright, muzzle at -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_rifle')
M = tk.mat
c = tk.col('item')

body = M('plastic_sky', '#A9CDEB', paint=0.04, rough=0.45)
accent = M('plastic_lilac', '#B9A6E8', paint=0.04, rough=0.45)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
metal = M('metal_gunmetal', '#6E7480', rough=0.35)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
lens = M('glass_lens', '#5E8FB8', rough=0.05)
load = M('paint_load', '#FF7FB3', rough=0.3)

ZB = 0.17
# receiver
tk.loft_y('receiver', [(0.14, 0, ZB + 0.002, 0.019, 0.03), (0.1, 0, ZB, 0.02, 0.032), (-0.06, 0, ZB, 0.02, 0.032), (-0.12, 0, ZB + 0.004, 0.018, 0.026)],
          body, c, n=28, p=3.2)
tk.loft_y('ejection', [(0.06, 0.0205, ZB + 0.008, 0.001, 0.009), (-0.02, 0.0205, ZB + 0.008, 0.001, 0.009)], metal, c, n=12, p=4)
tk.box('rail', -0.009, -0.11, ZB + 0.03, 0.009, 0.13, ZB + 0.036, metal, c, bevel=0.0015, segs=2)
for k in range(14):
    y = -0.1 + k * 0.017
    tk.box('slot', -0.0095, y, ZB + 0.034, 0.0095, y + 0.006, ZB + 0.0365, body, c)
# stock: rises from the receiver, the comb sweeping back to a tall butt; a raised cheek rest on the left
stock = [(0.13, 0, ZB - 0.004, 0.018, 0.03), (0.2, 0, ZB - 0.014, 0.017, 0.036), (0.3, 0, ZB - 0.028, 0.019, 0.046),
         (0.4, 0, ZB - 0.034, 0.021, 0.056), (0.47, 0, ZB - 0.036, 0.022, 0.062), (0.495, 0, ZB - 0.036, 0.022, 0.062)]
tk.loft_y('stock', stock, accent, c, n=32, p=2.8)
tk.loft_y('cheek', [(0.25, 0.012, ZB + 0.018, 0.008, 0.012), (0.33, 0.014, ZB + 0.02, 0.012, 0.016), (0.42, 0.013, ZB + 0.018, 0.011, 0.014)],
          body, c, n=24, p=2.4, resample=4)
tk.loft_y('buttpad', [(0.495, 0, ZB - 0.036, 0.023, 0.064), (0.52, 0, ZB - 0.036, 0.022, 0.062)], dark, c, n=32, p=2.8)
for k in range(5):           # ribs on the pad
    z = ZB - 0.08 + k * 0.022
    tk.box('pad_rib', -0.021, 0.519, z, 0.021, 0.523, z + 0.006, dark, c, bevel=0.001, segs=2)
# a lightening cut through the stock (a slim window) so it doesn't read as a plank
tk.loft_y('stock_window', [(0.26, 0.0195, ZB - 0.045, 0.0008, 0.012), (0.4, 0.0215, ZB - 0.055, 0.0008, 0.018)], dark, c, n=16, p=3)
tk.loft_y('stock_window2', [(0.26, -0.0195, ZB - 0.045, 0.0008, 0.012), (0.4, -0.0215, ZB - 0.055, 0.0008, 0.018)], dark, c, n=16, p=3)
# barrel and handguard
tk.lathe('barrel', [(0.0, -0.12), (0.011, -0.12), (0.0095, -0.46), (0.0, -0.46)], (0, 0, ZB), metal, c, segs=28, axis='y', resample=0)
hg =tk.loft_y('handguard', [(-0.11, 0, ZB - 0.002, 0.021, 0.024), (-0.2, 0, ZB - 0.002, 0.02, 0.023), (-0.34, 0, ZB - 0.002, 0.0195, 0.022), (-0.36, 0, ZB, 0.017, 0.019)],
               body, c, n=28, p=3.0)
for k in range(7):           # vents along each side
    y = -0.14 - k * 0.028
    for sx in (-1, 1):
        tk.cut(hg, tk.blob('vent', (sx * 0.021, y, ZB + 0.004), (0.006, 0.0095, 0.0045), None, c, segs=12, rings=8))
tk.lathe('brake', [(0.0, -0.455), (0.0125, -0.455), (0.0135, -0.47), (0.0135, -0.5), (0.012, -0.51), (0.0, -0.51)], (0, 0, ZB), accent, c, segs=28, axis='y', resample=0)
for k in range(3):
    tk.box('brake_port', -0.015, -0.47 - k * 0.012, ZB + 0.004, 0.015, -0.465 - k * 0.012, ZB + 0.012, dark, c)
tk.lathe('bore', [(0.0, -0.511), (0.0075, -0.511), (0.0075, -0.49), (0.0, -0.49)], (0, 0, ZB), dark, c, segs=20, axis='y', resample=0)
# scope: tube, objective bell, eyepiece, turrets, two rings on the rail
ZS = ZB + 0.068
tk.lathe('scope', [(0.0, -0.13), (0.024, -0.13), (0.024, -0.1), (0.0145, -0.07), (0.0135, 0.05), (0.019, 0.08), (0.02, 0.12), (0.0, 0.12)],
         (0, 0, ZS), dark, c, segs=36, axis='y')
tk.lathe('obj_lens', [(0.0, -0.131), (0.02, -0.131), (0.02, -0.127), (0.0, -0.125)], (0, 0, ZS), lens, c, segs=32, axis='y', resample=0)
tk.lathe('eye_lens', [(0.0, 0.121), (0.016, 0.121), (0.016, 0.117), (0.0, 0.115)], (0, 0, ZS), lens, c, segs=32, axis='y', resample=0)
tk.lathe('turret_top', [(0.0, ZS + 0.012), (0.011, ZS + 0.012), (0.011, ZS + 0.03), (0.0, ZS + 0.031)], (0, -0.01, 0), accent, c, segs=24, resample=0)
tk.lathe('turret_side', [(0.0, 0.012), (0.011, 0.012), (0.011, 0.03), (0.0, 0.031)], (0, -0.01, ZS), accent, c, segs=24, axis='x', resample=0)
for y in (-0.06, 0.06):
    tk.lathe('ring', [(0.0145, y - 0.009), (0.019, y - 0.009), (0.019, y + 0.009), (0.0145, y + 0.009)], (0, 0, ZS), metal, c, segs=28, axis='y', resample=0)
    tk.box('mount', -0.008, y - 0.009, ZB + 0.034, 0.008, y + 0.009, ZS - 0.016, metal, c, bevel=0.002, segs=2)
# pistol grip, raked back, with finger grooves
rake = 0.4
def gy(z):
    return 0.1 + (ZB - 0.028 - z) * rake
tk.loft('grip', [((0, gy(ZB - 0.14), ZB - 0.14), 0.016, 0.022), ((0, gy(ZB - 0.1), ZB - 0.1), 0.0165, 0.021), ((0, gy(ZB - 0.06), ZB - 0.06), 0.016, 0.02),
                 ((0, gy(ZB - 0.028), ZB - 0.028), 0.015, 0.02)], dark, c, n=28, p=3)
for k in range(3):
    z = ZB - 0.055 - k * 0.026
    tk.blob('ridge', (0, gy(z) - 0.02, z), (0.0135, 0.004, 0.004), dark, c, segs=12, rings=6)
tk.tube_path('guard', [(0, 0.09, ZB - 0.03), (0, 0.06, ZB - 0.032), (0, 0.035, ZB - 0.045), (0, 0.034, ZB - 0.062), (0, 0.05, ZB - 0.068),
                       (0, gy(ZB - 0.066) - 0.02, ZB - 0.066)], 0.0035, body, c, segs=10)
tk.tube_path('trigger', [(0, 0.06, ZB - 0.03), (0, 0.053, ZB - 0.04), (0, 0.052, ZB - 0.05), (0, 0.056, ZB - 0.057)], [0.0028, 0.0032, 0.003, 0.0025], metal, c, segs=8)
# the curved magazine in front of the grip, a clear strip down its side showing the paintballs
mag = []
for k in range(6):
    t = k / 5
    mag.append(((0, 0.0 - t * 0.035, ZB - 0.03 - t * 0.12), 0.013, 0.024))
tk.loft('mag', list(reversed(mag)), accent, c, n=24, p=3.2)
for k in range(6):
    t = (k + 0.5) / 6.5
    y, z = 0.0 - t * 0.035, ZB - 0.04 - t * 0.1
    tk.blob('ball', (0.0105, y, z), (0.0065, 0.0065, 0.0065), load, c, segs=12, rings=8)
    tk.blob('window', (0.0122, y, z), (0.0018, 0.0085, 0.0085), glass, c, segs=10, rings=6)
tk.box('mag_base', -0.015, -0.035 - 0.028, ZB - 0.158, 0.015, -0.035 + 0.026, ZB - 0.148, metal, c, bevel=0.002, segs=2)
# sling loops
tk.arc('sling_front', (0, -0.3, ZB - 0.03), 0.008, 0, 360, 0.0018, metal, c, plane='yz', steps=12, segs=6)
tk.arc('sling_back', (0, 0.45, ZB - 0.1), 0.008, 0, 360, 0.0018, metal, c, plane='yz', steps=12, segs=6)

K.mark('grip', (0, gy(ZB - 0.07), ZB - 0.07))
K.mark('fore', (0, -0.24, ZB - 0.02))
K.mark('muzzle', (0, -0.51, ZB))
K.finish()
