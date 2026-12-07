"""Paint SMG (50 shots, rapid). A compact, chunky marker in the classic paintball shape: a boxy receiver, a short barrel
in a slotted shroud, a vertical foregrip, a folding wire stock with a rubber butt plate, a pistol grip, and a clear
hopper on top full of paintballs (paint_load) feeding down a short neck, with a hinged lid. Upright, muzzle at -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_smg')
M = tk.mat
c = tk.col('item')

body = M('plastic_mint', '#A7E3CF', paint=0.04, rough=0.45)
accent = M('plastic_coral', '#F59A8C', paint=0.04, rough=0.45)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
metal = M('metal_gunmetal', '#6E7480', rough=0.35)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
load = M('paint_load', '#FF7FB3', rough=0.3)

ZB = 0.13
# receiver: boxy, with a raised top and a bevelled nose
tk.loft_y('receiver', [(0.1, 0, ZB, 0.022, 0.034), (0.08, 0, ZB, 0.023, 0.036), (-0.08, 0, ZB, 0.023, 0.036), (-0.11, 0, ZB + 0.004, 0.021, 0.03)],
          body, c, n=28, p=4.5)
tk.loft_y('side_l', [(0.07, -0.0235, ZB - 0.006, 0.0015, 0.018), (-0.07, -0.0235, ZB - 0.006, 0.0015, 0.018)], accent, c, n=12, p=4)
tk.loft_y('side_r', [(0.07, 0.0235, ZB - 0.006, 0.0015, 0.018), (-0.07, 0.0235, ZB - 0.006, 0.0015, 0.018)], accent, c, n=12, p=4)
for k in range(6):          # grip texture on the sides
    y = -0.05 + k * 0.018
    for sx in (-1, 1):
        tk.box('rib', sx * 0.0255 - 0.0008, y, ZB - 0.016, sx * 0.0255 + 0.0008, y + 0.008, ZB + 0.004, dark, c, bevel=0.0006, segs=1)
# charging handle on the left
tk.box('charge_slot', -0.0245, -0.02, ZB + 0.012, -0.0225, 0.05, ZB + 0.02, dark, c)
tk.blob('charge_knob', (-0.031, 0.04, ZB + 0.016), (0.008, 0.006, 0.006), metal, c, segs=12, rings=8)
# barrel in a slotted shroud, and a flared muzzle
shroud = tk.lathe('shroud', [(0.0, -0.105), (0.019, -0.105), (0.019, -0.2), (0.017, -0.21), (0.0, -0.21)], (0, 0, ZB), body, c, segs=28, axis='y', resample=0)
for k in range(5):
    y = -0.12 - k * 0.017
    for a in (0, 90, 180, 270):
        b = tk.box('slot', -0.004, y - 0.005, 0.012, 0.004, y + 0.005, 0.03)
        tk.rot(b, ry=a, pivot=(0, 0, 0))
        for v in b.data.vertices:
            v.co.z += ZB
        tk.cut(shroud, b)
tk.lathe('barrel', [(0.0, -0.1), (0.0095, -0.1), (0.0095, -0.24), (0.0, -0.24)], (0, 0, ZB), metal, c, segs=24, axis='y', resample=0)
tk.lathe('muzzle', [(0.0, -0.235), (0.012, -0.235), (0.0145, -0.25), (0.0, -0.25)], (0, 0, ZB), accent, c, segs=24, axis='y', resample=0)
tk.lathe('bore', [(0.0, -0.2505), (0.0075, -0.2505), (0.0075, -0.23), (0.0, -0.23)], (0, 0, ZB), dark, c, segs=20, axis='y', resample=0)
# vertical foregrip under the front
tk.box('fg_mount', -0.012, -0.15, ZB - 0.034, 0.012, -0.105, ZB - 0.02, metal, c, bevel=0.002, segs=2)
tk.loft('foregrip', [((0, -0.128, ZB - 0.115), 0.015, 0.016), ((0, -0.128, ZB - 0.1), 0.016, 0.017), ((0, -0.128, ZB - 0.05), 0.015, 0.016),
                     ((0, -0.128, ZB - 0.03), 0.014, 0.015)], dark, c, n=24, p=2.4)
for k in range(4):
    z = ZB - 0.045 - k * 0.016
    tk.blob('fg_ring', (0, -0.128, z), (0.0165, 0.0175, 0.003), dark, c, segs=20, rings=6)
tk.lathe('fg_cap', [(0.0, ZB - 0.12), (0.017, ZB - 0.12), (0.017, ZB - 0.112), (0.0, ZB - 0.11)], (0, -0.128, 0), accent, c, segs=24, resample=0)
# pistol grip
rake = 0.3
def gy(z):
    return 0.068 + (ZB - 0.034 - z) * rake
tk.loft('grip', [((0, gy(ZB - 0.14), ZB - 0.14), 0.016, 0.022), ((0, gy(ZB - 0.1), ZB - 0.1), 0.0165, 0.021), ((0, gy(ZB - 0.06), ZB - 0.06), 0.016, 0.02),
                 ((0, gy(ZB - 0.034), ZB - 0.034), 0.016, 0.022)], dark, c, n=28, p=3)
tk.loft('grip_base', [((0, gy(ZB - 0.146), ZB - 0.15), 0.018, 0.025), ((0, gy(ZB - 0.14), ZB - 0.14), 0.0175, 0.024)], accent, c, n=24, p=3)
tk.tube_path('guard', [(0, 0.06, ZB - 0.035), (0, 0.03, ZB - 0.037), (0, 0.012, ZB - 0.05), (0, 0.012, ZB - 0.066), (0, 0.03, ZB - 0.071),
                       (0, gy(ZB - 0.07) - 0.02, ZB - 0.07)], 0.0035, body, c, segs=10)
tk.tube_path('trigger', [(0, 0.035, ZB - 0.035), (0, 0.029, ZB - 0.045), (0, 0.028, ZB - 0.055), (0, 0.032, ZB - 0.062)], [0.0028, 0.0032, 0.003, 0.0025], metal, c, segs=8)
# folding wire stock: two rods back to a rubber butt plate, a cross brace
for sx in (-1, 1):
    tk.tube_path('stock_rod', [(sx * 0.014, 0.1, ZB + 0.012), (sx * 0.015, 0.2, ZB + 0.0), (sx * 0.016, 0.3, ZB - 0.02)], 0.0045, metal, c, segs=10)
    tk.tube_path('stock_low', [(sx * 0.014, 0.1, ZB - 0.02), (sx * 0.016, 0.22, ZB - 0.045), (sx * 0.016, 0.3, ZB - 0.06)], 0.004, metal, c, segs=10)
tk.rod('brace', (-0.016, 0.24, ZB - 0.035), (0.016, 0.24, ZB - 0.035), 0.0035, metal, c, segs=8)
tk.box('butt', -0.022, 0.296, ZB - 0.085, 0.022, 0.316, ZB + 0.005, dark, c, bevel=0.008, segs=3)
for k in range(5):
    z = ZB - 0.076 + k * 0.016
    tk.box('butt_rib', -0.021, 0.315, z, 0.021, 0.319, z + 0.005, dark, c, bevel=0.001, segs=1)
# hopper: a clear egg on a short neck, paintballs inside, a lid with a hinge
YH, ZH = -0.01, ZB + 0.1
tk.lathe('neck', [(0.0, ZB + 0.03), (0.016, ZB + 0.03), (0.015, ZB + 0.055), (0.019, ZB + 0.062), (0.0, ZB + 0.064)], (0, YH + 0.01, 0), accent, c, segs=24, resample=0)
tk.blob('hopper', (0, YH, ZH), (0.05, 0.072, 0.042), glass, c, segs=36, rings=20)
rnd = random.Random(4)
for k in range(26):         # paintballs piled in the bottom of the hopper
    for _ in range(40):
        x, y, z = rnd.uniform(-0.034, 0.034), rnd.uniform(-0.055, 0.055), rnd.uniform(-0.028, 0.004)
        if (x / 0.042) ** 2 + (y / 0.062) ** 2 + (z / 0.034) ** 2 < 1:
            break
    tk.blob('ball', (x, YH + y, ZH + z), (0.0085, 0.0085, 0.0085), load, c, segs=12, rings=8)
tk.blob('lid', (0, YH - 0.012, ZH + 0.036), (0.032, 0.04, 0.012), accent, c, segs=28, rings=12)
tk.rod('hinge', (-0.012, YH + 0.03, ZH + 0.036), (0.012, YH + 0.03, ZH + 0.036), 0.004, metal, c, segs=10)
tk.box('band', -0.051, YH - 0.004, ZH - 0.002, 0.051, YH + 0.004, ZH + 0.004, accent, c, bevel=0.002, segs=2)

K.mark('grip', (0, gy(ZB - 0.08), ZB - 0.08))
K.mark('fore', (0, -0.128, ZB - 0.07))
K.mark('muzzle', (0, -0.25, ZB))
K.finish()
