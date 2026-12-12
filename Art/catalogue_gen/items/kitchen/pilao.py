import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('pilao')
M = tk.mat
c = tk.col('item')

# A pilão: a floor-standing mortar hollowed from one log, waisted in the middle like an hourglass (the narrow
# part for gripping), adze marks round the outside, grey and worn smooth at the rim; a heavy two-ended wooden
# pestle (mão de pilão) standing in it. Used for pounding coffee, rice and paçoca.
wood = M('wood_pilao', '#8A6440', rough=0.65, paint=0.08, scale=4)
wood_w = M('wood_pilao_worn', '#A98A66', rough=0.55, paint=0.06)
adze = M('wood_pilao_adze', '#6E4C2E', rough=0.7, paint=0.05)
dark = M('wood_pilao_inside', '#3A2818', rough=0.8, paint=0.05)

prof = [(0.0, 0.0), (0.15, 0.0), (0.16, 0.03), (0.15, 0.12), (0.1, 0.25), (0.085, 0.3), (0.1, 0.35), (0.15, 0.45), (0.16, 0.53), (0.155, 0.56)]
parts = [tk.lathe('mortar', prof + [(0.1, 0.56), (0.07, 0.48), (0.0, 0.44)], (0, 0, 0), wood, c, segs=24, resample=3)]
r_at = W.radius_fn(prof)
for k in range(36):
    a = 2 * math.pi * k / 36
    for z in (0.08, 0.18, 0.4, 0.5):
        parts.append(W.on_turned('adze', r_at, (0, 0, 0), a + 0.05 * z * 20, z, [('rect', 0, 0, 0.012, 0.05, adze)]))
parts.append(tk.arc('rim_worn', (0, 0, 0.56), 0.128, 0, 360, 0.027, wood_w, c, plane='xy', steps=36, segs=6))
# (the hollow is open down to its floor: what is pounded in it shows there)
K.mark('floor', (0.0, 0.0, 0.47))
K.mark('rim', (0.06, 0.0, 0.56))
# pestle standing in the mortar, leaning a touch
ps = [tk.lathe('pestle', [(0.0, 0.0), (0.045, 0.0), (0.05, 0.03), (0.045, 0.2), (0.03, 0.28), (0.028, 0.6), (0.03, 0.68), (0.045, 0.76), (0.05, 0.92), (0.045, 0.95), (0.0, 0.95)], (0, 0, 0.46), wood_w, c, segs=16, resample=3)]
for o in ps:
    tk.rot(o, ry=6, pivot=(0, 0, 0.46))
K.piece('pestle', ps)
tk.join(parts, 'pilao')
K.finish()
