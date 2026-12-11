import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('balalaika')
M = tk.mat
c = tk.col('item')

# A prima balalaika leaning back on a stand: the triangular spruce soundboard (honey-toned, with a dark
# rosewood scratch plate and a rosette of small sound holes in a star), the back made of six maple staves (the
# ribs showing as darker lines), a long neck with fretboard and pearl dots, a carved headstock with three tuning
# pegs, three strings; red-and-gold painted folk flowers on the scratch plate. On a little black A-frame stand.
spruce = M('wood_spruce_top', '#E0B97A', rough=0.3, paint=0.05, scale=4)
maple = M('wood_maple_back', '#C58A4A', rough=0.3, paint=0.05, scale=4)
rib = M('wood_rib_dark', '#6E3E1E', rough=0.35, paint=0.04)
board = M('wood_rosewood_board', '#2E160E', rough=0.4, paint=0.05, scale=4)
fret = M('metal_fret', '#C9CCCF', rough=0.25, paint=0.03)
pearl = M('ceramic_mother_of_pearl', '#EDEBE3', rough=0.15, paint=0.03)
hole = M('paint_soundhole', '#140C08', rough=0.9, paint=0.03)
red = M('paint_folk_red', '#C8202A', rough=0.4, paint=0.03)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03)
string = M('metal_string', '#BFC3C6', rough=0.25, paint=0.03)
stand = M('paint_stand_black', '#1E1E1E', rough=0.4, paint=0.04)

# triangle body, apex up, top facing -y; z from 0 (bottom edge) up to 0.42 (apex)
BW, BH = 0.42, 0.42
D = 0.11
parts = []
tri = [(-BW / 2, 0.0), (BW / 2, 0.0), (0.0, BH)]
parts.append(W.slab('top', [(-BW / 2 + 0.002, 0.002), (BW / 2 - 0.002, 0.002), (0.0, BH - 0.003)], (0, -D / 2, 0), (1, 0, 0), (0, 0, 1), 0.003, spruce, bev=0.0015))
# the back: a shallow pyramid of staves from the triangle edges to a ridge
import bmesh
bm = bmesh.new()
A = bm.verts.new((-BW / 2, -D / 2 + 0.003, 0.0))
B = bm.verts.new((BW / 2, -D / 2 + 0.003, 0.0))
Cv = bm.verts.new((0.0, -D / 2 + 0.003, BH))
R0 = bm.verts.new((0.0, D / 2, 0.02))
R1 = bm.verts.new((0.0, D / 2 - 0.01, 0.12))
bm.faces.new((A, R0, R1))
bm.faces.new((B, R1, R0))
bm.faces.new((A, R1, Cv))
bm.faces.new((B, Cv, R1))
bm.faces.new((A, B, R0))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
back = W._ob('back', bm, maple)
back.modifiers.new('bev', 'BEVEL').width = 0.004
parts.append(back)
for p in ((-BW / 2, 0.0), (BW / 2, 0.0), (0.0, BH)):
    parts.append(tk.rod('rib', (p[0], -D / 2 + 0.004, p[1]), (0.0, D / 2 - 0.005, 0.07), 0.0018, rib, c, segs=4))
# scratch plate with painted flowers, and the star rosette of holes
parts.append(W.flat('plate', (0.06, -D / 2 - 0.0002, 0.06), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.07, 0.04, board)] + W.flower_flat(0.0, 0.0, 0.02, red, gold, n=6) + [('disc', 0.035, 0.01, 0.012, 0.005, gold), ('disc', -0.035, -0.005, 0.012, 0.005, gold)], c))
sh = [('disc', 0, 0, 0.004, 0.004, hole)]
for k in range(8):
    a = 2 * math.pi * k / 8
    sh.append(('disc', math.cos(a) * 0.014, math.sin(a) * 0.014, 0.0035, 0.0035, hole))
    sh.append(('disc', math.cos(a + 0.39) * 0.026, math.sin(a + 0.39) * 0.026, 0.003, 0.003, hole))
