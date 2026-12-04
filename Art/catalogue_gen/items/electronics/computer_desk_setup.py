import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('computer_desk_setup')
M = tk.mat
c = tk.col('item')

white = M('plastic_white', '#F7F5F0', rough=0.35, paint=0.02)
lilac = M('plastic_lilac', '#C9B6F0', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
grey = M('plastic_grey', '#B9BCC4', rough=0.4, paint=0.02)
screen = M('pc_screen', '#2F3B55', rough=0.12, paint=0.03, emit='#5A7DB8', emit_strength=0.5)
led = M('paint_led_mint', '#A6E0CF', rough=0.3, paint=0.02, emit='#A6E0CF', emit_strength=2.0)

MX = 0.07   # the monitor and keyboard are centred here; the tower stands to the left

# monitor: a white bezel with rounded edges, a pc_screen quad, a neck and a round foot
tk.box('MonitorBack', MX - 0.2, 0.0, 0.2, MX + 0.2, 0.04, 0.5, white, c, bevel=0.012, segs=3)
tk.box('MonitorFront', MX - 0.21, -0.02, 0.19, MX + 0.21, 0.0, 0.52, white, c, bevel=0.012, segs=3)
tk.box('pc_screen', MX - 0.185, -0.024, 0.22, MX + 0.185, -0.021, 0.49, screen, c)
tk.box('Chin', MX - 0.04, -0.022, 0.19, MX + 0.04, -0.018, 0.2, grey, c)
tk.box('Neck', MX - 0.02, 0.0, 0.02, MX + 0.02, 0.02, 0.2, grey, c, bevel=0.004, segs=2)
tk.lathe('Foot', [(0.0, 0.0), (0.08, 0.0), (0.085, 0.006), (0.08, 0.012), (0.0, 0.012)], (MX, -0.005, 0.0), grey, c,
         segs=32, axis='z', resample=0)

# tower PC on the left: rounded case, mesh front, lit window, power button and a fan
TX0, TX1 = -0.3, -0.18
tk.box('Tower', TX0, -0.1, 0.0, TX1, 0.1, 0.42, white, c, bevel=0.02, segs=4)
tk.box('TowerMesh', TX0 + 0.01, -0.1, 0.02, TX1 - 0.01, -0.12, 0.4, grey, c, bevel=0.008, segs=2)
tk.box('TowerWindow', TX0 + 0.03, -0.12, 0.28, TX1 - 0.03, -0.122, 0.36, lilac, c, bevel=0.004, segs=2)
tk.blob('TowerLed', (-0.24, -0.122, 0.2), (0.008, 0.002, 0.008), led, c, segs=8, rings=5)
tk.box('PowerBtn', -0.27, -0.12, 0.08, -0.22, -0.13, 0.11, dark, c, bevel=0.003, segs=2)
for k in range(3):
    tk.lathe('Fan', [(0.0, 0.0), (0.011, 0.0), (0.013, -0.001), (0.0, -0.001)], (-0.24, -0.124, 0.32 - k * 0.04), dark, c,
             segs=14, axis='y', resample=0)

# keyboard in front of the monitor, with key tiles, and a mouse on the right
kb = [tk.box('Keyboard', MX - 0.2, -0.15, 0.0, MX + 0.2, 0.0, 0.02, lilac, c, bevel=0.005, segs=2)]
for row in range(4):
    for col in range(12):
        x = MX - 0.18 + col * 0.027
        y = -0.14 + row * 0.034
        kb.append(tk.box('key', x, y, 0.02, x + 0.021, y + 0.024, 0.026, white, c, bevel=0.002, segs=1))
tk.join(kb, 'KeyboardKeys')
tk.box('Mouse', MX + 0.22, -0.1, 0.0, MX + 0.27, -0.05, 0.02, white, c, bevel=0.008, segs=3)
K.finish()
