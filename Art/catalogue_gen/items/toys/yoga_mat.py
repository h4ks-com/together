import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('yoga_mat')
M = tk.mat
c = tk.col('item')

mat_m = M('fabric_yoga_mint', '#A8DCC8', rough=0.85, paint=0.04, scale=8)
end_m = M('fabric_yoga_end', '#7CC7AE', rough=0.85, paint=0.03, scale=8)
strap = M('fabric_yoga_strap', '#F4A6BA', rough=0.6, paint=0.03, scale=20)
buckle = M('metal_yoga_buckle', '#D8D8E0', rough=0.3, paint=0.03, scale=10)

R = 0.1          # roll radius
ZC = R           # roll axis height above the floor
# the rolled mat, turning along x, with rounded ends and a slightly flattened outer layer
tk.lathe('yoga_roll', [(0.0, -0.33), (R * 0.96, -0.33), (R * 0.99, -0.325), (R, -0.318),
                       (R, 0.318), (R * 0.99, 0.325), (R * 0.96, 0.33), (0.0, 0.33)],
         (0, 0, ZC), mat_m, c, segs=40, resample=0, axis='x')
# a darker cap at each end of the roll
for s in (-1, 1):
    tk.lathe('yoga_end%d' % s, [(0.0, s * 0.327), (R * 0.97, s * 0.327), (R * 0.97, s * 0.333), (0.0, s * 0.333)],
             (0, 0, ZC), end_m, c, segs=40, resample=0, axis='x')
# two straps wrapped round the roll
for x in (-0.2, 0.2):
    pts = []
    for k in range(20):
        a = 2 * math.pi * k / 20
        pts.append((x, math.cos(a) * (R + 0.002), ZC + math.sin(a) * (R + 0.002)))
    tk.tube_path('strap%d' % int(x * 100 + 50), pts, 0.0055, strap, c, segs=6, closed=True)
    tk.box('buckle%d' % int(x * 100 + 50), x - 0.008, -R - 0.012, ZC - 0.012, x + 0.008, -R - 0.002, ZC + 0.012, buckle, c, bevel=0.002, segs=2)

K.finish()
