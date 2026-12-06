import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('tv_wall_75')
M = tk.mat
c = tk.col('item')
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
white = M('plastic_white', '#F3EFF2', rough=0.5, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)
screen = M('tv_screen', '#2F3B55', rough=0.12, paint=0.03)
# A slim wall-mounted TV: thin panel, a thicker pack low on the back, on a tilting wall bracket. Front -y, wall +y.
W = 1.67
H = W * 9 / 16 + 0.03
tk.box('Panel', -W / 2, 0.0, 0.0, W / 2, 0.012, H, black, c, bevel=0.005, segs=2)
tk.box('tv_screen', -W / 2 + 0.008, -0.002, 0.024, W / 2 - 0.008, 0.0, H - 0.008, screen, c, bevel=0.0, segs=1)
tk.box('Chin', -0.05, -0.004, 0.006, 0.05, 0.0, 0.018, chrome, c, bevel=0.001, segs=1)
tk.blob('Standby', (W / 2 - 0.05, -0.003, 0.012), (0.004, 0.002, 0.004), led, c, segs=10, rings=6)
tk.box('Pack', -W * 0.36, 0.012, 0.04, W * 0.36, 0.042, H * 0.55, dark, c, bevel=0.012, segs=3)
for k in range(14):
    x = -W * 0.3 + k * W * 0.6 / 13
    tk.box('Vent', x - 0.012, 0.042, H * 0.42, x + 0.012, 0.0435, H * 0.5, black, c, bevel=0.001, segs=1)
# bracket: two uprights hooked on a wall rail
for sx in (-1, 1):
    tk.box('Upright', sx * 0.2 - 0.02, 0.042, H * 0.18, sx * 0.2 + 0.02, 0.06, H * 0.52, chrome, c, bevel=0.003, segs=2)
tk.box('WallRail', -0.3, 0.06, H * 0.36, 0.3, 0.075, H * 0.46, dark, c, bevel=0.003, segs=2)
for sx in (-1, 1):
    tk.rod('Bolt', (sx * 0.26, 0.055, H * 0.41), (sx * 0.26, 0.06, H * 0.41), 0.008, chrome, c, segs=10)
tk.tube_path('Cable', [(0.1, 0.03, 0.05), (0.1, 0.06, -0.02), (0.1, 0.07, -0.12)], 0.005, rubber, c, segs=8)
K.finish()
