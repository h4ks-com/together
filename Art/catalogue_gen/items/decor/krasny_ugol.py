import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('krasny_ugol')
M = tk.mat
c = tk.col('item')

# The krasny ugol ('beautiful corner'): a carved triangular corner shelf (bozhnitsa) fixed high in the corner of
# the room, its front edge cut in a scalloped fretwork valance; on it an icon of the Mother of God in a gilt
# frame (dark red-and-blue robes, gold ground and halo), leaning back; a ruby-glass lampada hanging on three
# chains in front of it with a little flame; and an embroidered white rushnyk towel with red cross-stitch ends
# draped over the top of the icon and hanging down both sides. The two backs go into the corner (+x and +y).
wood = M('wood_corner_shelf', '#8A5A34', rough=0.5, paint=0.05, scale=4)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
gold_dk = M('paint_icon_gold', '#C29236', rough=0.45, paint=0.04)
robe = M('paint_icon_maphorion', '#7A2224', rough=0.6, paint=0.04)
robe_b = M('paint_icon_blue', '#28457A', rough=0.6, paint=0.04)
skin = M('paint_icon_skin', '#B5875A', rough=0.6, paint=0.04)
dark = M('paint_icon_dark', '#2A1E16', rough=0.6, paint=0.03)
red = M('paint_icon_red', '#B02A26', rough=0.6, paint=0.03)
linen = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)
stitch = M('fabric_cross_stitch_red', '#B8202A', rough=0.8, paint=0.03)
ruby = M('glass_ruby', '#A01624', rough=0.1, paint=0.02, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05)
flame = M('lamp_flame', '#FFB04A', rough=0.6, emit='#FFB04A', emit_strength=3.0)

# Corner at (+X, +Y): the shelf is a right triangle against both walls
C = 0.32
SZ = 0.6
parts = [W.slab('shelf', [(0, 0), (-C, 0), (0, -C)], (C / 2, C / 2, SZ), (1, 0, 0), (0, 1, 0), 0.025, wood, bev=0.003)]
# scalloped valance along the hypotenuse
for k in range(9):
    u = (k + 0.5) / 9
    p = (C / 2 - C * u, C / 2 - C * (1 - u), SZ - 0.025)
    parts.append(tk.arc('valance', p, 0.02, 180, 360, 0.004, wood, c, plane='xz', steps=8, segs=4))
    tk.rot(parts[-1], rz=-45, pivot=p)
parts.append(tk.rod('valance_bar', (C / 2 - C, C / 2, SZ - 0.027), (C / 2, C / 2 - C, SZ - 0.027), 0.006, wood, c, segs=6))
for p in ((C / 2 - C + 0.03, C / 2 - 0.02), (C / 2 - 0.02, C / 2 - C + 0.03)):
    parts.append(tk.lathe('bracket', [(0.0, 0.0), (0.012, 0.0), (0.016, 0.06), (0.0, 0.12)], (p[0], p[1], SZ - 0.12), wood, c, segs=8, resample=2))
