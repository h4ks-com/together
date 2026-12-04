import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rug_round')
M = tk.mat
c = tk.col('item')

R = 0.9
pile = M('fabric_rug_pink', '#F4C6D3', rough=1.0, paint=0.05, scale=12)
cream = M('fabric_rug_cream', '#F7EBDD', rough=1.0, paint=0.03, scale=20)
lilac = M('fabric_rug_lilac', '#C9B6E8', rough=1.0, paint=0.04, scale=8)
fringe_m = M('fabric_rug_fringe', '#FBF4EA', rough=1.0, paint=0.02, scale=40)

# thick pile disc with a soft rounded rim
tk.lathe('rug_pile', [(0.0, 0.0), (R * 0.95, 0.0), (R * 0.99, 0.003), (R, 0.010), (R, 0.016),
                      (R * 0.99, 0.021), (R * 0.95, 0.024), (0.0, 0.024)],
         (0, 0, 0), pile, c, segs=72, resample=3)

# hemmed edge: a cream fabric ring with a rectangular section, proud of the pile
tk.lathe('rug_hem', [(R * 0.975, 0.0), (R * 1.0, 0.0), (R * 1.0, 0.021), (R * 0.975, 0.021)],
         (0, 0, 0), cream, c, segs=72, resample=0, closed=True)

# two painted lilac rings on the pile
for i, (rin, rout) in enumerate([(0.60, 0.645), (0.28, 0.315)]):
    tk.lathe('rug_stripe%d' % i, [(rin, 0.024), (rout, 0.024), (rout, 0.028), (rin, 0.028)],
             (0, 0, 0), lilac, c, segs=72, resample=0, closed=True)

# tassel fringe round the rim
for k in range(56):
    a = 2 * math.pi * k / 56
    x, y = math.cos(a) * (R + 0.005), math.sin(a) * (R + 0.005)
    tk.rod('fringe%d' % k, (x, y, 0.012), (x * 1.04, y * 1.04, 0.0), 0.004, fringe_m, c, segs=6)

K.finish()
