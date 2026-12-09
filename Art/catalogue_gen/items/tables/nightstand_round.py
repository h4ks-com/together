import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('nightstand_round')
import _furn as F
M = tk.mat
c = tk.col('item')

pink = M('paint_pink', '#F6B8C8', rough=0.55, paint=0.04)
honey = M('wood_honey', '#D9A06B', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# round drum body with a rounded base edge
tk.lathe('body', [(0.0, 0.06), (0.18, 0.06), (0.2, 0.075), (0.2, 0.44), (0.18, 0.455), (0.0, 0.455)],
         (0, 0, 0), pink, c, segs=56)
# round top with a rolled edge
tk.lathe('top', [(0.0, 0.455), (0.22, 0.455), (0.232, 0.46), (0.232, 0.472), (0.22, 0.478), (0.0, 0.478)],
         (0, 0, 0), honey, c, segs=56)
# drawer front set into the drum, flat and proud
import casework as C
drum = c.objects.get('body')
tk.cut(drum, tk.box('hole', -0.112, -0.23, 0.252, 0.112, 0.13, 0.358, pink, c))
C.drawer('drawer', -0.12, 0.12, 0.25, 0.36, -0.2, 0.31, pink, honey, c, t=0.025, pull=brass, pull_kind='knob', gap=0.012, out=0.6)
# three small turned feet
for a in (90, 210, 330):
    r = math.radians(a)
    F.leg('foot', 0.14 * math.cos(r), 0.14 * math.sin(r), 0.06, honey, c, r=0.02)

K.finish()
