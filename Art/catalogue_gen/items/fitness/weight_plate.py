import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('weight_plate')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
mint = M('rubber_plate_mint', '#8FD9C0', rough=0.8, paint=0.03)
# One bumper plate lying flat: raised rim and hub, a steel ring round the hole.
r, t = 0.185, 0.04
prof = [(0.026, 0.0), (0.06, 0.0), (0.07, 0.007), (r - 0.03, 0.007), (r - 0.02, 0.0), (r, 0.004), (r, t - 0.004), (r - 0.02, t), (r - 0.03, t - 0.007), (0.07, t - 0.007), (0.06, t), (0.026, t)]
tk.lathe('Plate', prof, (0, 0, 0), mint, c, segs=44, resample=0, closed=True)
tk.lathe('Ring', [(0.0255, 0.0), (0.03, 0.0), (0.03, t + 0.001), (0.0255, t + 0.001)], (0, 0, 0), chrome, c, segs=28, resample=0, closed=True)
K.finish()
