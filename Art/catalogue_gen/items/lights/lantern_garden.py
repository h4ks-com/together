import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lantern_garden')
M = tk.mat
c = tk.col('item')

iron = M('metal_iron_green', '#6E8C7A', rough=0.45, paint=0.05)
iron_d = M('metal_iron_dark', '#4F6B5C', rough=0.45, paint=0.04)
amber = M('glass_amber', '#FFD79A', rough=0.1, paint=0.0)
wax = M('paper_candle_cream', '#FFF6E6', rough=0.6, paint=0.02)
flame = M('lamp_flame', '#FFE49A', rough=0.4, paint=0.0, emit='#FFC857', emit_strength=6.0)

# iron foot and a short post
tk.lathe('Foot', [(0.0, 0.0), (0.07, 0.0), (0.07, 0.02), (0.05, 0.04), (0.03, 0.05), (0.0, 0.05)], (0.0, 0.0, 0.0),
         iron_d, c, segs=36, axis='z', resample=3)
tk.cyl('Post', 0.0, 0.0, 0.05, 0.22, 0.012, 0.012, iron, c, segs=12)

# the lantern box: four corner posts, four glass panes with a frame, and a candle inside
Z0, Z1 = 0.22, 0.36
H = 0.05
for sx in (-1, 1):
    for sy in (-1, 1):
        tk.rod('CornerPost', (sx * H, sy * H, Z0), (sx * H, sy * H, Z1), 0.0055, iron, c, segs=6)
# panes: front, back, left and right
tk.box('PaneFront', -H + 0.01, -H - 0.001, Z0 + 0.01, H - 0.01, -H + 0.001, Z1 - 0.01, amber, c)
tk.box('PaneBack', -H + 0.01, H - 0.001, Z0 + 0.01, H - 0.01, H + 0.001, Z1 - 0.01, amber, c)
tk.box('PaneLeft', -H - 0.001, -H + 0.01, Z0 + 0.01, -H + 0.001, H - 0.01, Z1 - 0.01, amber, c)
tk.box('PaneRight', H - 0.001, -H + 0.01, Z0 + 0.01, H + 0.001, H - 0.01, Z1 - 0.01, amber, c)
# frame bars round the bottom and top of the lantern
tk.box('BaseTray', -H - 0.008, -H - 0.008, Z0, H + 0.008, H + 0.008, Z0 + 0.008, iron_d, c, bevel=0.002, segs=1)
tk.box('TopTray', -H - 0.008, -H - 0.008, Z1 - 0.008, H + 0.008, H + 0.008, Z1, iron_d, c, bevel=0.002, segs=1)
tk.lathe('Candle', [(0.0, 0.0), (0.017, 0.0), (0.017, 0.11), (0.0, 0.11)], (0.0, 0.0, Z0 + 0.01), wax, c, segs=20,
         axis='z', resample=0)
tk.blob('Flame', (0.0, 0.0, Z0 + 0.13), (0.008, 0.008, 0.016), flame, c, segs=8, rings=6)

# pyramid roof with a little finial
tk.lathe('Roof', [(0.0, 0.0), (0.08, 0.0), (0.065, 0.04), (0.03, 0.08), (0.0, 0.1)], (0.0, 0.0, Z1 + 0.008), iron, c,
         segs=4, axis='z', resample=0)
tk.blob('Finial', (0.0, 0.0, Z1 + 0.118), (0.012, 0.012, 0.012), iron_d, c, segs=10, rings=6)
K.finish()
