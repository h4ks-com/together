import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('hot_tub')
M = tk.mat
c = tk.col('item')
wood = M('wood_hot_tub', '#C98B5A', rough=0.7, paint=0.05, scale=6)
hoop = M('metal_hot_tub_hoop', '#8C8A86', rough=0.4, paint=0.02)
water = M('glass_hot_tub_water', '#9FD8E8', rough=0.05, paint=0.0)
parts = []
# barrel of staves: an open-topped cup. The outer wall is lightly pleated to read as staves, the rim is rounded,
# and the wall inside drops to the water line (cap at z = 0.74)
parts.append(tk.lathe('barrel', [(0.0, 0.0), (0.96, 0.0), (1.0, 0.05), (1.0, 0.82), (1.02, 0.9), (0.96, 0.92), (0.9, 0.88),
                                 (0.9, 0.74), (0.0, 0.74)], (0, 0, 0), wood, c, segs=72, pleats=(36, 0.006), resample=3))
# water, sitting just above the cap
parts.append(tk.lathe('water', [(0.0, 0.745), (0.89, 0.745), (0.89, 0.75), (0.0, 0.75)], (0, 0, 0), water, c, segs=72, resample=0))
# three steel hoops set around the staves
for z in (0.12, 0.45, 0.78):
    parts.append(tk.arc('hoop', (0, 0, z), 1.005, 0, 360, 0.022, hoop, c, plane='xy', steps=72, segs=8))
K.finish()
