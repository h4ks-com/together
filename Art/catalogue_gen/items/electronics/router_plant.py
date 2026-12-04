import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('router_plant')
M = tk.mat
c = tk.col('item')

white = M('plastic_white', '#F7F5F0', rough=0.35, paint=0.02)
mint = M('plastic_mint', '#A6E0CF', rough=0.35, paint=0.03)
dark = M('plastic_charcoal', '#3A3642', rough=0.4, paint=0.02)
vent = M('plastic_dark', '#24212A', rough=0.6, paint=0.01)
led = M('paint_led_mint', '#A6E0CF', rough=0.3, paint=0.02, emit='#A6E0CF', emit_strength=2.0)
led_b = M('paint_led_blue', '#8EC9FF', rough=0.3, paint=0.02, emit='#8EC9FF', emit_strength=2.0)

# body: a low rounded puck of white plastic with a mint top band
tk.box('Body', -0.11, -0.11, 0.0, 0.11, 0.11, 0.045, white, c, bevel=0.016, segs=4)
tk.box('TopBand', -0.085, -0.085, 0.045, 0.085, 0.085, 0.052, mint, c, bevel=0.008, segs=3)

# status lights on the front, one row of small dots
for k, m in enumerate((led, led, led_b, led)):
    x = -0.05 + k * 0.033
    tk.blob('Light', (x, -0.112, 0.024), (0.007, 0.003, 0.007), m, c, segs=8, rings=5)

# vent slots on the back
p = []
for k in range(5):
    x = -0.06 + k * 0.03
    p.append(tk.box('Vent', x - 0.004, 0.11, 0.012, x + 0.004, 0.114, 0.034, vent, c))
tk.join(p, 'BackVents')

# four antennas on the back corners, bent slightly outward, with rubber tips
for (x, y) in ((-0.08, 0.08), (0.08, 0.08), (-0.08, -0.08), (0.08, -0.08)):
    dx, dy = x * 0.6, y * 0.6
    tk.tube_path('Antenna', [(x, y, 0.045), (x + dx * 0.1, y + dy * 0.1, 0.11), (x + dx * 0.3, y + dy * 0.3, 0.2)],
                 0.007, dark, c, segs=8)
    tk.blob('Tip', (x + dx * 0.3, y + dy * 0.3, 0.205), (0.0075, 0.0075, 0.012), dark, c, segs=8, rings=5)
K.finish()
