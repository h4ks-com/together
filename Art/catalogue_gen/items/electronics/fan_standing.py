import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fan_standing')
M = tk.mat
c = tk.col('item')

mint = M('paint_fan_mint', '#A6E0CF', rough=0.4, paint=0.04)
cream = M('plastic_cream', '#FBF3E2', rough=0.4, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
knob = M('plastic_pink', '#F08FAE', rough=0.4, paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

HZ = 1.1     # height of the fan head's centre
HY = -0.02   # the head sits just in front of the pole

# weighted round base with a turned dome and a cream ring
tk.lathe('Base', [(0.0, 0.0), (0.2, 0.0), (0.205, 0.01), (0.19, 0.03), (0.12, 0.045), (0.06, 0.06), (0.0, 0.06)],
         (0.0, 0.0, 0.0), mint, c, segs=48, axis='z', resample=3)
tk.lathe('BaseRing', [(0.2, 0.0), (0.206, 0.01), (0.2, 0.02), (0.193, 0.012)], (0.0, 0.0, 0.0), cream, c,
         segs=48, axis='z', resample=0)
for x in (0.0,):
    tk.cyl('Pole', 0.0, 0.0, 0.05, HZ - 0.02, 0.016, 0.013, chrome, c, segs=14)
tk.lathe('PoleCollar', [(0.03, 0.0), (0.035, 0.02), (0.03, 0.04), (0.0, 0.04)], (0.0, 0.0, 0.06), cream, c,
         segs=24, axis='z', resample=0)

# motor housing: a turned drum behind the cage, with a dome on the back
tk.lathe('Motor', [(0.0, 0.0), (0.075, 0.0), (0.08, -0.01), (0.075, -0.07), (0.05, -0.1), (0.0, -0.105)],
         (0.0, HY + 0.02, HZ), mint, c, segs=40, axis='y', resample=3)
tk.lathe('Hub', [(0.0, 0.0), (0.025, 0.0), (0.028, -0.01), (0.02, -0.03), (0.0, -0.032)], (0.0, HY - 0.06, HZ), chrome, c,
         segs=24, axis='y', resample=3)

# front and back cage: two rings of chrome wire with spokes, around the blades
tk.arc('CageRingFront', (0.0, HY - 0.12, HZ), 0.2, 0, 360, 0.0035, chrome, c, plane='xz', steps=36, segs=5)
tk.arc('CageRingInner', (0.0, HY - 0.12, HZ), 0.1, 0, 360, 0.0025, chrome, c, plane='xz', steps=24, segs=5)
tk.arc('CageRingBack', (0.0, HY - 0.03, HZ), 0.2, 0, 360, 0.0035, chrome, c, plane='xz', steps=36, segs=5)
spokes = []
for k in range(8):
    a = math.radians(k * 45)
    ex, ez = math.cos(a) * 0.2, math.sin(a) * 0.2
    spokes.append(tk.rod('Spoke', (0.0, HY - 0.12, HZ), (ex, HY - 0.12, HZ + ez), 0.0025, chrome, c, segs=5))
    spokes.append(tk.rod('SpokeBack', (0.0, HY - 0.03, HZ), (ex, HY - 0.03, HZ + ez), 0.0025, chrome, c, segs=5))
    spokes.append(tk.rod('Link', (ex, HY - 0.12, HZ + ez), (ex, HY - 0.03, HZ + ez), 0.0025, chrome, c, segs=5))
tk.join(spokes, 'CageSpokes')

# three blades, a little twisted, behind the front cage
blades = []
for k in range(3):
    b = tk.box('Blade', -0.035, HY - 0.075, HZ, 0.035, HY - 0.065, HZ + 0.18, cream, c, bevel=0.003, segs=2)
    tk.rot(b, ry=k * 120 + 20, pivot=(0, HY - 0.07, HZ))   # blades spin about the fan axis (y)
    blades.append(b)
tk.join(blades, 'Blades')

# speed knob on the side of the motor, and a small power light
tk.lathe('SpeedKnob', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.006), (0.018, 0.014), (0.0, 0.014)],
         (0.075, HY - 0.04, HZ - 0.05), knob, c, segs=22, axis='x', resample=2)

# feet under the base
for k in range(3):
    a = math.radians(90 + k * 120)
    tk.blob('Foot', (math.cos(a) * 0.16, math.sin(a) * 0.16, 0.0), (0.02, 0.02, 0.008), rubber, c, segs=10, rings=5)
K.finish()
