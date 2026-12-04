import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('bed_double')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#9C6B45', scale=2)
fluff = M('fabric_duvet_cream', '#FBF0E4', paint=0.05, scale=5)
blue = M('fabric_duvet_blue', '#B9D8F0', paint=0.05, scale=5)

# frame of 1.6 x 2.1 m, with a fluffy duvet folded back over the foot
top = B.frame(c, 1.6, 2.1, wood, base=0.12, top=0.3, head_h=1.0, foot_h=0.45)
B.mattress(c, 1.6, -1.0, 1.0, top, top + 0.16, fluff)
B.duvet(c, 1.6, -1.05, 0.35, top + 0.12, top + 0.3, blue, puff=0.08)
# a fold of the duvet turned back over the top, a lighter band
tk.soft('duvet_fold', -0.8, 0.2, top + 0.27, 0.8, 0.5, top + 0.33, fluff, c, r=0.05, puff=0.04)
for xc in (-0.38, 0.38):
    B.pillow(c, xc - 0.27, xc + 0.27, 0.58, 0.95, top + 0.16, top + 0.28, fluff)

K.finish()
