import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('chugunok')
M = tk.mat
c = tk.col('item')

# A chugunok: the cast-iron pot for the Russian stove: round-bellied and narrowing at the bottom (so the
# ukhvat's horns can grip it under the belly and slide it into the oven), a rolled rim, no handles; black with
# a dull sheen, soot on the lower belly; covered with a plain wooden lid with a knob. Shchi and kasha are cooked
# in it in the pechka.
iron = M('metal_cast_iron', '#2A2827', rough=0.55, paint=0.08, scale=5)
soot = M('metal_soot', '#151312', rough=0.9, paint=0.06)
wood = M('wood_lid_pine', '#B98A56', rough=0.6, paint=0.06, scale=4)

prof = [(0.0, 0.0), (0.05, 0.0), (0.07, 0.02), (0.1, 0.07), (0.115, 0.12), (0.11, 0.16), (0.095, 0.185), (0.098, 0.195), (0.1, 0.2)]
parts = [tk.lathe('pot', prof + [(0.093, 0.2), (0.09, 0.185), (0.103, 0.12), (0.0, 0.012)], (0, 0, 0), iron, c, segs=40, resample=3)]
r_at = W.radius_fn(prof)
for k in range(16):
    a = 2 * math.pi * k / 16
    parts.append(W.on_turned('soot', r_at, (0, 0, 0), a, 0.05, [('disc', 0, 0, 0.03, 0.035, soot)]))
lid = [tk.lathe('lid', [(0.0, 0.0), (0.105, 0.0), (0.105, 0.014), (0.0, 0.016)], (0, 0, 0.2), wood, c, segs=32, resample=0)]
lid.append(tk.lathe('lid_knob', [(0.0, 0.0), (0.012, 0.0), (0.01, 0.02), (0.018, 0.03), (0.0, 0.034)], (0, 0, 0.214), wood, c, segs=14, resample=2))
K.part('lid', lid, kind='lid', hinge=(0, 0.105, 0.2), angle=95)
K.inside('pot', (-0.07, -0.07, 0.02), (0.07, 0.07, 0.19), part='lid')
K.mark('floor', (0, 0, 0.016))
K.mark('rim', (0.09, 0, 0.198))
K.mark('grip', (0, 0, 0.12))
tk.join(parts, 'chugunok')
K.finish()
