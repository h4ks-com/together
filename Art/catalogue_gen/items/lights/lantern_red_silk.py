import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lantern_red_silk')
M = tk.mat
c = tk.col('item')

# A Chinese red silk lantern, hanging: a round body of red silk stretched over ribs (the ribs show as fine gold
# lines from cap to cap), black-and-gold turned caps top and bottom, the character 福 (good fortune) in gold on its
# side, a long red-and-gold tassel below and a cord with a hook above. It glows from inside.
silk = M('lamp_shade_red', '#D2232A', rough=0.7, paint=0.05, scale=6, emit='#FF5A3A', emit_strength=1.2)
gold = M('paint_lantern_gold', '#E0B04A', rough=0.4, paint=0.04, scale=6)
black = M('paint_lacquer_black', '#1E1514', rough=0.3, paint=0.04, scale=4)
tassel = M('fabric_tassel_red', '#C21F27', rough=0.8, paint=0.05, scale=8)
cord = M('fabric_cord_gold', '#D8A93E', rough=0.45, paint=0.04, scale=10)

Z = 0.32       # body's bottom
R = 0.17
prof = [(0.0, Z), (0.07, Z), (0.12, Z + 0.025), (0.155, Z + 0.07), (R, Z + 0.13), (0.155, Z + 0.19), (0.12, Z + 0.235), (0.07, Z + 0.26), (0.0, Z + 0.26)]
parts = [tk.lathe('body', prof, (0, 0, 0), silk, c, segs=48, resample=5, pleats=(16, 0.004))]
r_at = W.radius_fn(prof)
for k in range(16):
    a = 2 * math.pi * k / 16
    pts = [(math.cos(a) * (r_at(z) + 0.0015), math.sin(a) * (r_at(z) + 0.0015), z) for z in [Z + i * 0.26 / 16 for i in range(17)]]
    parts.append(tk.tube_path('rib', pts, 0.0012, gold, c, segs=4))
for z0, s in ((Z, -1), (Z + 0.26, 1)):
    parts.append(tk.lathe('cap', [(0.0, 0.0), (0.075, 0.0), (0.078, 0.008), (0.06, 0.018), (0.04, 0.026), (0.0, 0.028)], (0, 0, z0), black, c, segs=28, resample=3))
    if s < 0:
        tk.rot(parts[-1], rx=180, pivot=(0, 0, z0))
    parts.append(tk.arc('cap_gold', (0, 0, z0 + s * 0.005), 0.077, 0, 360, 0.003, gold, c, plane='xy', steps=40, segs=5))
# 福 on both faces, in a gold roundel
for a in (-math.pi / 2, math.pi / 2):
    parts.append(W.on_turned('fu_ring', r_at, (0, 0, 0), a, Z + 0.13, [('disc', 0, 0, 0.07, 0.07, gold), ('disc', 0, 0, 0.062, 0.062, silk)]))
    r = r_at(Z + 0.13) + 0.0015
    parts.append(W.glyphs('fu', '福', (math.cos(a) * r, math.sin(a) * r, Z + 0.13), (-math.sin(a), math.cos(a), 0), (0, 0, 1), 0.085, gold, depth=0.0))
# the tassel: a knot and a long skirt
parts += W.tassel('tassel', (0, 0, Z - 0.028), 0.2, tassel, gold, n=18, r=0.016)
# cord and hook up to the ceiling
parts.append(tk.rod('cord', (0, 0, Z + 0.286), (0, 0, Z + 0.43), 0.004, cord, c, segs=6))
parts.append(tk.arc('hook', (0, 0, Z + 0.45), 0.02, -90, 200, 0.003, black, c, plane='xz', steps=12, segs=6))
parts.append(W.floor_anchor('anchor', cord))
tk.join(parts, 'lantern_red_silk')
K.finish()
