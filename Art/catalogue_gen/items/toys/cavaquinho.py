import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('cavaquinho')
M = tk.mat
c = tk.col('item')

# A cavaquinho on a little guitar stand: a small four-string guitar of the samba and choro roda, with a spruce
# top (natural, honey-toned), a sound hole with a rosette, a dark rosewood bridge and fingerboard with seventeen
# frets and pearl dots, a jacarandá back and sides with a cream binding round the edge, a slotted headstock with
# four tuners, and steel strings. It leans back in a folding A-frame stand.
top = M('wood_spruce_top', '#E0B97A', rough=0.3, paint=0.05, scale=4)
body = M('wood_jacaranda', '#4A2418', rough=0.3, paint=0.06, scale=4)
board = M('wood_rosewood_board', '#2E160E', rough=0.4, paint=0.05, scale=4)
binding = M('plastic_binding_cream', '#EDE2C6', rough=0.3, paint=0.03)
fret = M('metal_fret', '#C9CCCF', rough=0.25, paint=0.03)
pearl = M('ceramic_mother_of_pearl', '#EDEBE3', rough=0.15, paint=0.03)
hole = M('paint_soundhole', '#140C08', rough=0.9, paint=0.03)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
string = M('metal_string', '#BFC3C6', rough=0.25, paint=0.03)
stand = M('paint_stand_black', '#1E1E1E', rough=0.4, paint=0.04)
foam = M('plastic_stand_foam', '#2A2A2A', rough=0.9, paint=0.03)

# build lying in the xz plane facing -y (top towards -y), body at the bottom, then lean it back on the stand
import bmesh
C1, R1, C2, R2 = 0.118, 0.118, 0.262, 0.09     # lower bout, upper bout (centre height, radius)
ZT = C2 + R2
def half_w(z):
    w1 = math.sqrt(max(0.0, R1 * R1 - (z - C1) ** 2))
    w2 = math.sqrt(max(0.0, R2 * R2 - (z - C2) ** 2))
    return max(w1, w2) - 0.01 * math.exp(-((z - 0.2) / 0.025) ** 2)
def figure8(n=40):
    zs = [ZT * (1 - math.cos(math.pi * i / n)) / 2 for i in range(n + 1)]
    right = [(half_w(z), z) for z in zs]
    left = [(-half_w(z), z) for z in reversed(zs[1:-1])]
    return right + left
fig = figure8()
D = 0.065
BZ = 0.015
parts = []
parts.append(W.slab('body', [(x, z + BZ) for x, z in fig], (0, -D / 2, 0), (1, 0, 0), (0, 0, 1), D, body, bev=0.004))
parts.append(W.slab('top', [(x * 0.99, z + BZ) for x, z in fig], (0, -D / 2 - 0.0008, 0), (1, 0, 0), (0, 0, 1), 0.001, top, bev=0.0))
zs = [z for x, z in fig]
ztop = max(zs) + BZ
zbot = min(zs) + BZ
parts.append(W.flat('rosette', (0, -D / 2 - 0.0012, C2 + BZ - 0.01), (1, 0, 0), (0, 0, 1), [('ring', 0, 0, 0.034, 0.006, body), ('ring', 0, 0, 0.034, 0.002, binding), ('disc', 0, 0, 0.029, 0.029, hole)], c))
parts.append(W.bevbox('bridge', -0.04, -D / 2 - 0.007, zbot + 0.06, 0.04, -D / 2 - 0.001, zbot + 0.072, board, bevel=0.002, segs=1))
parts.append(W.bevbox('saddle', -0.03, -D / 2 - 0.009, zbot + 0.066, 0.03, -D / 2 - 0.007, zbot + 0.069, binding, bevel=0.0005, segs=1))
# neck and fingerboard up from the top of the body
NZ0, NZ1 = ztop - 0.02, ztop + 0.24
parts.append(W.bevbox('neck', -0.022, -D / 2 + 0.002, NZ0, 0.022, -D / 2 + 0.03, NZ1, body, bevel=0.006, segs=2))
parts.append(W.bevbox('fingerboard', -0.024, -D / 2 - 0.006, C2 + BZ + 0.03, 0.024, -D / 2 + 0.002, NZ1, board, bevel=0.0015, segs=1))
scale_len = 0.34
nut_z = NZ1
for k in range(1, 18):
    d = scale_len - scale_len / (2 ** (k / 12))
    z = nut_z - d
    if z < C2 + BZ + 0.03:
        break
    parts.append(tk.rod('fret', (-0.024, -D / 2 - 0.0065, z), (0.024, -D / 2 - 0.0065, z), 0.0009, fret, c, segs=4))
    if k in (5, 7, 10, 12, 15):
        parts.append(W.flat('dot', (0, -D / 2 - 0.0062, z + (scale_len / (2 ** ((k - 1) / 12)) - scale_len / (2 ** (k / 12))) / 2), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.003, 0.003, pearl)], c))
