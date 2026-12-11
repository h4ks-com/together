import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('khodiki_clock')
M = tk.mat
c = tk.col('item')

# Khodiki: the old Russian village wall clock (the Mayak kind): a small square pressed-tin face painted with
# roses round a white dial with black Roman numerals and fancy hands, under a little gabled roof; the
# brass pendulum swinging below on a rod; two cast-iron pine-cone weights on chains (one high, one low); and a
# sheet-tin cuckoo-less house front with a painted lambrequin edge. Hangs on the wall, facing out (-y).
tin = M('metal_tin_painted_green', '#2E5A3E', rough=0.4, paint=0.06, scale=5)
dial = M('ceramic_clock_face', '#F1ECE0', rough=0.3, paint=0.03)
black = M('paint_clock_black', '#141210', rough=0.4, paint=0.02)
red = M('paint_rose_red', '#C8202A', rough=0.4, paint=0.02)
pink = M('paint_rose_pink', '#E88A9A', rough=0.4, paint=0.02)
leaf = M('paint_leaf_green', '#5EA04A', rough=0.4, paint=0.02)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
brass = M('metal_brass', '#B48C3C', rough=0.3, paint=0.05)
iron = M('metal_iron_black', '#2E2C2B', rough=0.55, paint=0.08, scale=5)
chain = M('metal_chain', '#5A5C5E', rough=0.45, paint=0.04)

F = ((1, 0, 0), (0, 0, 1))
CZ = 1.0
W_, H_ = 0.2, 0.22
parts = [W.bevbox('case', -W_ / 2, -0.06, CZ, W_ / 2, 0.0, CZ + H_, tin, bevel=0.004, segs=1)]
# roof
parts.append(W.slab('roof', [(-W_ / 2 - 0.02, 0.0), (W_ / 2 + 0.02, 0.0), (0.0, 0.07)], (0, -0.065, CZ + H_), F[0], F[1], 0.07, tin, bev=0.003))
parts.append(W.flat('roof_paint', (0, -0.0653, CZ + H_), F[0], F[1], [('disc', 0, 0.025, 0.018, 0.018, gold)] + W.flower_flat(0, 0.025, 0.012, red, gold, n=5), c))
# lambrequin edge under the case
for k in range(7):
    x = -W_ / 2 + 0.015 + k * (W_ - 0.03) / 6
    parts.append(W.slab('lambrequin', [(-0.014, 0.0), (0.014, 0.0), (0.0, -0.02)], (x, -0.062, CZ), F[0], F[1], 0.002, tin, bev=0.0))
# the face: roses round the dial
sh = [('rect', 0, 0, W_ - 0.01, H_ - 0.01, tin)]
for (x, z) in ((-0.07, 0.075), (0.07, 0.075), (-0.07, -0.075), (0.07, -0.075)):
    sh += [('disc', x, z, 0.022, 0.016, leaf)] + W.flower_flat(x, z, 0.018, red, pink, n=6)
sh += [('disc', 0, 0, 0.072, 0.072, gold), ('disc', 0, 0, 0.068, 0.068, dial)]
parts.append(W.flat('face', (0, -0.0603, CZ + H_ / 2), F[0], F[1], sh, c, step=0.0002))
for k, num in enumerate(['XII', 'I', 'II', 'III', 'IIII', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']):
    a = math.pi / 2 - 2 * math.pi * k / 12
    parts.append(W.glyphs('numeral', num, (math.cos(a) * 0.053, -0.0612, CZ + H_ / 2 + math.sin(a) * 0.053 - 0.004), F[0], F[1], 0.011, black, depth=0.0, font='serif'))
hands = W.flat('hands', (0, -0.0614, CZ + H_ / 2), F[0], F[1], [('rect', 0.0, 0.022, 0.003, 0.044, black), ('disc', 0.0, 0.032, 0.005, 0.008, black), ('rect', 0.016, 0.009, 0.034, 0.0035, black), ('disc', 0, 0, 0.004, 0.004, brass)], c)
parts.append(hands)
# pendulum
pd = [tk.rod('pendulum_rod', (0, -0.03, CZ - 0.01), (0, -0.03, CZ - 0.3), 0.0018, brass, c, segs=4)]
pd.append(tk.lathe('pendulum_bob', [(0.0, -0.003), (0.035, -0.003), (0.035, 0.003), (0.0, 0.003)], (0, -0.03, CZ - 0.33), brass, c, segs=24, axis='y', resample=0))
pd.append(W.flat('bob_flower', (0, -0.0335, CZ - 0.33), F[0], F[1], W.flower_flat(0, 0, 0.016, red, gold, n=6), c))
K.part('pendulum', pd, kind='flap', hinge=(0, -0.03, CZ - 0.01), axis='y', angle=8)
# weights on chains: pine cones
for k, (x, drop) in enumerate(((-0.05, 0.25), (0.05, 0.55))):
    for j in range(int(drop / 0.012)):
        parts.append(tk.arc('link', (x, -0.03, CZ - 0.006 - j * 0.012), 0.005, 0, 360, 0.0011, chain, c, plane='xz' if j % 2 else 'yz', steps=8, segs=3))
    wz = CZ - drop - 0.02
    parts.append(tk.lathe('cone', [(0.0, 0.0), (0.012, 0.02), (0.02, 0.06), (0.018, 0.1), (0.008, 0.12), (0.0, 0.122)], (x, -0.03, wz - 0.12), iron, c, segs=16, resample=3))
    for row in range(7):
        for t in range(8):
            a = 2 * math.pi * (t + 0.5 * (row % 2)) / 8
            z = wz - 0.11 + row * 0.015
            rr = W.radius_fn([(0.0, 0.0), (0.012, 0.02), (0.02, 0.06), (0.018, 0.1), (0.008, 0.12)])(z - (wz - 0.12))
            parts.append(tk.blob('scale', (x + math.cos(a) * rr, -0.03 + math.sin(a) * rr, z), (0.006, 0.006, 0.004), iron, c, segs=5, rings=3))
    parts.append(tk.arc('cone_hook', (x, -0.03, wz + 0.006), 0.006, 0, 360, 0.0015, iron, c, plane='xz', steps=8, segs=3))
tk.join(parts, 'khodiki_clock')
K.finish()
