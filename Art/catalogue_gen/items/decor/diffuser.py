import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('diffuser')
M = tk.mat
c = tk.col('item')

glass = M('glass_diffuser_bottle', '#E9F4F7', rough=0.05, paint=0.0, scale=4)
liquid = M('glass_diffuser_liquid', '#F6D6E4', rough=0.1, paint=0.02, scale=4)
cap = M('wood_diffuser_cap', '#B98A5E', rough=0.5, paint=0.05, scale=6)
reed = M('plant_diffuser_reed', '#E2C58E', rough=0.8, paint=0.03, scale=10)

# the bottle, a glass body with a shoulder and a neck
tk.lathe('bottle', [(0.0, 0.0), (0.05, 0.0), (0.056, 0.01), (0.058, 0.07), (0.052, 0.12),
                    (0.03, 0.14), (0.018, 0.16), (0.017, 0.175), (0.0, 0.175)],
         (0, 0, 0), glass, c, segs=40, resample=3)
# liquid filling the lower part
tk.lathe('liquid', [(0.0, 0.004), (0.05, 0.004), (0.052, 0.012), (0.053, 0.07), (0.048, 0.1), (0.0, 0.1)],
         (0, 0, 0), liquid, c, segs=40, resample=0)
# wooden cap with a rounded top
tk.lathe('cap', [(0.0, 0.175), (0.02, 0.175), (0.02, 0.2), (0.016, 0.21), (0.0, 0.215)],
         (0, 0, 0), cap, c, segs=24, resample=3)
# reeds standing up out of the neck
for k in range(10):
    a = 2 * math.pi * k / 10
    r = 0.006
    x, y = math.cos(a) * 0.01, math.sin(a) * 0.01
    tk.tube_path('reed%d' % k, [(x, y, 0.16), (x * 2.4, y * 2.4, 0.22), (x * 3.4, y * 3.4, 0.27 + 0.01 * (k % 3))],
                 0.0022, reed, c, segs=5)

K.finish()
