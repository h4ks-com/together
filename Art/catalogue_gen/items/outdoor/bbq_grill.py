import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('bbq_grill')
M = tk.mat
c = tk.col('item')
enamel = M('metal_enamel_coral', '#E8736B', rough=0.35, paint=0.03)
lid_m = M('metal_enamel_lid', '#F08A80', rough=0.35, paint=0.03)
grate = M('metal_grate', '#9EA3AD', rough=0.4, paint=0.03)
wood = M('wood_grill_handle', '#D9AE7E', rough=0.7, paint=0.05, scale=5)
ash = M('metal_ash_tin', '#3C3F47', rough=0.5, paint=0.02)
leg_m = M('metal_leg_dark', '#4A4D55', rough=0.5, paint=0.02)
c_ = c
parts = []
# the bowl: a turned, rounded drum sitting on three legs, with a cooking grate and ash pan
parts.append(tk.lathe('bowl', [(0.0, 0.0), (0.22, 0.0), (0.32, 0.05), (0.37, 0.16), (0.38, 0.26), (0.375, 0.325), (0.365, 0.325), (0.36, 0.24), (0.3, 0.09), (0.2, 0.05), (0.0, 0.05)],
                      (0, 0, 0.14), enamel, c, segs=48))
parts.append(tk.lathe('grate', [(0.0, 0.0), (0.33, 0.0), (0.335, 0.012), (0.0, 0.012)], (0, 0, 0.415), grate, c, segs=48, resample=0))
L = []
parts.append(tk.lathe('ash_pan', [(0.0, 0.0), (0.14, 0.0), (0.16, 0.05), (0.0, 0.05)], (0, 0, 0.12), ash, c, segs=28, resample=0))
for k in range(3):
    a = math.radians(90 + 120 * k)
    x, y = math.cos(a) * 0.26, math.sin(a) * 0.26
    parts.append(tk.rod('leg', (x, y, 0.0), (x * 1.05, y * 1.05, 0.2), 0.024, leg_m, c, segs=10))
    parts.append(tk.blob('foot', (x * 1.05, y * 1.05, 0.0), (0.04, 0.04, 0.02), leg_m, c, segs=10, rings=6))
# the lid: a dome with a vent on top and a wooden handle
L.append(tk.lathe('lid', [(0.385, 0.17), (0.38, 0.3), (0.35, 0.4), (0.2, 0.46), (0.0, 0.48), (0.0, 0.47), (0.2, 0.45), (0.34, 0.39), (0.368, 0.3), (0.372, 0.17)],
                      (0, 0, 0.3), lid_m, c, segs=48, smooth_angle=50, closed=True))
L.append(tk.lathe('vent', [(0.0, 0.0), (0.05, 0.0), (0.05, 0.02), (0.0, 0.02)], (0, 0, 0.78), leg_m, c, segs=18, resample=0))
L.append(tk.arc('handle', (0.0, 0.0, 0.74), 0.13, 0, 180, 0.017, wood, c, plane='xz', steps=14, segs=10))
L.append(tk.rod('handle_post', (-0.13, 0.0, 0.74), (-0.13, 0.0, 0.7), 0.012, leg_m, c, segs=8))
L.append(tk.rod('handle_post2', (0.13, 0.0, 0.74), (0.13, 0.0, 0.7), 0.012, leg_m, c, segs=8))
C.lid('lid', L, 0.385, 0.47, angle=85)
K.inside('grate', (-0.22, -0.22, 0.427), (0.22, 0.22, 0.62))
# two side handles on the bowl
for sx in (-1, 1):
    parts.append(tk.arc('side_handle', (sx * 0.4, 0.0, 0.3), 0.07, -60, 60, 0.014, wood, c, plane='xz', steps=10, segs=8))
K.finish()
