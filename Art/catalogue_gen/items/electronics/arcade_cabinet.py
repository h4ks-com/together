import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('arcade_cabinet')
M = tk.mat
c = tk.col('item')

wood = M('wood_plywood_pink', '#E9A3B8', rough=0.5, paint=0.04)
wood_d = M('paint_arcade_dark', '#5B4C78', rough=0.5, paint=0.04)
kick = M('paint_arcade_kick', '#F7D978', rough=0.5, paint=0.03)
panel = M('paint_arcade_panel', '#8EC9FF', rough=0.4, paint=0.03)
screen = M('tv_screen', '#2F3B55', rough=0.12, paint=0.03, emit='#5A7DB8', emit_strength=0.6)
marquee = M('paint_marquee', '#FF9EC4', rough=0.3, paint=0.03, emit='#FF9EC4', emit_strength=1.2)
ball = M('plastic_red', '#E8607A', rough=0.3, paint=0.02)
btn_g = M('plastic_mint', '#A6E0CF', rough=0.35, paint=0.02)
btn_y = M('plastic_yellow', '#F7D978', rough=0.35, paint=0.02)
btn_b = M('plastic_blue', '#8EC9FF', rough=0.35, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# main carcass: a tall box with rounded edges, feet at the bottom
tk.box('Cabinet', -0.31, -0.3, 0.06, 0.31, 0.26, 1.6, wood, c, bevel=0.02, segs=3)
for x in (-0.25, 0.25):
    for y in (-0.24, 0.2):
        tk.cyl('Foot', x, y, 0.0, 0.06, 0.03, 0.028, rubber, c, segs=12)

# kick plate at the bottom front, with a rounded lip
tk.box('KickPlate', -0.3, -0.31, 0.06, 0.3, -0.29, 0.36, kick, c, bevel=0.014, segs=3)

# control panel: a sloped panel with the joystick and buttons, angled down toward the player
tk.box('ControlPanel', -0.3, -0.32, 0.8, 0.3, -0.26, 0.95, wood_d, c, bevel=0.016, segs=3)
# joystick: a stalk with a red ball on top
tk.cyl('JoyStalk', -0.1, -0.29, 0.95, 1.03, 0.008, 0.008, chrome, c, segs=10)
tk.blob('JoyBall', (-0.1, -0.29, 1.04), (0.03, 0.03, 0.03), ball, c, segs=16, rings=10)
tk.lathe('JoyBoot', [(0.0, 0.0), (0.024, 0.0), (0.02, 0.01), (0.008, 0.02), (0.0, 0.02)], (-0.1, -0.29, 0.95), black, c, segs=20, resample=0)
for k, m in enumerate((btn_g, btn_y, btn_b, btn_g)):
    x = 0.04 + (k % 2) * 0.07
    z = 0.88 + (k // 2) * 0.05
    tk.lathe('Button', [(0.0, 0.0), (0.018, 0.0), (0.019, 0.006), (0.016, 0.012), (0.0, 0.012)], (x, -0.3, z), m, c,
             segs=18, axis='y', resample=2)
    tk.lathe('ButtonRing', [(0.02, 0.0), (0.021, -0.002), (0.018, -0.003), (0.0, -0.003)], (x, -0.3, z), chrome, c,
             segs=18, axis='y', resample=0)

# screen bezel: a black frame with the glass screen set into it, under a coloured marquee
tk.box('ScreenBezel', -0.25, -0.31, 1.02, 0.25, -0.29, 1.46, black, c, bevel=0.012, segs=3)
tk.box('tv_screen', -0.215, -0.316, 1.06, 0.215, -0.3, 1.42, screen, c)
tk.box('Marquee', -0.27, -0.31, 1.5, 0.27, -0.29, 1.66, marquee, c, bevel=0.012, segs=3)
tk.box('MarqueeTrim', -0.28, -0.318, 1.48, 0.28, -0.29, 1.5, chrome, c, bevel=0.004, segs=2)

# speaker grille under the control panel, a row of slots
p = []
for k in range(6):
    z = 0.42 + k * 0.035
    p.append(tk.box('Slot', -0.18, -0.305, z, 0.18, -0.3, z + 0.012, black, c))
tk.join(p, 'Speaker')

# coin door: a chrome plate with a slot
tk.box('CoinDoor', -0.09, -0.305, 0.5, 0.09, -0.3, 0.64, chrome, c, bevel=0.006, segs=2)
tk.box('CoinSlot', -0.02, -0.31, 0.56, 0.02, -0.305, 0.6, black, c)
K.finish()
