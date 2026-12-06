import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('kettlebell')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
mint = M('paint_kettlebell_mint', '#8FD9C0', rough=0.5, paint=0.04)
# Cast kettlebell: a ball with a flat base, a thick looped handle on stout horns, a raised weight badge on the front.
tk.lathe('Bell', [(0.0, 0.0), (0.06, 0.0), (0.085, 0.02), (0.1, 0.07), (0.098, 0.115), (0.08, 0.155), (0.05, 0.178), (0.0, 0.185)], (0, 0, 0), mint, c, segs=36)
tk.tube_path('Handle', [(-0.055, 0, 0.16), (-0.066, 0, 0.21), (-0.05, 0, 0.255), (0.0, 0, 0.268), (0.05, 0, 0.255), (0.066, 0, 0.21), (0.055, 0, 0.16)], 0.0165, iron, c, segs=14)
tk.lathe('Badge', [(0.0, 0.0), (0.034, 0.0), (0.034, -0.004), (0.0, -0.004)], (0, -0.097, 0.095), iron, c, segs=24, axis='y', resample=0)
tk.lathe('Foot', [(0.0, 0.0), (0.058, 0.0), (0.06, 0.004), (0.0, 0.004)], (0, 0, 0), rubber, c, segs=30, resample=0)
K.finish()
