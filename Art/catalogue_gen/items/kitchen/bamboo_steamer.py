import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('bamboo_steamer')
M = tk.mat
c = tk.col('item')

# A bamboo steamer: three round tiers of bent bamboo, each bound with split-cane stitching at its seam, a slatted
# floor in each; a domed woven lid with a criss-cross weave and a cane knot on top. The lid lifts off and things
# go into the top tier to steam.
bam = M('wood_bamboo_steamer', '#D8B477', rough=0.6, paint=0.05, scale=5)
bam_dk = M('wood_bamboo_band', '#B58D52', rough=0.6, paint=0.05, scale=5)
weave = M('wood_bamboo_weave', '#C9A266', rough=0.6, paint=0.05, scale=10)

R, TH = 0.13, 0.065
parts = []
for k in range(3):
    z = k * (TH - 0.006)
    parts.append(tk.lathe('tier', [(R - 0.008, z), (R, z), (R + 0.002, z + 0.004), (R + 0.002, z + TH - 0.004), (R, z + TH), (R - 0.008, z + TH), (R - 0.006, z)], (0, 0, 0), bam, c, segs=48, resample=0, closed=True))
    for zz in (z + 0.012, z + TH - 0.012):
        parts.append(tk.arc('band', (0, 0, zz), R + 0.003, 0, 360, 0.0025, bam_dk, c, plane='xy', steps=48, segs=4))
    # the stitched seam
    for j in range(6):
        parts.append(tk.rod('stitch', (R + 0.003, -0.008, z + 0.014 + j * 0.007), (R + 0.003, 0.008, z + 0.014 + j * 0.007), 0.0015, bam_dk, c, segs=4))
    for j in range(11):
        y = -R + 0.02 + j * (2 * R - 0.04) / 10
        w = math.sqrt(max(0.0, (R - 0.008) ** 2 - y * y))
        parts.append(W.bevbox('slat', -w, y - 0.007, z + 0.006, w, y + 0.007, z + 0.011, bam, bevel=0.001, segs=1))
    K.inside('tier_%d' % (k + 1), (-R * 0.65, -R * 0.65, z + 0.012), (R * 0.65, R * 0.65, z + TH - 0.004)) if k == 2 else None
# lid
LZ = 3 * (TH - 0.006)
lid = [tk.lathe('lid', [(0.0, LZ + 0.05), (0.06, LZ + 0.045), (0.11, LZ + 0.03), (R + 0.004, LZ + 0.012), (R + 0.006, LZ + 0.0), (R + 0.002, LZ - 0.006), (0.0, LZ + 0.04)], (0, 0, 0), weave, c, segs=48, resample=3)]
for k in range(12):
    a = math.pi * k / 12
    lid.append(tk.tube_path('lid_weave', [(math.cos(a) * r, math.sin(a) * r, LZ + 0.05 - 0.04 * (abs(r) / R) ** 2 + 0.0015) for r in [-R + 0.01 + i * (2 * R - 0.02) / 10 for i in range(11)]], 0.0015, bam_dk, c, segs=4))
lid.append(tk.arc('lid_rim', (0, 0, LZ + 0.003), R + 0.006, 0, 360, 0.004, bam_dk, c, plane='xy', steps=48, segs=5))
lid.append(tk.blob('knot', (0, 0, LZ + 0.055), (0.012, 0.012, 0.008), bam_dk, c, segs=10, rings=6))
K.part('lid', lid, kind='lid', hinge=(0, R, LZ), angle=100)
tk.join(parts, 'bamboo_steamer')
K.finish()