# the icon, standing diagonally on the shelf, facing out of the corner (towards -x,-y)
IW, IH = 0.2, 0.27
ic = (C / 2 - 0.1, C / 2 - 0.1, SZ)
right = (math.cos(math.radians(-45)), math.sin(math.radians(-45)), 0)    # across the corner
nrm = (-0.7071, -0.7071, 0)
up = (0, 0, 1)
parts.append(W.slab('icon_board', [(-IW / 2, 0), (IW / 2, 0), (IW / 2, IH), (-IW / 2, IH)], ic, (-right[0], -right[1], 0), up, 0.02, gold, bev=0.003))
o = (ic[0] + nrm[0] * 0.0005, ic[1] + nrm[1] * 0.0005, ic[2])
rgt = (-right[0], -right[1], 0)
sh = [('rect', 0, IH / 2, IW - 0.02, IH - 0.02, gold_dk), ('rect', 0, IH / 2, IW - 0.035, IH - 0.035, gold)]
sh += [('disc', 0, IH * 0.68, 0.055, 0.055, gold_dk), ('disc', 0, IH * 0.68, 0.05, 0.05, gold)]
sh += [('disc', 0, IH * 0.38, 0.08, 0.11, robe), ('disc', 0, IH * 0.62, 0.05, 0.06, robe)]
sh += [('disc', 0, IH * 0.67, 0.025, 0.032, skin), ('disc', 0.035, IH * 0.42, 0.03, 0.045, robe_b), ('disc', 0.035, IH * 0.5, 0.014, 0.017, skin)]
sh += [('disc', -0.008, IH * 0.68, 0.003, 0.002, dark), ('disc', 0.008, IH * 0.68, 0.003, 0.002, dark), ('disc', -0.045, IH * 0.6, 0.004, 0.004, gold), ('disc', 0.045, IH * 0.6, 0.004, 0.004, gold)]
sh += [('rect', -0.07, IH - 0.035, 0.03, 0.012, red), ('rect', 0.07, IH - 0.035, 0.03, 0.012, red)]
parts.append(W.flat('icon_paint', o, rgt, up, sh, c, step=0.0002))
# rushnyk draped over the top of the icon and down both sides
for s in (-1, 1):
    top = (ic[0] + rgt[0] * s * 0.08, ic[1] + rgt[1] * s * 0.08, SZ + IH + 0.01)
    pts = [top, (top[0] + rgt[0] * s * 0.06 + nrm[0] * 0.02, top[1] + rgt[1] * s * 0.06 + nrm[1] * 0.02, SZ + IH - 0.03), (top[0] + rgt[0] * s * 0.1 + nrm[0] * 0.04, top[1] + rgt[1] * s * 0.1 + nrm[1] * 0.04, SZ - 0.1), (top[0] + rgt[0] * s * 0.11 + nrm[0] * 0.04, top[1] + rgt[1] * s * 0.11 + nrm[1] * 0.04, SZ - 0.3)]
    parts.append(K.sweep('rushnyk', tk.densify(pts, 3), [0.07] * 10, [0.002] * 10, linen, c, n=4, resample=1, side=rgt))
    end = pts[-1]
    for j in range(5):
        z = end[2] + 0.02 + j * 0.018
        parts.append(W.flat('rushnyk_stitch', (end[0] + nrm[0] * 0.0025, end[1] + nrm[1] * 0.0025, z), rgt, up, [('rect', 0, 0, 0.06, 0.004 if j % 2 else 0.008, stitch)] + ([('disc', (i - 2) * 0.012, 0, 0.004, 0.004, stitch) for i in range(5)] if j == 2 else []), c))
parts.append(K.sweep('rushnyk_top', [(ic[0] + rgt[0] * -0.08, ic[1] + rgt[1] * -0.08, SZ + IH + 0.01), (ic[0] + nrm[0] * 0.01, ic[1] + nrm[1] * 0.01, SZ + IH + 0.02), (ic[0] + rgt[0] * 0.08, ic[1] + rgt[1] * 0.08, SZ + IH + 0.01)], [0.07] * 3, [0.002] * 3, linen, c, n=4, resample=3, side=(0, 0, 1)))
# lampada on chains from a little bracket
L = (ic[0] + nrm[0] * 0.14, ic[1] + nrm[1] * 0.14, SZ + 0.12)
parts.append(tk.rod('lamp_arm', (C / 2 - 0.02, C / 2 - 0.02, SZ + IH + 0.05), (L[0], L[1], SZ + IH + 0.05), 0.004, brass, c, segs=6))
parts.append(tk.lathe('lampada', [(0.0, 0.0), (0.02, 0.005), (0.032, 0.03), (0.03, 0.055), (0.028, 0.06), (0.0, 0.05)], (L[0], L[1], L[2] - 0.06), ruby, c, segs=20, resample=2, pleats=(10, 0.04)))
parts.append(tk.lathe('lampada_holder', [(0.026, 0.0), (0.034, 0.0), (0.034, 0.006), (0.026, 0.006)], (L[0], L[1], L[2] - 0.006), brass, c, segs=20, resample=0, closed=True))
parts.append(tk.lathe('lampada_flame', [(0.0, 0.0), (0.005, 0.003), (0.004, 0.012), (0.0, 0.022)], (L[0], L[1], L[2] - 0.01), flame, c, segs=8, resample=2))
for k in range(3):
    a = 2 * math.pi * k / 3
    p = (L[0] + math.cos(a) * 0.032, L[1] + math.sin(a) * 0.032, L[2])
    parts.append(tk.rod('chain', p, (L[0], L[1], SZ + IH + 0.045), 0.0012, brass, c, segs=4))
K.mark('light', (L[0], L[1], L[2]))
tk.join(parts, 'krasny_ugol')
K.finish()
