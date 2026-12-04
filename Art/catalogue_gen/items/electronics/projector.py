import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('projector')
M = tk.mat
c = tk.col('item')

white = M('plastic_white', '#F7F5F0', rough=0.35, paint=0.02)
lilac = M('plastic_lilac', '#C9B6F0', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
glass = M('glass_clear', '#EAF6FF', rough=0.05, paint=0)
vent = M('plastic_dark', '#24212A', rough=0.6, paint=0.01)
led = M('paint_led_mint', '#A6E0CF', rough=0.3, paint=0.02, emit='#A6E0CF', emit_strength=2.0)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# body: a rounded box with a dome top, lens barrel on the front, mint status light
tk.box('Body', -0.16, -0.1, 0.02, 0.16, 0.1, 0.11, white, c, bevel=0.018, segs=4)
tk.box('Hood', -0.16, -0.1, 0.1, 0.16, 0.1, 0.13, lilac, c, bevel=0.016, segs=4)
tk.lathe('LensBarrel', [(0.04, 0.0), (0.05, -0.012), (0.056, -0.03), (0.058, -0.036), (0.05, -0.04), (0.0, -0.04)],
         (0.0, -0.1, 0.07), dark, c, segs=36, axis='y', resample=3)
tk.lathe('LensGlass', [(0.0, 0.0), (0.04, 0.0), (0.04, -0.002), (0.0, -0.002)], (0.0, -0.14, 0.07), glass, c,
         segs=32, axis='y', resample=0)
tk.lathe('LensRing', [(0.058, 0.0), (0.06, -0.002), (0.052, -0.004), (0.05, 0.0)], (0.0, -0.1, 0.07), dark, c,
         segs=36, axis='y', resample=0)
tk.blob('StatusLed', (0.12, -0.1, 0.1), (0.008, 0.002, 0.008), led, c, segs=8, rings=5)

# vent grille on the back and side vents on the hood
p = []
for k in range(6):
    z = 0.04 + k * 0.011
    p.append(tk.box('Vent', -0.1, 0.1, z, 0.1, 0.104, z + 0.005, vent, c))
tk.join(p, 'BackVents')
for k in range(4):
    x = -0.09 + k * 0.03
    tk.box('HoodVent', x, -0.1, 0.12, x + 0.016, -0.102, 0.128, vent, c)

# feet
for x in (-0.12, 0.12):
    for y in (-0.07, 0.07):
        tk.cyl('Foot', x, y, 0.0, 0.02, 0.012, 0.012, rubber, c, segs=10)
K.finish()
