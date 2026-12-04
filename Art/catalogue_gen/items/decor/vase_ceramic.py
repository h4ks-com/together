import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('vase_ceramic')
M = tk.mat
c = tk.col('item')

glaze = M('ceramic_vase_peach', '#F6C7A8', rough=0.25, paint=0.03, scale=4)
foot = M('ceramic_vase_cream', '#FBF0E4', rough=0.3, paint=0.02, scale=4)

# wavy vase: a turned body with a fluted, lobed surface
tk.lathe('vase_body', [(0.0, 0.0), (0.045, 0.0), (0.06, 0.012), (0.075, 0.035), (0.095, 0.095),
                       (0.105, 0.16), (0.095, 0.23), (0.06, 0.29), (0.048, 0.325), (0.05, 0.345), (0.058, 0.352)],
         (0, 0, 0), glaze, c, segs=48, resample=4, pleats=(10, 0.035))

# a thin cream foot ring
tk.lathe('vase_foot', [(0.047, 0.0), (0.06, 0.0), (0.06, 0.012), (0.047, 0.012)],
         (0, 0, 0), foot, c, segs=48, resample=0, closed=True)

# inner mouth shadow at the top
tk.lathe('vase_mouth', [(0.0, 0.345), (0.04, 0.345), (0.042, 0.35)],
         (0, 0, 0), foot, c, segs=32, resample=0)

K.finish()
