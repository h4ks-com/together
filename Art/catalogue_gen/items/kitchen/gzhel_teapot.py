import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('gzhel_teapot')
M = tk.mat
c = tk.col('item')

# A Gzhel tea set: a round-bellied white porcelain teapot painted in cobalt with the big Gzhel rose (brush strokes
# shading from deep to pale blue), leaves and curling stems, blue bands on the lid and spout; two cups on saucers
# painted to match, and a little sugar bowl. Each can be picked up.
por = M('ceramic_gzhel_white', '#F6F6F2', rough=0.15, paint=0.03, scale=5)
cob = M('paint_gzhel_cobalt', '#1E3E98', rough=0.2, paint=0.02)
cob_lt = M('paint_gzhel_wash', '#6E8ED0', rough=0.2, paint=0.02)

def rose(r):
    sh = [('disc', 0, 0, r, r * 0.9, cob_lt)]
    for k in range(6):
        a = 2 * math.pi * k / 6
        sh.append(('disc', math.cos(a) * r * 0.55, math.sin(a) * r * 0.5, r * 0.45, r * 0.35, cob))
    sh += [('disc', 0, 0, r * 0.4, r * 0.35, cob_lt), ('disc', 0, 0, r * 0.18, r * 0.16, cob)]
    sh += [('disc', r * 1.4, -r * 0.3, r * 0.5, r * 0.18, cob), ('disc', -r * 1.4, -r * 0.2, r * 0.5, r * 0.18, cob), ('disc', -r * 1.0, r * 0.7, r * 0.3, r * 0.1, cob_lt), ('disc', r * 1.1, r * 0.8, r * 0.3, r * 0.1, cob_lt)]
    return sh
tp = [(0.0, 0.0), (0.05, 0.0), (0.075, 0.03), (0.08, 0.07), (0.07, 0.1), (0.05, 0.115), (0.045, 0.12)]
pot = [tk.lathe('teapot', tp + [(0.0, 0.12)], (0, 0.03, 0), por, c, segs=32, resample=4)]
r_at = W.radius_fn(tp)
for a in (-math.pi / 2, math.pi / 2):
    pot.append(W.on_turned('rose', r_at, (0, 0.03, 0), a, 0.06, rose(0.022), step=0.0002))
for z in (0.008, 0.11):
    pot.append(tk.arc('band', (0, 0.03, z), r_at(z) + 0.0008, 0, 360, 0.002, cob, c, plane='xy', steps=32, segs=3))
pot.append(K.sweep('spout', [(-0.07, 0.03, 0.04), (-0.1, 0.03, 0.075), (-0.115, 0.03, 0.11)], [0.016, 0.01, 0.007], [0.016, 0.01, 0.007], por, c, n=12, resample=3))
pot.append(tk.arc('spout_band', (-0.115, 0.03, 0.11), 0.007, 0, 360, 0.0015, cob, c, plane='yz', steps=10, segs=3))
pot.append(tk.arc('handle', (0.085, 0.03, 0.065), 0.032, -80, 80, 0.007, por, c, plane='xz', steps=12, segs=6))
lid = [tk.lathe('lid', [(0.0, 0.0), (0.05, 0.0), (0.048, 0.008), (0.03, 0.018), (0.012, 0.022), (0.014, 0.035), (0.0, 0.038)], (0, 0.03, 0.118), por, c, segs=28, resample=3)]
lid.append(tk.arc('lid_band', (0, 0.03, 0.124), 0.04, 0, 360, 0.002, cob, c, plane='xy', steps=28, segs=3))
lid.append(tk.blob('knob_blue', (0, 0.03, 0.153), (0.008, 0.008, 0.006), cob, c, segs=10, rings=6))
K.piece('teapot', pot + lid)
cp = [(0.0, 0.0), (0.02, 0.0), (0.035, 0.03), (0.04, 0.05)]
for k, (x, y) in enumerate(((0.09, -0.08), (-0.06, -0.1))):
    cu = [tk.lathe('saucer', [(0.0, 0.0), (0.06, 0.0), (0.068, 0.01), (0.0, 0.004)], (x, y, 0), por, c, segs=24, resample=0)]
    cu.append(tk.lathe('cup', cp + [(0.037, 0.05), (0.0, 0.006)], (x, y, 0.006), por, c, segs=24, resample=3))
    cu.append(W.on_turned('cup_rose', W.radius_fn(cp), (x, y, 0.006), -math.pi / 2, 0.028, rose(0.009), step=0.0002))
    cu.append(tk.arc('cup_band', (x, y, 0.055), 0.04, 0, 360, 0.0015, cob, c, plane='xy', steps=24, segs=3))
    cu.append(tk.arc('saucer_band', (x, y, 0.008), 0.064, 0, 360, 0.0015, cob, c, plane='xy', steps=24, segs=3))
    cu.append(tk.arc('cup_handle', (x + 0.042, y, 0.035), 0.012, -90, 90, 0.003, por, c, plane='xz', steps=8, segs=4))
    K.piece('cup_%d' % (k + 1), cu)
sp = [(0.0, 0.0), (0.025, 0.0), (0.04, 0.025), (0.038, 0.05)]
sb = [tk.lathe('sugar_bowl', sp + [(0.0, 0.05)], (0.1, 0.1, 0), por, c, segs=24, resample=3)]
sb.append(W.on_turned('sugar_rose', W.radius_fn(sp), (0.1, 0.1, 0), -math.pi / 2, 0.027, rose(0.01), step=0.0002))
sb.append(tk.lathe('sugar_lid', [(0.0, 0.0), (0.04, 0.0), (0.02, 0.014), (0.008, 0.02), (0.0, 0.024)], (0.1, 0.1, 0.05), por, c, segs=24, resample=2))
sb.append(tk.blob('sugar_knob', (0.1, 0.1, 0.075), (0.006, 0.006, 0.005), cob, c, segs=8, rings=5))
K.piece('sugar_bowl', sb)
tk.join([W.floor_anchor('anchor', por)], 'gzhel_teapot')
K.mark('floor', (0.0, 0.03, 0.01))
K.mark('rim', (0.045, 0.03, 0.12))
K.mark('cup_1', (0.09, -0.08, 0.012))
K.mark('cup_2', (-0.06, -0.1, 0.012))
K.mark('cuprim', (0.09 + 0.037, -0.08, 0.054))
K.finish()