parts.append(W.bevbox('nut', -0.024, -D / 2 - 0.008, NZ1 - 0.003, 0.024, -D / 2 + 0.002, NZ1, binding, bevel=0.0005, segs=1))
# headstock (slotted) with four tuners
parts.append(W.slab('head', [(-0.03, 0.0), (0.03, 0.0), (0.034, 0.14), (0.0, 0.155), (-0.034, 0.14)], (0, -D / 2 + 0.018, NZ1), (1, 0, 0), (0, 0, 1), 0.016, body, bev=0.003))
for s in (-1, 1):
    parts.append(W.flat('slot', (s * 0.012, -D / 2 + 0.0175, NZ1 + 0.07), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.008, 0.1, hole)], c))
    for k in range(2):
        z = NZ1 + 0.045 + k * 0.05
        parts.append(tk.rod('tuner_post', (s * 0.034, -D / 2 + 0.026, z), (s * 0.05, -D / 2 + 0.026, z), 0.003, chrome, c, segs=6))
        parts.append(tk.blob('tuner_key', (s * 0.056, -D / 2 + 0.026, z), (0.006, 0.003, 0.009), chrome, c, segs=8, rings=5))
# strings
for k in range(4):
    x0 = -0.009 + k * 0.006
    parts.append(tk.rod('string', (x0 * 1.4, -D / 2 - 0.0095, zbot + 0.068), (x0, -D / 2 - 0.0085, NZ1), 0.0004, string, c, segs=3))
    parts.append(tk.rod('string_head', (x0, -D / 2 - 0.0085, NZ1), ((-1 if k < 2 else 1) * 0.012, -D / 2 + 0.01, NZ1 + 0.045 + (k % 2) * 0.05), 0.0004, string, c, segs=3))
# lean back 15 degrees on a stand
lean = 15
inst = list(parts)
for o in inst:
    tk.rot(o, rx=-lean, pivot=(0, 0, 0))
parts = inst
SB = [(-0.13, 0.0), (0.13, 0.0)]
for s in (-1, 1):
    parts.append(tk.rod('stand_leg', (s * 0.12, -0.1, 0.0), (s * 0.05, 0.06, 0.32), 0.006, stand, c, segs=6))
    parts.append(tk.rod('stand_back', (s * 0.05, 0.12, 0.0), (s * 0.05, 0.06, 0.32), 0.006, stand, c, segs=6))
    parts.append(tk.rod('cradle_arm', (s * 0.12, -0.1, 0.0), (s * 0.08, -0.07, 0.05), 0.006, stand, c, segs=6))
parts.append(tk.rod('cradle', (-0.09, -0.07, 0.05), (0.09, -0.07, 0.05), 0.007, foam, c, segs=8))
parts.append(tk.rod('stand_top', (-0.05, 0.06, 0.32), (0.05, 0.06, 0.32), 0.008, foam, c, segs=8))
tk.join(parts, 'cavaquinho')
K.finish()
