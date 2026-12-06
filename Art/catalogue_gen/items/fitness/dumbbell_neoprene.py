import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dumbbell_neoprene')
M = tk.mat
c = tk.col('item')
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
iron = M('metal_iron_black', '#34323A', rough=0.6, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
pink = M('rubber_neoprene_pink', '#F08FB0', rough=0.9, paint=0.04)
white = M('paint_weight_white', '#FBF4F6', rough=0.6, paint=0)
# One-piece neoprene dumbbell lying on the floor: two hexagonal heads with rounded shoulders and a waisted grip. Bar along x.
R = 0.045
prof = [(0.0, -0.105), (R * 0.82, -0.105), (R, -0.095), (R, -0.05), (R * 0.8, -0.04), (0.017, -0.032), (0.0155, 0.0), (0.017, 0.032), (R * 0.8, 0.04), (R, 0.05), (R, 0.095), (R * 0.82, 0.105), (0.0, 0.105)]
tk.lathe('Dumbbell', prof, (0, 0, R * 0.866), pink, c, segs=6, axis='x', resample=0)
for sx in (-1, 1):
    tk.lathe('Mark', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.0015), (0.0, 0.0015)], (sx * 0.105 - (0.0015 if sx < 0 else 0), 0, R * 0.866), white, c, segs=20, axis='x', resample=0)
K.finish()
