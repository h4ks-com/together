import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('crib')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

pink = M('paint_pink', '#F6C6D6', rough=0.5, paint=0.04)
wood = M('wood_honey', '#E3B98A', scale=2)
sheet = M('fabric_sheet_mint', '#CDEBDD', paint=0.05, scale=5)
cream = M('fabric_cream', '#F7EBDD', paint=0.04, scale=5)

HW, HL, TOP = 0.35, 0.6, 0.9      # outer half sizes and rail height
hx = 0.31                          # spindle line on the long sides


def xr(s):
    """x range of a long side (s = -1 or 1)."""
    a, b = sorted((s * hx, s * HW))
    return a, b


# base board, mattress and sheet
F.slab('base', -0.3, -0.55, 0.2, 0.3, 0.55, 0.24, wood, c, bev=0.006)
B.mattress(c, 0.6, -0.55, 0.55, 0.24, 0.34, cream, inset=0.0)
tk.soft('sheet', -0.3, -0.56, 0.33, 0.3, 0.56, 0.36, sheet, c, r=0.03, puff=0.01)

# four corner posts
for xs in (-1, 1):
    for ys in (-1, 1):
        F.leg('post', xs * 0.33, ys * 0.58, TOP + 0.02, pink, c, r=0.03)

# long sides: a top and bottom rail with vertical spindles between them
for s in (-1, 1):
    x0, x1 = xr(s)
    F.slab('rail_top', x0, -0.6, 0.86, x1, 0.6, 0.9, pink, c, bev=0.008)
    F.slab('rail_low', x0, -0.6, 0.2, x1, 0.6, 0.24, pink, c, bev=0.006)
    for i in range(11):
        y = -0.5 + i * 0.1
        F.beam('spindle', (hx * s, y, 0.24), (hx * s, y, 0.86), 0.011, pink, c)

# head and foot ends: the same rails along x, with short spindles
for ys in (-0.6, 0.6):
    F.slab('end_top', -HW, ys - 0.02, 0.86, HW, ys + 0.02, 0.9, pink, c, bev=0.008)
    F.slab('end_low', -HW, ys - 0.02, 0.2, HW, ys + 0.02, 0.24, pink, c, bev=0.006)
    for i in range(7):
        x = -0.3 + i * 0.1
        F.beam('end_spindle', (x, ys, 0.24), (x, ys, 0.86), 0.011, pink, c)

K.finish()
