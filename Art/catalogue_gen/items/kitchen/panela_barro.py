import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('panela_barro')
M = tk.mat
c = tk.col('item')

# A panela de barro capixaba: the black clay pot of Espírito Santo used for moqueca, hand-built and burnished
# dark with tannin, so it's matt black with brown showing through where the colour wore thin; wide and shallow
# with straight flaring sides, two loop handles, and a domed lid with a knob. It cooks on the hob.
clay = M('ceramic_panela_black', '#262220', rough=0.55, paint=0.1, scale=5)
clay_br = M('ceramic_panela_brown', '#4E3426', rough=0.6, paint=0.06)

prof = [(0.0, 0.0), (0.1, 0.0), (0.12, 0.008), (0.135, 0.05), (0.145, 0.085), (0.15, 0.09), (0.14, 0.09), (0.13, 0.05), (0.0, 0.01)]
parts = [tk.lathe('pot', prof, (0, 0, 0), clay, c, segs=44, resample=3)]
r_at = W.radius_fn(prof[:6])
import random
random.seed(9)
for k in range(20):
    a = random.uniform(0, 6.28)
    parts.append(W.on_turned('wear', r_at, (0, 0, 0), a, random.uniform(0.02, 0.07), [('disc', 0, 0, random.uniform(0.008, 0.02), random.uniform(0.003, 0.008), clay_br)]))
for s in (-1, 1):
    parts.append(tk.arc('handle', (s * 0.16, 0, 0.07), 0.022, -80 if s > 0 else 100, 80 if s > 0 else 260, 0.009, clay, c, plane='xz', steps=12, segs=8))
lid = [tk.lathe('lid', [(0.0, 0.0), (0.152, 0.0), (0.15, 0.01), (0.1, 0.045), (0.04, 0.062), (0.022, 0.065), (0.025, 0.085), (0.0, 0.088)], (0, 0, 0.09), clay, c, segs=44, resample=3)]
K.part('lid', lid, kind='lid', hinge=(0, 0.15, 0.09), angle=95)
K.inside('pot', (-0.09, -0.09, 0.012), (0.09, 0.09, 0.085), part='lid')
K.mark('floor', (0, 0, 0.014))
K.mark('rim', (0.145, 0, 0.088))
tk.join(parts, 'panela_barro')
K.finish()
