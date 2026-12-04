import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('coffee_table_round')
import _furn as F
M = tk.mat
c = tk.col('item')

honey = M('wood_honey', '#D9A06B', scale=2)
caramel = M('wood_caramel', '#C48A5A', scale=2)

# round top with a rolled, bevelled edge
tk.lathe('top', [(0.0, 0.39), (0.43, 0.39), (0.447, 0.395), (0.45, 0.405), (0.445, 0.415), (0.43, 0.42), (0.0, 0.42)],
         (0, 0, 0), honey, c, segs=72)
# apron ring under the top, carrying the legs
tk.lathe('apron', [(0.28, 0.33), (0.31, 0.33), (0.31, 0.37), (0.28, 0.37)], (0, 0, 0), caramel, c,
         segs=56, resample=4, closed=True)
# four turned legs splayed to the apron corners
for k in range(4):
    a = math.radians(45 + 90 * k)
    F.leg('leg', 0.3 * math.cos(a), 0.3 * math.sin(a), 0.33, caramel, c, r=0.03)
# lower stretcher ring between the legs
tk.lathe('stretcher', [(0.26, 0.1), (0.3, 0.1), (0.3, 0.13), (0.26, 0.13)], (0, 0, 0), caramel, c,
         segs=48, resample=4, closed=True)

K.finish()
