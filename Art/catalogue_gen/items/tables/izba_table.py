import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('izba_table')
M = tk.mat
c = tk.col('item')
random.seed(101)

# The izba table that stands in the red corner: a heavy pine table on splayed turned legs joined low by
# stretchers, under a white linen tablecloth that hangs down a hand's breadth all round with a deep border of
# red cross-stitch (geometric rhombs and the 'bereginya' figure) and a lace edge.
wood = M('wood_pine_old', '#B98A56', rough=0.6, paint=0.08, scale=4)
linen = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)
red = M('fabric_cross_stitch_red', '#B8202A', rough=0.8, paint=0.03)
black = M('fabric_cross_stitch_black', '#1E1A18', rough=0.8, paint=0.03)
lace = M('fabric_lace_white', '#F6F2EA', rough=0.85, paint=0.04)

L, D, H = 1.6, 0.85, 0.76
DROP = 0.2
parts = [W.bevbox('top', -L / 2, -D / 2, H - 0.05, L / 2, D / 2, H - 0.005, wood, bevel=0.006, segs=1)]
for sx in (-1, 1):
    for sy in (-1, 1):
        top = (sx * (L / 2 - 0.12), sy * (D / 2 - 0.1), H - 0.05)
        parts.append(tk.lathe('leg', [(0.0, 0.0), (0.035, 0.0), (0.03, 0.06), (0.04, 0.09), (0.028, 0.15), (0.03, 0.45), (0.04, 0.5), (0.035, 0.6), (0.04, H - 0.05), (0.0, H - 0.05)], (top[0] + sx * 0.03, top[1] + sy * 0.02, 0.0), wood, c, segs=10, resample=2))
    parts.append(W.bevbox('stretcher_end', sx * (L / 2 - 0.09) - 0.02, -D / 2 + 0.1, 0.12, sx * (L / 2 - 0.09) + 0.02, D / 2 - 0.1, 0.16, wood, bevel=0.004, segs=1))
parts.append(W.bevbox('stretcher_long', -L / 2 + 0.09, -0.02, 0.12, L / 2 - 0.09, 0.02, 0.16, wood, bevel=0.004, segs=1))
# tablecloth: top sheet plus four hanging sides with a little flare
CL, CD = L + 0.04, D + 0.04
parts.append(W.bevbox('cloth_top', -CL / 2, -CD / 2, H - 0.005, CL / 2, CD / 2, H, linen, bevel=0.002, segs=1))
for (o, right, w) in (((0, -CD / 2, H), (1, 0, 0), CL), ((0, CD / 2, H), (-1, 0, 0), CL), ((CL / 2, 0, H), (0, 1, 0), CD), ((-CL / 2, 0, H), (0, -1, 0), CD)):
    nrm = (right[1], -right[0], 0)
    # hanging side, flaring out slightly at the bottom
    out = [(-w / 2, 0.0), (w / 2, 0.0), (w / 2 + 0.01, -DROP), (-w / 2 - 0.01, -DROP)]
    parts.append(W.slab('cloth_side', out, o, right, (nrm[0] * 0.08, nrm[1] * 0.08, 1), 0.002, linen, bev=0.0))
    # embroidered border band: rhombs and little figures
    sh = [('rect', 0, -DROP + 0.075, w - 0.02, 0.003, red), ('rect', 0, -DROP + 0.025, w - 0.02, 0.003, red)]
    n = int(w / 0.05)
    for k in range(n):
        x = -w / 2 + 0.025 + k * (w - 0.05) / max(1, n - 1)
        sh += [('disc', x, -DROP + 0.05, 0.016, 0.016, red, 0, 360)]
        sh += [('disc', x, -DROP + 0.05, 0.009, 0.009, linen)]
        sh += [('disc', x, -DROP + 0.05, 0.004, 0.004, black if k % 2 else red)]
    pos = (o[0] + nrm[0] * 0.0025 + nrm[0] * 0.08 * DROP * 0.0, o[1] + nrm[1] * 0.0025, o[2])
    f = W.flat('cloth_border', pos, right, (nrm[0] * 0.08, nrm[1] * 0.08, 1), sh, c, step=0.0002)
    parts.append(f)
    for k in range(int(w / 0.02)):
        x = -w / 2 + 0.01 + k * 0.02
        p = (o[0] + right[0] * x + nrm[0] * (0.08 * DROP + 0.002), o[1] + right[1] * x + nrm[1] * (0.08 * DROP + 0.002), H - DROP - 0.006)
        parts.append(tk.blob('lace', p, (0.008, 0.008, 0.008), lace, c, segs=6, rings=4))
K.inside('top', (-L / 2 + 0.04, -D / 2 + 0.04, H + 0.001), (L / 2 - 0.04, D / 2 - 0.04, H + 0.4))
tk.join(parts, 'izba_table')
K.finish()
