import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('coador_pano')
M = tk.mat
c = tk.col('item')

# Coffee made the old way: a cloth coffee sock (coador de pano), stained brown with use, hanging from its wire
# ring on a little wooden stand (two uprights, a crossbar, a hook), over a white enamel jug with a blue rim; a
# blue enamel kettle beside it and a tin of coffee with its lid.
wood = M('wood_stand_light', '#B9895A', rough=0.55, paint=0.05, scale=4)
cloth = M('fabric_coador_stained', '#C8A97E', rough=0.9, paint=0.06, scale=6)
cloth_top = M('fabric_coador_clean', '#EDE3CF', rough=0.9, paint=0.05, scale=6)
wire = M('metal_wire', '#9A9EA2', rough=0.35, paint=0.04)
enamel = M('metal_enamel_white', '#F1EFEA', rough=0.25, paint=0.04, scale=5)
rim = M('metal_enamel_blue', '#2D4E8C', rough=0.25, paint=0.03, scale=5)
tin = M('metal_tin_red', '#B8282A', rough=0.35, paint=0.05, scale=5)
tin_lid = M('metal_tin_gold', '#C9A040', rough=0.3, paint=0.04)
coffee = M('paint_coffee', '#3A2214', rough=0.15, paint=0.02)

# stand
parts = [W.bevbox('base', -0.1, -0.08, 0.0, 0.1, 0.08, 0.018, wood, bevel=0.004, segs=1)]
for x in (-0.085, 0.085):
    parts.append(W.bevbox('upright', x - 0.01, -0.01, 0.018, x + 0.01, 0.01, 0.3, wood, bevel=0.003, segs=1))
parts.append(W.bevbox('crossbar', -0.095, -0.012, 0.29, 0.095, 0.012, 0.31, wood, bevel=0.003, segs=1))
parts.append(tk.arc('hook', (0, 0, 0.27), 0.018, 180, 360, 0.002, wire, c, plane='xz', steps=10, segs=4))
parts.append(tk.rod('hook_stem', (0, 0, 0.29), (0, 0, 0.27), 0.002, wire, c, segs=4))
# coador: ring and handle, the sock hanging below
CZ = 0.25
parts.append(tk.arc('ring', (0, 0, CZ), 0.055, 0, 360, 0.0022, wire, c, plane='xy', steps=24, segs=4))
parts.append(tk.rod('ring_handle', (0, 0.055, CZ), (0, 0.0, 0.268), 0.002, wire, c, segs=4))
parts.append(tk.lathe('sock', [(0.055, 0.0), (0.054, -0.02), (0.045, -0.07), (0.03, -0.11), (0.012, -0.13), (0.0, -0.133)], (0, 0, CZ), cloth, c, segs=24, resample=3, pleats=(7, 0.04)))
parts.append(tk.lathe('sock_top', [(0.056, 0.002), (0.056, -0.012), (0.0555, -0.0125)], (0, 0, CZ), cloth_top, c, segs=24, resample=0))
# enamel jug below
jp = [(0.0, 0.0), (0.055, 0.0), (0.06, 0.03), (0.058, 0.09), (0.054, 0.11), (0.0, 0.11)]
parts.append(tk.lathe('jug', jp, (0, 0, 0.018), enamel, c, segs=28, resample=3))
parts.append(tk.arc('jug_rim', (0, 0, 0.128), 0.055, 0, 360, 0.0035, rim, c, plane='xy', steps=28, segs=5))
parts.append(W.flat('jug_coffee', (0, 0, 0.12), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.05, 0.05, coffee)], c))
parts.append(tk.arc('jug_handle', (0.062, 0, 0.075), 0.03, -80, 80, 0.005, enamel, c, plane='xz', steps=12, segs=6))
parts.append(K.sweep('jug_lip', [(-0.05, 0, 0.125), (-0.065, 0, 0.13)], [0.015, 0.008], [0.003, 0.003], enamel, c, n=8, resample=1))
# kettle and coffee tin beside it
kx = 0.21
kt = [tk.lathe('kettle', [(0.0, 0.0), (0.07, 0.0), (0.08, 0.03), (0.075, 0.08), (0.04, 0.11), (0.025, 0.115), (0.0, 0.118)], (kx, 0.02, 0.0), rim, c, segs=28, resample=3)]
kt.append(K.sweep('kettle_spout', [(kx - 0.07, 0.02, 0.05), (kx - 0.11, 0.02, 0.09), (kx - 0.125, 0.02, 0.11)], [0.014, 0.009, 0.006], [0.014, 0.009, 0.006], rim, c, n=12, resample=3))
kt.append(tk.arc('kettle_handle', (kx, 0.02, 0.13), 0.06, 0, 180, 0.005, enamel, c, plane='xz', steps=14, segs=6))
K.piece('kettle', kt)
tn = [tk.lathe('tin', [(0.0, 0.0), (0.045, 0.0), (0.045, 0.11), (0.0, 0.11)], (-0.19, 0.03, 0.0), tin, c, segs=28, resample=0)]
tn.append(tk.lathe('tin_lid', [(0.0, 0.0), (0.047, 0.0), (0.047, 0.015), (0.0, 0.015)], (-0.19, 0.03, 0.105), tin_lid, c, segs=28, resample=0))
tn.append(W.glyphs('tin_label', 'CAFÉ', (-0.19, 0.03 - 0.0455, 0.06), (1, 0, 0), (0, 0, 1), 0.02, tin_lid, depth=0.0, font='serif'))
K.piece('coffee_tin', tn)
tk.join(parts, 'coador_pano')
K.finish()
