import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('bed_single')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#D9A06B', scale=2)
pink = M('fabric_duvet_pink', '#F4C2CC', paint=0.06, scale=5)
cream = M('fabric_cream', '#F7EBDD', paint=0.04, scale=5)

# frame of 0.95 x 2.0 m: the mattress sits on top of the platform
top = B.frame(c, 0.95, 2.0, wood, base=0.12, top=0.3, head_h=0.95, foot_h=0.45)
B.mattress(c, 0.95, -0.95, 0.95, top, top + 0.14, cream)
B.duvet(c, 0.95, -0.98, 0.42, top + 0.1, top + 0.27, pink, puff=0.06)
B.pillow(c, -0.36, 0.36, 0.6, 0.9, top + 0.14, top + 0.25, cream)

K.finish()
