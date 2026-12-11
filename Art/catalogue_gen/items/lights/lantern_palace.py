import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lantern_palace')
M = tk.mat
c = tk.col('item')

# A Chinese palace lantern (gongdeng): a hexagonal rosewood frame, its six sides glazed with silk panels painted with
# flowers and birds; a carved crown with six dragon-head brackets curling out, each hanging a red tassel; a skirt
# of beaded fringe round the bottom; a turned finial below; and a hanging chain above. It glows from inside.
wood = M('wood_hongmu', '#5B2A1F', rough=0.4, paint=0.05, scale=4)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05, scale=8)
silk = M('lamp_shade', '#F3E2B8', rough=0.7, paint=0.04, scale=6, emit='#FFD9A0', emit_strength=1.0)
paint_r = M('paint_silk_peony', '#C8435A', rough=0.7, paint=0.03)
paint_g = M('paint_silk_leaf', '#4C8A50', rough=0.7, paint=0.03)
paint_b = M('paint_silk_bird', '#3E6DB0', rough=0.7, paint=0.03)
tassel = M('fabric_tassel_red', '#C21F27', rough=0.8, paint=0.05, scale=8)
bead = M('glass_bead_red', '#B0242C', rough=0.2, paint=0.03, scale=6)
iron = M('metal_iron_black', '#2E2C2B', rough=0.6, paint=0.05, scale=5)

Z0, Z1 = 0.22, 0.6      # the glazed part
R = 0.17                # corner radius of the hexagon
parts = []
corners = [(math.cos(math.radians(60 * k + 30)) * R, math.sin(math.radians(60 * k + 30)) * R) for k in range(6)]
for x, y in corners:
    parts.append(W.bevbox('post', x - 0.012, y - 0.012, Z0 - 0.02, x + 0.012, y + 0.012, Z1 + 0.02, wood, bevel=0.003, segs=1))
for z in (Z0, Z1):
    for k in range(6):
        a, b = corners[k], corners[(k + 1) % 6]
        parts.append(tk.rod('rail', (a[0], a[1], z), (b[0], b[1], z), 0.012, wood, c, segs=6))
# the silk panels with their paintings, one to each side
for k in range(6):
    a, b = corners[k], corners[(k + 1) % 6]
    mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
    ang = math.atan2(my, mx)
    right = (-math.sin(ang), math.cos(ang), 0)
    w = math.hypot(b[0] - a[0], b[1] - a[1]) - 0.02
    sh = [('rect', 0, 0, w, Z1 - Z0 - 0.02, silk)]
    if k % 2 == 0:
        sh += W.flower_flat(-0.02, -0.05, 0.04, paint_r, gold, n=6) + [('disc', 0.03, -0.09, 0.03, 0.01, paint_g), ('disc', -0.05, -0.1, 0.03, 0.01, paint_g)]
        sh += [('disc', 0.03, 0.08, 0.025, 0.012, paint_b), ('disc', 0.05, 0.086, 0.008, 0.008, paint_b)]
    else:
        sh += [('rect', 0, -0.02, 0.006, 0.24, paint_g)] + [('disc', 0.02 * (-1) ** i, -0.12 + i * 0.05, 0.025, 0.008, paint_g) for i in range(5)]
    parts.append(W.flat('panel', (mx * 0.99, my * 0.99, (Z0 + Z1) / 2), right, (0, 0, 1), sh, c))
# crown: a stepped hexagonal cap with a gilt edge, and six dragon-head brackets
parts.append(tk.lathe('crown', [(0.0, Z1 + 0.02), (R + 0.03, Z1 + 0.02), (R + 0.035, Z1 + 0.04), (R - 0.02, Z1 + 0.07), (0.06, Z1 + 0.1), (0.03, Z1 + 0.12), (0.0, Z1 + 0.12)], (0, 0, 0), wood, c, segs=6, resample=0))
parts.append(tk.arc('crown_gilt', (0, 0, Z1 + 0.04), R + 0.035, 30, 390, 0.004, gold, c, plane='xy', steps=6, segs=5))
for x, y in corners:
    d = math.hypot(x, y)
    ux, uy = x / d, y / d
    pts = [(x, y, Z1 + 0.04), (x + ux * 0.06, y + uy * 0.06, Z1 + 0.07), (x + ux * 0.11, y + uy * 0.11, Z1 + 0.05), (x + ux * 0.12, y + uy * 0.12, Z1 + 0.01)]
    parts.append(tk.tube_path('dragon', tk.densify(pts, 3), [0.012, 0.012, 0.011, 0.01, 0.01, 0.009, 0.009, 0.01, 0.012, 0.013], wood, c, segs=8))
    parts.append(tk.blob('dragon_head', (x + ux * 0.12, y + uy * 0.12, Z1 + 0.005), (0.016, 0.016, 0.014), gold, c, segs=10, rings=6))
    parts += W.tassel('tassel', (x + ux * 0.12, y + uy * 0.12, Z1 - 0.01), 0.18, tassel, gold, n=12, r=0.011)
# beaded skirt round the bottom
for k in range(36):
    a = 2 * math.pi * k / 36
    x, y = math.cos(a) * (R - 0.01), math.sin(a) * (R - 0.01)
    for j in range(4):
        parts.append(tk.blob('bead', (x, y, Z0 - 0.03 - j * 0.016), (0.005, 0.005, 0.006), bead, c, segs=6, rings=4))
# base and finial
parts.append(tk.lathe('base', [(0.0, Z0 - 0.02), (R + 0.02, Z0 - 0.02), (R + 0.02, Z0 - 0.005), (0.0, Z0 - 0.005)], (0, 0, 0), wood, c, segs=6, resample=0))
parts.append(tk.lathe('finial', [(0.0, 0.0), (0.012, 0.0), (0.03, 0.03), (0.02, 0.07), (0.04, 0.1), (0.025, 0.13), (0.0, 0.13)], (0, 0, Z0 - 0.15), gold, c, segs=16, resample=3))
# chain to the ceiling
for k in range(6):
    parts.append(tk.arc('link', (0, 0, Z1 + 0.14 + k * 0.03), 0.012, 0, 360, 0.0025, iron, c, plane='xz' if k % 2 else 'yz', steps=10, segs=5))
parts.append(W.floor_anchor('anchor', iron))
tk.join(parts, 'lantern_palace')
K.finish()
