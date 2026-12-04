import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bird_bath')
M = tk.mat
c = tk.col('item')
stone = M('stone_bird_bath', '#DCD6CB', rough=0.85, paint=0.05, scale=4)
moss = M('stone_bird_bath_moss', '#A9B89A', rough=0.9, paint=0.06, scale=5)
water = M('glass_bird_bath_water', '#B9E4EE', rough=0.05, paint=0.0)
parts = []
# plinth, then a slender turned stem that swells under the basin
parts.append(tk.lathe('plinth', [(0.0, 0.0), (0.24, 0.0), (0.25, 0.02), (0.23, 0.07), (0.16, 0.09), (0.0, 0.09)], (0, 0, 0), stone, c, segs=40))
parts.append(tk.lathe('stem', [(0.0, 0.0), (0.13, 0.0), (0.1, 0.1), (0.08, 0.25), (0.095, 0.4), (0.13, 0.5), (0.12, 0.56), (0.0, 0.56)],
                      (0, 0, 0.08), stone, c, segs=36))
# the basin: a shallow dish with a beaded rim, hollowed at the centre
parts.append(tk.lathe('basin', [(0.0, 0.0), (0.12, 0.0), (0.2, 0.03), (0.3, 0.1), (0.36, 0.18), (0.385, 0.25), (0.4, 0.28),
                                (0.37, 0.31), (0.33, 0.3), (0.3, 0.24), (0.0, 0.24)], (0, 0, 0.6), stone, c, segs=56, smooth_angle=60))
parts.append(tk.lathe('water', [(0.0, 0.245), (0.3, 0.245), (0.3, 0.26), (0.0, 0.26)], (0, 0, 0.6), water, c, segs=48, resample=0))
# a little moss on the plinth and the basin's lip
parts.append(tk.blob('moss', (0.2, -0.16, 0.98), (0.05, 0.03, 0.02), moss, c, segs=10, rings=6))
parts.append(tk.blob('moss2', (-0.25, 0.1, 0.92), (0.03, 0.04, 0.02), moss, c, segs=10, rings=6))
K.finish()
