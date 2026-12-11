import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('erhu')
M = tk.mat
c = tk.col('item')

# An erhu standing in its stand: a hexagonal rosewood sound box with python skin stretched over the front (the
# scale pattern painted on it), a carved lattice back window; a long slim neck rising from it to a curved scroll
# head; two big tuning pegs through the neck near the top; the qianjin cord binding the strings to the neck; two
# strings down to a little bridge on the skin; the horsehair bow threaded between the strings, leaning; a small
# square of felt damping under the bridge. The stand is a turned rosewood base with a cradle and a neck rest.
rose = M('wood_rosewood', '#4E2518', rough=0.4, paint=0.05, scale=4)
rose_dk = M('wood_rosewood_dark', '#2E140D', rough=0.4, paint=0.05, scale=4)
skin = M('fabric_python_skin', '#C9B48A', rough=0.6, paint=0.05, scale=8)
scale_ = M('paint_python_scale', '#6E5432', rough=0.6, paint=0.03)
steel = M('metal_string', '#BFC3C6', rough=0.25, paint=0.03)
hair = M('fabric_horsehair', '#ECE6D6', rough=0.7, paint=0.03)
bamboo = M('wood_bow_bamboo', '#B99560', rough=0.5, paint=0.05, scale=5)
felt = M('fabric_felt_red', '#9C2A2A', rough=0.9, paint=0.04)
cord = M('fabric_cord_red', '#B32A2A', rough=0.7, paint=0.03)
bone = M('ceramic_bone', '#E7DDC6', rough=0.3, paint=0.03)

# stand
parts = [tk.lathe('stand_base', [(0.0, 0.0), (0.13, 0.0), (0.135, 0.012), (0.12, 0.024), (0.06, 0.03), (0.04, 0.045), (0.0, 0.045)], (0, 0, 0), rose_dk, c, segs=32, resample=3)]
parts.append(tk.lathe('stand_post', [(0.0, 0.0), (0.016, 0.0), (0.014, 0.1), (0.016, 0.2), (0.0, 0.2)], (-0.06, 0.0, 0.04), rose_dk, c, segs=14, resample=3))
parts.append(tk.arc('neck_rest', (-0.06, 0.0, 0.42), 0.025, 0, 180, 0.006, rose_dk, c, plane='yz', steps=10, segs=6))
parts.append(tk.rod('rest_rod', (-0.06, 0.0, 0.24), (-0.06, 0.0, 0.42), 0.008, rose_dk, c, segs=8))
# sound box: hexagonal drum, axis along y (skin facing -y, the player's side)
BZ = 0.12
R = 0.05
D = 0.13
hexs = [(math.cos(math.radians(60 * k)) * R, math.sin(math.radians(60 * k)) * R) for k in range(6)]
parts.append(W.slab('box', hexs, (0, -D / 2, BZ), (1, 0, 0), (0, 0, 1), D, rose, bev=0.002))
parts.append(W.slab('skin', [(x * 0.96, z * 0.96) for x, z in hexs], (0, -D / 2 - 0.002, BZ), (1, 0, 0), (0, 0, 1), 0.002, skin, bev=0.0))
sc = []
for i in range(-4, 5):
    for j in range(-4, 5):
        x, z = i * 0.011 + (j % 2) * 0.0055, j * 0.009
        if math.hypot(x, z) < R * 0.8:
            sc.append(('disc', x, z, 0.0045, 0.0035, scale_))
parts.append(W.flat('scales', (0, -D / 2 - 0.0021, BZ), (1, 0, 0), (0, 0, 1), sc, c))
parts += (lambda r: r if isinstance(r, list) else [r])(W.lattice('window', (0, D / 2 + 0.0005, BZ), (-1, 0, 0), (0, 0, 1), 0.06, 0.06, 0.015, 0.004, rose_dk, depth=0.003, frame=0.006))
# neck: rises from the box top through to a scroll head
NX = 0.0
NY = -D / 2 + 0.02
TOP = 0.82
parts.append(tk.rod('neck', (NX, NY, BZ - 0.05), (NX, NY, TOP), 0.011, rose, c, segs=10))
parts.append(tk.tube_path('scroll', tk.densify([(NX, NY, TOP - 0.01), (NX, NY - 0.01, TOP + 0.03), (NX, NY - 0.04, TOP + 0.045), (NX, NY - 0.05, TOP + 0.02)], 3), [0.012, 0.012, 0.011, 0.011, 0.01, 0.01, 0.012, 0.014, 0.015, 0.015], rose_dk, c, segs=10))
for k, z in enumerate((TOP - 0.07, TOP - 0.15)):
    parts.append(tk.lathe('peg', [(0.0, 0.0), (0.006, 0.0), (0.008, 0.035), (0.012, 0.045), (0.016, 0.08), (0.012, 0.1), (0.0, 0.102)], (NX - 0.03, NY, z), rose_dk, c, segs=12, axis='y', resample=3))
    tk.rot(parts[-1], rz=-90, pivot=(NX - 0.03, NY, z))
# qianjin and strings down to the bridge
QZ = 0.52
parts.append(tk.lathe('qianjin', [(0.0, 0.0), (0.014, 0.0), (0.014, 0.012), (0.0, 0.012)], (NX, NY, QZ), cord, c, segs=12, resample=0))
for k, dx in enumerate((-0.003, 0.003)):
    parts.append(tk.rod('string_top', (NX + dx, NY - 0.011, TOP - 0.07 - 0.08 * k), (NX + dx, NY - 0.012, QZ + 0.012), 0.0006, steel, c, segs=4))
    parts.append(tk.rod('string', (NX + dx, NY - 0.012, QZ), (NX + dx * 1.5, -D / 2 - 0.01, BZ + 0.008), 0.0006, steel, c, segs=4))
parts.append(W.bevbox('bridge', NX - 0.008, -D / 2 - 0.012, BZ, NX + 0.008, -D / 2 - 0.002, BZ + 0.01, bone, bevel=0.001, segs=1))
parts.append(W.bevbox('damper', NX - 0.014, -D / 2 - 0.006, BZ - 0.025, NX + 0.014, -D / 2 - 0.002, BZ - 0.002, felt, bevel=0.001, segs=1))
# the bow, threaded between the strings, leaning across
b0, b1 = (0.32, -D / 2 - 0.06, 0.06), (-0.35, -D / 2 - 0.004, 0.2)
bw = [tk.tube_path('bow_stick', [b0, ((b0[0] + b1[0]) / 2, (b0[1] + b1[1]) / 2 - 0.01, (b0[2] + b1[2]) / 2 + 0.03), b1], 0.004, bamboo, c, segs=6)]
bw.append(tk.rod('bow_hair', (b0[0] - 0.02, b0[1] + 0.003, b0[2] - 0.004), (b1[0] + 0.02, b1[1] + 0.003, b1[2] - 0.004), 0.0025, hair, c, segs=5))
bw.append(tk.lathe('frog', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.03), (0.0, 0.03)], (b0[0] - 0.03, b0[1], b0[2]), rose_dk, c, segs=8, axis='x', resample=0))
K.piece('bow', bw)
tk.join(parts, 'erhu')
K.finish()
