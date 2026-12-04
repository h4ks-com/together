import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('bed_canopy')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#D9A06B', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
lilac = M('fabric_duvet_lilac', '#D9C7F2', paint=0.05, scale=5)
cream = M('fabric_cream', '#F7EBDD', paint=0.04, scale=5)
sheer = M('fabric_sheer_pink', '#FBE3EA', rough=0.9, paint=0.02, scale=8)

W, L, POST_H = 1.4, 2.0, 2.2
hw, hl = W / 2, L / 2
# bed base, the same as a single frame but narrower
top = B.frame(c, W, L, wood, base=0.12, top=0.3, head_h=0.8, foot_h=0.45)
B.mattress(c, W, -hl + 0.05, hl - 0.05, top, top + 0.14, cream)
B.duvet(c, W, -hl, 0.3, top + 0.1, top + 0.26, lilac, puff=0.06)
B.pillow(c, -0.3, 0.3, 0.55, 0.85, top + 0.14, top + 0.26, cream)

# four tall turned posts with a canopy rail frame on top
for xs in (-1, 1):
    for ys in (-1, 1):
        F.leg('post', xs * (hw - 0.05), ys * (hl - 0.05), POST_H, wood, c, r=0.035)
        tk.lathe('post_knob', [(0.0, POST_H), (0.05, POST_H), (0.05, POST_H + 0.04), (0.0, POST_H + 0.04)],
                 (xs * (hw - 0.05), ys * (hl - 0.05), 0), brass, c, segs=16, resample=0)
for ys in (-1, 1):
    F.beam('top_rail', (-hw + 0.05, ys * (hl - 0.05), POST_H - 0.02), (hw - 0.05, ys * (hl - 0.05), POST_H - 0.02), 0.022, wood, c)
for xs in (-1, 1):
    F.beam('top_rail', (xs * (hw - 0.05), -hl + 0.05, POST_H - 0.02), (xs * (hw - 0.05), hl - 0.05, POST_H - 0.02), 0.022, wood, c)

# sheer curtains hung from the canopy rail down to the floor on both long sides and the foot
tk.drape('curtain_left', -hw + 0.05, -hl + 0.05, -hw + 0.05, hl - 0.05, 0.0, POST_H - 0.05, sheer, c, folds=5, amp=0.05)
tk.drape('curtain_right', hw - 0.05, -hl + 0.05, hw - 0.05, hl - 0.05, 0.0, POST_H - 0.05, sheer, c, folds=5, amp=0.05)
tk.drape('curtain_foot', hw - 0.05, -hl + 0.05, -hw + 0.05, -hl + 0.05, 0.0, POST_H - 0.05, sheer, c, folds=4, amp=0.04)

K.finish()
