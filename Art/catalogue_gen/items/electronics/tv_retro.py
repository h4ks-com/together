import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('tv_retro')
M = tk.mat
c = tk.col('item')

cream = M('paint_crt_cream', '#F3E7D0', rough=0.55, paint=0.03)
cream_d = M('paint_crt_cream_dark', '#E2CFB1', rough=0.55, paint=0.03)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
screen = M('tv_screen', '#2F3B55', rough=0.1, paint=0.03)
knob = M('plastic_black', '#2B2730', rough=0.45, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# CRT housing: a loft that is square-ish at the front and tapers to the back (y runs front -> back)
tk.loft_y('CRTBody', [(-0.2, 0.0, 0.3, 0.29, 0.25), (-0.16, 0.0, 0.3, 0.29, 0.25), (-0.02, 0.0, 0.3, 0.25, 0.21),
                      (0.12, 0.0, 0.3, 0.16, 0.13), (0.2, 0.0, 0.3, 0.08, 0.07)], cream, c, n=40, p=3.0)

# front bezel frame and the glass screen, which sits proud of it
tk.box('Bezel', -0.27, -0.218, 0.07, 0.27, -0.195, 0.53, cream_d, c, bevel=0.02, segs=3)
tk.soft('tv_screen', -0.215, -0.23, 0.11, 0.215, -0.216, 0.49, screen, c, r=0.06, puff=0.018, cuts=7)

# speaker slots in the strip under the screen
p = []
for k in range(9):
    x = -0.16 + k * 0.04
    p.append(tk.box('Slot', x - 0.009, -0.22, 0.078, x + 0.009, -0.2, 0.086, dark, c, bevel=0.002, segs=1))
tk.join(p, 'SpeakerSlots')

# two chunky tuning knobs on the right of the bezel, with ribs and a metal insert
for z in (0.42, 0.24):
    tk.lathe('Knob', [(0.0, 0.0), (0.03, 0.0), (0.032, -0.005), (0.03, -0.024), (0.026, -0.03), (0.0, -0.03)],
             (0.235, -0.218, z), knob, c, segs=30, axis='y', resample=3)
    tk.lathe('KnobInsert', [(0.0, 0.0), (0.012, 0.0), (0.012, -0.002), (0.0, -0.002)],
             (0.235, -0.218 - 0.03, z), chrome, c, segs=24, axis='y', resample=0)

# base plinth with rubber feet
tk.box('Plinth', -0.2, -0.14, 0.0, 0.2, 0.12, 0.05, dark, c, bevel=0.012, segs=3)
for x in (-0.17, 0.17):
    for y in (-0.11, 0.1):
        tk.cyl('Foot', x, y, -0.005, 0.0, 0.016, 0.016, rubber, c, segs=10)
K.finish()
