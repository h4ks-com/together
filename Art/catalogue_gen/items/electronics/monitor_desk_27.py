import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('monitor_desk_27')
M = tk.mat
c = tk.col('item')
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
white = M('plastic_white', '#F3EFF2', rough=0.5, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)
screen = M('pc_screen', '#3A4A6B', rough=0.12, paint=0.03)
# A 27 inch desk monitor: thin panel, a domed back, on a height-adjustable column with a wide flat foot.
W, H, Z = 0.615, 0.365, 0.12
tk.box('Panel', -W / 2, -0.008, Z, W / 2, 0.006, Z + H, black, c, bevel=0.004, segs=2)
tk.box('pc_screen', -W / 2 + 0.006, -0.0095, Z + 0.02, W / 2 - 0.006, -0.008, Z + H - 0.006, screen, c, bevel=0.0, segs=1)
tk.soft('BackDome', -W * 0.34, 0.004, Z + 0.05, W * 0.34, 0.04, Z + H - 0.05, dark, c, r=0.03, cuts=7)
tk.box('Chin', -0.03, -0.0098, Z + 0.006, 0.03, -0.008, Z + 0.013, chrome, c, bevel=0.001, segs=1)
tk.blob('Standby', (W / 2 - 0.03, -0.0095, Z + 0.01), (0.003, 0.002, 0.003), led, c, segs=8, rings=6)
tk.box('Column', -0.035, 0.04, 0.012, 0.035, 0.062, Z + H * 0.62, chrome, c, bevel=0.008, segs=3)
tk.box('Slider', -0.045, 0.03, Z + H * 0.38, 0.045, 0.048, Z + H * 0.58, dark, c, bevel=0.006, segs=2)
tk.lathe('CableHole', [(0.016, 0.0), (0.022, 0.0), (0.022, 0.024), (0.016, 0.024)], (0.0, 0.039, 0.09), dark, c, segs=20, axis='y', resample=0, closed=True)
tk.box('Foot', -0.13, -0.09, 0.0, 0.13, 0.1, 0.012, chrome, c, bevel=0.006, segs=3)
for sx in (-1, 1):
    for sy in (-0.07, 0.08):
        tk.blob('Pad', (sx * 0.11, sy, 0.001), (0.01, 0.01, 0.002), rubber, c, segs=10, rings=6)
K.finish()
