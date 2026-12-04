import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bath_mat')
M = tk.mat
c = tk.col('item')

mint = M('fabric_mint', '#BFE8D6', rough=0.97, paint=0.05, scale=10)
pink = M('fabric_pink', '#F5C6D6', rough=0.97, paint=0.05, scale=10)
cream = M('fabric_cream', '#F2DCC4', rough=0.97, paint=0.05, scale=10)

parts = []
# the fluffy mat: a puffy slab with rounded edges
parts.append(tk.soft('mat', -0.4, -0.25, 0.0, 0.4, 0.25, 0.03, mint, c, r=0.012, puff=0.008, cuts=12))
# three stripes of pile across the top, each a puffy strip
for i, y in enumerate((-0.14, 0.0, 0.14)):
    m = pink if i != 1 else cream
    parts.append(tk.soft('stripe', -0.36, y - 0.035, 0.03, 0.36, y + 0.035, 0.045, m, c, r=0.01, puff=0.006, cuts=12))

tk.join(parts, 'bath_mat')
K.finish()
