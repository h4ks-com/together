import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('pumpkin_lantern')
M = tk.mat
c = tk.col('item')
pumpkin = M('paint_pumpkin_orange', '#FF9A3C', rough=0.6, paint=0.05, scale=5)
stem = M('wood_pumpkin_stem', '#6E8A3E', rough=0.8, paint=0.05, scale=6)
leaf = M('plant_pumpkin_leaf', '#5E9A4A', rough=0.6, paint=0.05, scale=4)
glow = M('lamp_pumpkin_glow', '#FFD27A', paint=0.03, emit='#FFB347', emit_strength=3.0)
parts = []
# a fat, ribbed body: twelve lobes pressed in around the sides, flat top and base
parts.append(tk.lathe('body', [(0.0, 0.0), (0.1, 0.0), (0.16, 0.03), (0.18, 0.1), (0.18, 0.17), (0.15, 0.22), (0.08, 0.24), (0.0, 0.24)],
                      (0, 0, 0), pumpkin, c, segs=60, pleats=(12, 0.05), resample=4))
# a short woody stalk with a curl
parts.append(tk.tube_path('stalk', [(0.0, 0.0, 0.23), (0.01, 0.0, 0.27), (0.03, 0.0, 0.3), (0.045, 0.0, 0.31)],
                          [0.03, 0.024, 0.02, 0.016], stem, c, segs=8))
parts.append(tk.blob('leaf', (0.07, 0.0, 0.3), (0.06, 0.03, 0.01), leaf, c, rz=-15, segs=8, rings=5))
# carved face on the front, lit from inside: two triangular eyes and a jagged mouth
parts.append(tk.flat('face', (0, -0.182, 0.13), (1, 0, 0), (0, 0, 1), [
    ('disc', -0.06, 0.03, 0.035, 0.035, glow, 0, 360),
    ('disc', 0.06, 0.03, 0.035, 0.035, glow, 0, 360),
    ('rect', 0.0, -0.035, 0.1, 0.03, glow),
    ('rect', -0.035, -0.06, 0.02, 0.02, glow),
    ('rect', 0.0, -0.06, 0.02, 0.02, glow),
    ('rect', 0.035, -0.06, 0.02, 0.02, glow)], c))
K.finish()
