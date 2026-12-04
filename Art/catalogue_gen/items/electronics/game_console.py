import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('game_console')
M = tk.mat
c = tk.col('item')

white = M('plastic_white', '#F7F5F0', rough=0.35, paint=0.02)
lilac = M('plastic_lilac', '#C9B6F0', rough=0.35, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
vent = M('plastic_dark', '#24212A', rough=0.6, paint=0.01)
blue = M('paint_led_blue', '#8EC9FF', rough=0.3, paint=0.02, emit='#8EC9FF', emit_strength=3.0)
btn = M('plastic_pink', '#F08FAE', rough=0.35, paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# console: a tall rounded slab, lying on its back, with a standing base
tk.box('Console', -0.16, -0.1, 0.03, 0.16, 0.1, 0.07, white, c, bevel=0.016, segs=4)
tk.box('Stand', -0.12, -0.07, 0.0, 0.12, 0.07, 0.03, dark, c, bevel=0.006, segs=2)
# vent slots down the side face of the console, and a front disc slot and LED strip
p = []
for k in range(6):
    z = 0.042 + k * 0.0042
    p.append(tk.box('Vent', 0.155, -0.075, z, 0.166, 0.075, z + 0.0025, vent, c))
tk.join(p, 'Vents')
tk.box('DiscSlot', -0.1, -0.102, 0.05, 0.1, -0.104, 0.053, vent, c)
tk.box('LedStrip', -0.1, -0.104, 0.044, -0.03, -0.106, 0.047, blue, c)
tk.box('PowerButton', 0.1, -0.102, 0.036, 0.13, -0.106, 0.052, btn, c, bevel=0.003, segs=2)

# controller lying in front, with a cross pad, buttons and grips
CZ = 0.012
tk.soft('Pad', -0.07, -0.16, 0.0, 0.07, -0.05, 0.03, lilac, c, r=0.02, puff=0.004, cuts=6)
tk.blob('GripL', (-0.075, -0.11, 0.018), (0.02, 0.035, 0.016), lilac, c, segs=12, rings=8)
tk.blob('GripR', (0.075, -0.11, 0.018), (0.02, 0.035, 0.016), lilac, c, segs=12, rings=8)
tk.box('DpadH', -0.045, -0.13, 0.03, -0.015, -0.12, 0.036, dark, c, bevel=0.003, segs=2)
tk.box('DpadV', -0.03, -0.145, 0.03, -0.024, -0.105, 0.036, dark, c, bevel=0.003, segs=2)
for k, (x, y) in enumerate(((0.03, -0.128), (0.05, -0.112), (0.05, -0.144), (0.07, -0.128))):
    tk.lathe('Face', [(0.0, 0.0), (0.009, 0.0), (0.009, -0.004), (0.0, -0.004)], (x, y, 0.03), btn if k % 2 else blue, c,
             segs=12, axis='z', resample=0)
# cable from the console to the controller
tk.tube_path('Cable', [(0.16, -0.05, 0.02), (0.2, -0.05, 0.006), (0.12, -0.1, 0.0), (0.07, -0.13, 0.0)], 0.003, dark, c, segs=6)
K.finish()
