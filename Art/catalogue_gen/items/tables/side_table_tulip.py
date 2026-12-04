import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('side_table_tulip')
import _furn as F
M = tk.mat
c = tk.col('item')

white = M('paint_white', '#F7F3EE', rough=0.45, paint=0.03)

# one turned piece: foot, slim stem, tulip cup that carries the top
tk.lathe('pedestal', [(0.2, 0.0), (0.2, 0.012), (0.17, 0.03), (0.08, 0.045), (0.035, 0.075), (0.03, 0.2),
                      (0.03, 0.34), (0.075, 0.42), (0.1, 0.47), (0.1, 0.52), (0.0, 0.535)],
         (0, 0, 0), white, c, segs=40)
# round top with a soft rolled edge
tk.lathe('top', [(0.0, 0.535), (0.25, 0.535), (0.26, 0.54), (0.26, 0.55), (0.25, 0.555), (0.0, 0.555)],
         (0, 0, 0), white, c, segs=56)

K.finish()