sh.append(('ring', 0, 0, 0.036, 0.003, gold))
parts.append(W.flat('rosette', (0.0, -D / 2 - 0.0002, 0.21), (1, 0, 0), (0, 0, 1), sh, c))
parts.append(W.bevbox('bridge', -0.03, -D / 2 - 0.009, 0.08, 0.03, -D / 2, 0.09, board, bevel=0.002, segs=1))
parts.append(W.bevbox('tailpiece', -0.02, -D / 2 - 0.006, 0.0, 0.02, -D / 2, 0.02, board, bevel=0.002, segs=1))
# neck from the apex
NZ1 = BH + 0.32
parts.append(W.bevbox('neck', -0.017, -D / 2 + 0.002, BH - 0.04, 0.017, -D / 2 + 0.028, NZ1, maple, bevel=0.006, segs=2))
parts.append(W.bevbox('fretboard', -0.019, -D / 2 - 0.005, BH - 0.12, 0.019, -D / 2 + 0.002, NZ1, board, bevel=0.0015, segs=1))
SL = 0.44
for k in range(1, 17):
    z = NZ1 - (SL - SL / (2 ** (k / 12)))
    if z < BH - 0.12:
        break
    parts.append(tk.rod('fret', (-0.019, -D / 2 - 0.0055, z), (0.019, -D / 2 - 0.0055, z), 0.0008, fret, c, segs=4))
    if k in (3, 5, 7, 10, 12):
        parts.append(W.flat('dot', (0, -D / 2 - 0.0052, z + 0.012), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.0028, 0.0028, pearl)], c))
parts.append(W.slab('head', [(-0.022, 0.0), (0.022, 0.0), (0.03, 0.12), (0.0, 0.14), (-0.03, 0.12)], (0, -D / 2 + 0.02, NZ1), (1, 0, 0), (0, 0, 1), 0.018, maple, bev=0.003))
parts.append(W.flat('head_paint', (0, -D / 2 + 0.0198, NZ1 + 0.07), (1, 0, 0), (0, 0, 1), W.flower_flat(0, 0.03, 0.01, red, gold, n=5), c))
for k, (x, z) in enumerate(((-0.026, NZ1 + 0.05), (0.026, NZ1 + 0.05), (-0.028, NZ1 + 0.095))):
    s = 1 if x > 0 else -1
    parts.append(tk.rod('peg_post', (x, -D / 2 + 0.01, z), (x + s * 0.02, -D / 2 + 0.01, z), 0.003, chrome, c, segs=6))
    parts.append(tk.blob('peg_key', (x + s * 0.026, -D / 2 + 0.01, z), (0.007, 0.003, 0.01), chrome, c, segs=8, rings=5))
for k in range(3):
    x = (k - 1) * 0.007
    parts.append(tk.rod('string', (x * 1.6, -D / 2 - 0.009, 0.02), (x, -D / 2 - 0.0095, 0.09), 0.0004, string, c, segs=3))
    parts.append(tk.rod('string', (x, -D / 2 - 0.0095, 0.09), (x, -D / 2 - 0.007, NZ1), 0.0004, string, c, segs=3))
# lean back on a stand
for o in parts:
    tk.rot(o, rx=-14, pivot=(0, 0, 0))
for s in (-1, 1):
    parts.append(tk.rod('stand_leg', (s * 0.15, -0.12, 0.0), (s * 0.05, 0.09, 0.4), 0.006, stand, c, segs=6))
    parts.append(tk.rod('stand_back', (s * 0.05, 0.18, 0.0), (s * 0.05, 0.09, 0.4), 0.006, stand, c, segs=6))
parts.append(tk.rod('cradle', (-0.17, -0.1, 0.03), (0.17, -0.1, 0.03), 0.008, stand, c, segs=8))
parts.append(tk.rod('stand_top', (-0.05, 0.09, 0.4), (0.05, 0.09, 0.4), 0.008, stand, c, segs=8))
tk.join(parts, 'balalaika')
K.finish()
