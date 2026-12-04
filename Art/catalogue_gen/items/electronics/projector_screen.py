import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('projector_screen')
M = tk.mat
c = tk.col('item')

fabric = M('fabric_screen_white', '#F4F2EE', rough=0.8, paint=0.01, scale=3)
case = M('plastic_white', '#F7F5F0', rough=0.35, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

ZR = 1.72   # top of the screen, where the roller sits

# roller case along the top: a turned tube with capped ends and a brass-grey end cap on each side
tk.lathe('RollerCase', [(0.0, 0.0), (0.045, 0.0), (0.045, 1.8), (0.0, 1.8)],
         (-0.9, 0.0, ZR), case, c, segs=32, axis='x', resample=0)
tk.lathe('EndCapL', [(0.0, 0.0), (0.05, 0.0), (0.05, -0.006), (0.0, -0.006)], (-0.9, 0.0, ZR), dark, c,
         segs=28, axis='x', resample=0)
tk.lathe('EndCapR', [(0.0, 0.0), (0.05, 0.0), (0.05, 0.006), (0.0, 0.006)], (0.9, 0.0, ZR), dark, c,
         segs=28, axis='x', resample=0)

# the screen fabric hangs in front of the roller, with a weighted bar at the bottom
tk.box('ScreenFabric', -0.9, -0.03, 0.52, 0.9, -0.024, ZR - 0.01, fabric, c)
tk.rod('WeightBar', (-0.9, -0.03, 0.5), (0.9, -0.03, 0.5), 0.016, chrome, c, segs=10)

# tripod stand behind the screen: a central pole and three splayed legs
tk.cyl('Pole', 0.0, 0.0, 0.1, 1.68, 0.022, 0.018, chrome, c, segs=12)
tk.lathe('Hub', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.02), (0.03, 0.04), (0.0, 0.04)], (0.0, 0.0, 0.05), dark, c,
         segs=24, axis='z', resample=0)
for (x, y) in ((-0.5, -0.25), (0.5, -0.25), (0.0, 0.5)):
    tk.rod('Leg', (0.0, 0.0, 0.07), (x, y, 0.0), 0.016, dark, c, segs=8)
    tk.blob('Foot', (x, y, 0.012), (0.024, 0.024, 0.012), rubber, c, segs=10, rings=6)
K.finish()
