import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('soundbar')
M = tk.mat
c = tk.col('item')
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
white = M('plastic_white', '#F3EFF2', rough=0.5, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)
cloth = M('fabric_speaker_grey', '#4A4652', rough=1.0, paint=0.03, scale=8)
# A long low bar: rounded body wrapped in speaker cloth, hard end caps, a small display window and top buttons.
L, D, H = 0.95, 0.1, 0.065
tk.soft('Body', -L / 2 + 0.02, -D / 2, 0.006, L / 2 - 0.02, D / 2, H, cloth, c, r=0.028, puff=0.0, cuts=7)
for sx in (-1, 1):
    tk.soft('EndCap', sx * (L / 2) - 0.022, -D / 2, 0.006, sx * (L / 2) + 0.022, D / 2, H, dark, c, r=0.028, cuts=7)
tk.box('TopStrip', -0.09, -0.02, H - 0.001, 0.09, 0.02, H + 0.002, black, c, bevel=0.002, segs=2)
for k in range(4):
    tk.lathe('Button', [(0.0, 0.0), (0.007, 0.0), (0.007, 0.002), (0.0, 0.002)], (-0.045 + k * 0.03, 0.0, H + 0.002), chrome, c, segs=14, resample=0)
tk.box('Display', L / 2 - 0.2, -D / 2 - 0.001, 0.028, L / 2 - 0.13, -D / 2 + 0.002, 0.042, black, c, bevel=0.002, segs=1)
tk.blob('Light', (L / 2 - 0.115, -D / 2 - 0.001, 0.035), (0.003, 0.002, 0.003), led, c, segs=8, rings=6)
for sx in (-1, 1):
    tk.box('Foot', sx * (L / 2 - 0.12) - 0.03, -0.03, 0.0, sx * (L / 2 - 0.12) + 0.03, 0.03, 0.008, rubber, c, bevel=0.003, segs=2)
K.finish()
