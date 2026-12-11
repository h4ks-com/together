import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('drum_stool_porcelain')
M = tk.mat
c = tk.col('item')

# A Chinese porcelain garden seat in the shape of a barrel drum: bulging sides, a ring of raised bosses (the drum's
# nails) round the top and the bottom, a pair of pierced cash-coin openings, lion-mask handles, and blue-and-white
# painting: lotus scrolls round the belly, bands of key fret and petals, a lotus medallion on the top.
porc = M('ceramic_porcelain_white', '#F4F1EA', rough=0.2, paint=0.02, scale=6)
blue = M('ceramic_cobalt', '#25478F', rough=0.2, paint=0.04, scale=8)
blue_lt = M('ceramic_cobalt_wash', '#6C8CC8', rough=0.2, paint=0.04, scale=8)
dark = M('ceramic_porcelain_inside', '#C9C3B6', rough=0.4, paint=0.03, scale=6)

prof = [(0.0, 0.0), (0.15, 0.0), (0.155, 0.01), (0.17, 0.05), (0.2, 0.15), (0.205, 0.23), (0.2, 0.31), (0.17, 0.41), (0.155, 0.45), (0.15, 0.46), (0.0, 0.46)]
parts = [tk.lathe('drum', prof, (0, 0, 0), porc, c, segs=56, resample=5)]
r_at = W.radius_fn(prof)
# rings of bosses
for z in (0.06, 0.4):
    for k in range(22):
        a = 2 * math.pi * k / 22
        r = r_at(z)
        parts.append(tk.blob('boss', (math.cos(a) * r, math.sin(a) * r, z), (0.009, 0.009, 0.009), porc, c, segs=8, rings=5))
    parts.append(tk.arc('band', (0, 0, z + (0.025 if z < 0.2 else -0.025)), r_at(z + (0.025 if z < 0.2 else -0.025)) + 0.0005, 0, 360, 0.003, blue, c, plane='xy', steps=64, segs=5))
# painted belly: lotus scrolls (flowers and curling leaves) all round, and petal bands
for k in range(8):
    a = 2 * math.pi * k / 8
    parts.append(W.on_turned('lotus', r_at, (0, 0, 0), a, 0.23,
                             W.flower_flat(0, 0, 0.035, blue_lt, blue, n=8) + [('disc', 0.05, -0.02, 0.03, 0.01, blue), ('disc', -0.05, 0.02, 0.03, 0.01, blue)]))
    for z, s in ((0.12, -1), (0.34, 1)):
        parts.append(W.on_turned('petal', r_at, (0, 0, 0), a + math.pi / 8, z, [('disc', 0, 0, 0.03, 0.022, blue), ('disc', 0, -s * 0.004, 0.022, 0.014, porc)]))
# cash-coin openings either side: a round hole with a square in it, shown dark with a blue rim
for a in (0, math.pi):
    parts.append(W.on_turned('coin', r_at, (0, 0, 0), a, 0.23, [('disc', 0, 0, 0.045, 0.045, blue), ('disc', 0, 0, 0.038, 0.038, dark), ('rect', 0, 0, 0.026, 0.026, porc), ('rect', 0, 0, 0.016, 0.016, dark)]))
# lion-mask handles front and back
for a in (math.pi / 2, -math.pi / 2):
    x, y = math.cos(a) * 0.207, math.sin(a) * 0.207
    parts.append(tk.blob('lion', (x, y, 0.26), (0.03, 0.012, 0.03), porc, c, segs=12, rings=8))
    parts.append(tk.arc('lion_ring', (x * 1.06, y * 1.06, 0.225), 0.022, 0, 360, 0.004, porc, c, plane='xz', steps=16, segs=6))
# the top: a lotus medallion in a key-fret ring
parts.append(W.flat('top', (0, 0, 0.4605), (1, 0, 0), (0, 1, 0),
                    [('disc', 0, 0, 0.13, 0.13, blue), ('disc', 0, 0, 0.12, 0.12, porc), ('disc', 0, 0, 0.1, 0.1, blue_lt), ('disc', 0, 0, 0.092, 0.092, porc)] + W.flower_flat(0, 0, 0.07, blue, blue_lt, n=8), c))

tk.join(parts, 'drum_stool_porcelain')
K.finish()
