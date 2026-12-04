import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('balloons')
M = tk.mat
c = tk.col('item')
reds = [M('paint_balloon_%d' % i, h, rough=0.3, paint=0.03) for i, h in enumerate(['#FF8FB1', '#FF6B81', '#C9A6F2', '#FFB3D1', '#F78FA7'])]
string = M('fabric_balloon_string', '#FFFFFF', rough=0.9, paint=0.02)
weight = M('plastic_balloon_weight', '#F2F2F0', rough=0.4, paint=0.02)
rnd = random.Random(14)
parts = []


def heart(name, x, y, z, s, m, tilt):
    """A heart balloon: two round lobes on top, tapering to a point below, turned to face the viewer."""
    parts.append(tk.blob(name + '_l', (x - 0.085 * s, y, z + 0.035 * s), (0.092 * s, 0.075 * s, 0.092 * s), m, c, segs=20, rings=12))
    parts.append(tk.blob(name + '_r', (x + 0.085 * s, y, z + 0.035 * s), (0.092 * s, 0.075 * s, 0.092 * s), m, c, segs=20, rings=12))
    parts.append(tk.lathe(name + '_tip', [(0.0, -0.14 * s), (0.1 * s, -0.02 * s), (0.13 * s, 0.03 * s), (0.0, 0.03 * s)],
                          (x, y, z), m, c, segs=24, resample=0))
    parts.append(tk.blob(name + '_knot', (x, y, z - 0.16 * s), (0.012, 0.012, 0.012), string, c, segs=6, rings=4))


# a loose bunch of heart balloons floating above one weight on the ground
spots = [(-0.2, 0.05, 1.0, 0.95), (0.18, -0.05, 1.1, 1.0), (0.0, 0.12, 1.36, 0.9), (-0.1, -0.12, 0.7, 1.0), (0.22, 0.12, 0.76, 0.85),
         (0.0, -0.02, 0.46, 0.9), (-0.25, -0.15, 0.4, 0.8)]
for i, (x, y, z, s) in enumerate(spots):
    heart('hb%d' % i, x, y, z, s * 0.9, reds[i % len(reds)], rnd.uniform(-10, 10))
    # string from the knot down to the weight at the ground
    kx, kz = x, z - 0.16 * s * 0.9
    parts.append(tk.tube_path('string%d' % i, [(kx, y, kz), (kx * 0.5 + 0.02 * i, y * 0.5, kz * 0.5), (0.0, 0.0, 0.1)], 0.0045,
                              string, c, segs=5))
parts.append(tk.box('weight', -0.07, -0.07, 0.0, 0.07, 0.07, 0.09, weight, c, bevel=0.014, segs=3))
K.finish()
