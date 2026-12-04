import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('electric_keyboard')
M = tk.mat
c = tk.col('item')

body = M('paint_keyboard_pink', '#F3B6C8', rough=0.45, paint=0.04)
trim = M('paint_keyboard_cream', '#FBF1E4', rough=0.45, paint=0.02)
white = M('plastic_white', '#F7F5F0', rough=0.3, paint=0.01)
black = M('plastic_black', '#2B2730', rough=0.3, paint=0.01)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
knob = M('plastic_black', '#2B2730', rough=0.45, paint=0.02)
led = M('paint_led_mint', '#A6E0CF', rough=0.3, paint=0.02, emit='#A6E0CF', emit_strength=1.5)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

ZO = 0.62   # height of the keybed above the floor (the stand runs from the floor up to it)

# keybed and case: a rounded pink body with a cream front lip
tk.box('Case', -0.65, -0.19, ZO + 0.02, 0.65, 0.1, ZO + 0.1, body, c, bevel=0.012, segs=3)
tk.box('FrontLip', -0.65, -0.2, ZO + 0.06, 0.65, -0.18, ZO + 0.1, trim, c, bevel=0.008, segs=2)

# 52 white keys with the black keys in the octave pattern (C# D# _ F# G# A# _)
KW = 1.3 / 52
keys = []
for i in range(52):
    x0 = -0.65 + i * KW
    keys.append(tk.box('WhiteKey', x0 + 0.0015, -0.18, ZO + 0.1, x0 + KW - 0.0015, -0.02, ZO + 0.112, white, c))
tk.join(keys, 'WhiteKeys')
bl = []
for i in range(51):
    if i % 7 in (0, 1, 3, 4, 5):
        x = -0.65 + (i + 1) * KW
        bl.append(tk.box('BlackKey', x - 0.0085, -0.18, ZO + 0.1, x + 0.0085, -0.08, ZO + 0.118, black, c, bevel=0.001, segs=1))
tk.join(bl, 'BlackKeys')

# control panel along the back with a display, buttons and knobs
tk.box('Panel', -0.6, 0.1, ZO + 0.1, 0.6, 0.13, ZO + 0.15, trim, c, bevel=0.006, segs=2)
tk.box('Display', -0.2, 0.128, ZO + 0.11, 0.2, 0.131, ZO + 0.14, led, c)
for k in range(10):
    x = -0.45 + k * 0.1
    tk.lathe('Button', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.003), (0.0, 0.003)], (x, 0.13, ZO + 0.125), black, c,
             segs=12, axis='y', resample=0)
for x in (-0.5, 0.5):
    tk.lathe('Knob', [(0.0, 0.0), (0.02, 0.0), (0.022, -0.004), (0.018, -0.012), (0.0, -0.012)],
             (x, 0.1, ZO + 0.125), knob, c, segs=20, axis='y', resample=2)

# stand: two X frames of chrome tube at each end, running from the floor up to the keybed, with rubber feet
for x in (-0.58, 0.58):
    tk.tube_path('StandA', [(x, -0.14, ZO + 0.05), (x, 0.0, ZO * 0.5), (x, 0.14, 0.0)], 0.011, chrome, c, segs=6)
    tk.tube_path('StandB', [(x, 0.14, ZO + 0.05), (x, 0.0, ZO * 0.5), (x, -0.14, 0.0)], 0.011, chrome, c, segs=6)
    tk.rod('Brace', (x, -0.1, ZO * 0.5), (x, 0.1, ZO * 0.5), 0.008, chrome, c, segs=6)
    for y in (-0.15, 0.15):
        tk.blob('Foot', (x, y, 0.008), (0.03, 0.02, 0.008), rubber, c, segs=10, rings=5)
K.finish()
