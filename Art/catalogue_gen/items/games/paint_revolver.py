"""Paint revolver (6 heavy shots). A big-framed revolver in the pistol's pastel family: a long barrel with a vented top
rib and an ejector shroud underneath, a fat fluted cylinder whose six chambers show the paintballs at the front
(paint_load, recoloured by the game), a top strap with a rear sight, a spur hammer, a trigger guard, and a rounded
grip with chequered panels and a medallion. Upright, muzzle at -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('paint_revolver')
M = tk.mat
c = tk.col('item')

frame = M('plastic_peach', '#F4B9A0', paint=0.04, rough=0.45)
accent = M('plastic_mint', '#A7E3CF', paint=0.04, rough=0.45)
metal = M('metal_gunmetal', '#6E7480', rough=0.35)
steel = M('metal_steel', '#A9B0BA', rough=0.3)
grip_m = M('wood_rosewood', '#8A4B3C', paint=0.08, scale=18, rough=0.5)
chequer = M('wood_rosewood_dark', '#6B372B', paint=0.06, rough=0.6)
load = M('paint_load', '#FF7FB3', rough=0.3)
gold = M('metal_brass', '#D9B36A', rough=0.3)

ZB = 0.14            # the barrel's axis
ZC = ZB - 0.012      # the cylinder's axis (a revolver's barrel sits at the top chamber)
YF, YB = -0.04, 0.045   # the cylinder's front and back
# the frame: the window round the cylinder, the top strap, and the lower frame down to the grip
tk.loft_y('strap', [(YF - 0.012, 0, ZB + 0.024, 0.011, 0.007), (YB + 0.03, 0, ZB + 0.024, 0.011, 0.007)], frame, c, n=20, p=3)
tk.loft_y('lower', [(YF - 0.015, 0, ZC - 0.034, 0.013, 0.012), (YB + 0.02, 0, ZC - 0.036, 0.014, 0.013), (YB + 0.045, 0, ZC - 0.02, 0.014, 0.03)],
          frame, c, n=24, p=3, resample=0)
tk.loft_y('front_post', [(YF - 0.016, 0, ZC, 0.013, 0.036), (YF - 0.006, 0, ZC, 0.013, 0.036)], frame, c, n=24, p=3.5)
tk.loft_y('recoil_shield', [(YB + 0.002, 0, ZC + 0.002, 0.016, 0.034), (YB + 0.03, 0, ZC + 0.006, 0.015, 0.036)], frame, c, n=24, p=3.0)
# the cylinder: fluted, six chambers showing paint at the front
cyl = tk.lathe('cylinder', [(0.0, YF), (0.024, YF), (0.0265, YF + 0.006), (0.0265, YB - 0.006), (0.024, YB), (0.0, YB)], (0, 0, ZC),
               steel, c, segs=48, axis='y', resample=0)
for k in range(6):
    a = math.radians(30 + k * 60)
    fl = tk.blob('flute', (math.cos(a) * 0.029, 0.005, ZC + math.sin(a) * 0.029), (0.0065, 0.032, 0.0065), None, c, segs=12, rings=10)
    tk.cut(cyl, fl)
for k in range(6):
    a = math.radians(90 + k * 60)
    x, z = math.cos(a) * 0.0155, ZC + math.sin(a) * 0.0155
    tk.cut(cyl, tk.lathe('ch', [(0.0, YF - 0.01), (0.0078, YF - 0.01), (0.0078, YF + 0.02), (0.0, YF + 0.02)], (x, 0, z), None, c, segs=16, axis='y', resample=0))
    tk.blob('ball', (x, YF + 0.009, z), (0.0072, 0.0072, 0.0072), load, c, segs=14, rings=8)
tk.lathe('pin', [(0.0, YF - 0.004), (0.004, YF - 0.004), (0.004, YF), (0.0, YF)], (0, 0, ZC), metal, c, segs=12, axis='y', resample=0)
# the barrel: heavy, with a vented rib on top and a full-length shroud under it for the ejector rod
L = 0.2
tk.lathe('barrel', [(0.0, YF - 0.012), (0.0125, YF - 0.012), (0.012, YF - L), (0.0, YF - L)], (0, 0, ZB), metal, c, segs=32, axis='y', resample=0)
tk.lathe('bore', [(0.0, YF - L - 0.001), (0.0078, YF - L - 0.001), (0.0078, YF - L + 0.02), (0.0, YF - L + 0.02)], (0, 0, ZB), chequer, c, segs=20, axis='y', resample=0)
tk.loft_y('shroud', [(YF - 0.012, 0, ZB - 0.016, 0.0105, 0.01), (YF - L + 0.004, 0, ZB - 0.016, 0.0105, 0.01)], frame, c, n=20, p=3)
tk.box('rib', -0.006, YF - L + 0.002, ZB + 0.01, 0.006, YF - 0.01, ZB + 0.016, frame, c, bevel=0.0015, segs=2)
for k in range(11):          # vents in the rib
    y = YF - 0.025 - k * 0.016
    tk.box('vent', -0.0065, y - 0.004, ZB + 0.0115, 0.0065, y + 0.004, ZB + 0.0165, metal, c)
tk.box('front_sight', -0.0022, YF - L + 0.004, ZB + 0.016, 0.0022, YF - L + 0.02, ZB + 0.027, accent, c, bevel=0.001, segs=2)
rs = tk.box('rear_sight', -0.007, YB + 0.012, ZB + 0.03, 0.007, YB + 0.024, ZB + 0.038, metal, c, bevel=0.0012, segs=2)
tk.cut(rs, tk.box('notch', -0.0022, YB, ZB + 0.033, 0.0022, YB + 0.04, ZB + 0.05))
tk.lathe('crown', [(0.0, YF - L - 0.002), (0.0132, YF - L - 0.002), (0.0132, YF - L + 0.006), (0.0, YF - L + 0.006)], (0, 0, ZB), accent, c, segs=32, axis='y', resample=0)
# the hammer: a spur curling back over the strap
tk.tube_path('hammer', [(0, YB + 0.03, ZC + 0.01), (0, YB + 0.04, ZB + 0.03), (0, YB + 0.05, ZB + 0.046), (0, YB + 0.062, ZB + 0.05)],
             [0.0065, 0.006, 0.0055, 0.004], metal, c, segs=10)
for k in range(4):
    tk.box('spur_grip', -0.0045, YB + 0.048 + k * 0.004, ZB + 0.046, 0.0045, YB + 0.0495 + k * 0.004, ZB + 0.052, steel, c)
# trigger guard and trigger
tk.tube_path('guard', [(0, YB + 0.0, ZC - 0.044), (0, YB - 0.018, ZC - 0.05), (0, YB - 0.026, ZC - 0.068), (0, YB - 0.014, ZC - 0.084),
                       (0, YB + 0.012, ZC - 0.084), (0, YB + 0.032, ZC - 0.072)], 0.0035, frame, c, segs=10)
tk.tube_path('trigger', [(0, YB - 0.002, ZC - 0.044), (0, YB - 0.008, ZC - 0.055), (0, YB - 0.008, ZC - 0.066), (0, YB - 0.002, ZC - 0.074)],
             [0.003, 0.0034, 0.0032, 0.0026], steel, c, segs=8)
# the grip: a rounded "bird's head" raked back, rosewood with chequered panels and a brass medallion
rake = 0.55
def gy(z):
    return YB + 0.05 + (ZC - 0.04 - z) * rake
sections = []
for z, hw, hd in ((ZC - 0.04, 0.0145, 0.02), (ZC - 0.065, 0.0165, 0.021), (ZC - 0.09, 0.018, 0.022), (ZC - 0.115, 0.0175, 0.023), (ZC - 0.13, 0.0155, 0.02), (ZC - 0.137, 0.011, 0.013)):
    sections.append(((0, gy(z), z), hw, hd))
tk.loft('grip', list(reversed(sections)), grip_m, c, n=28, p=2.6)
for sx in (-1, 1):
    for i in range(5):
        for j in range(4):
            z = ZC - 0.058 - i * 0.012
            tk.box('chq', sx * 0.0172 - 0.0008, gy(z) - 0.009 + j * 0.006, z - 0.0045, sx * 0.0172 + 0.0008, gy(z) - 0.005 + j * 0.006, z + 0.0005, chequer, c)
    tk.blob('medallion', (sx * 0.0182, gy(ZC - 0.05), ZC - 0.048), (0.0016, 0.0055, 0.0055), gold, c, segs=14, rings=8)
tk.blob('butt_cap', (0, gy(ZC - 0.135), ZC - 0.136), (0.012, 0.016, 0.006), metal, c, segs=16, rings=8)

K.mark('grip', (0, gy(ZC - 0.07), ZC - 0.07))
K.mark('muzzle', (0, YF - L, ZB))
K.finish()
