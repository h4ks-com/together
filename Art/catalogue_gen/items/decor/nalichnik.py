import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('nalichnik')
M = tk.mat
c = tk.col('item')

# A nalichnik: the carved wooden window surround of a Russian village house, here mounted on the wall round a
# window opening (or as decoration): painted white over a blue ground so the fretwork reads; a tall pointed
# 'kokoshnik' crown at the top full of pierced scrolls and a sun, carved side boards with climbing vines, a
# shaped sill board below with a hanging fringe of pendants, and a pair of painted shutters folded open beside
# it (blue panels with white flowers). Flat against the wall, facing out (-y).
white = M('paint_nalichnik_white', '#F1EFE9', rough=0.5, paint=0.06, scale=5)
blue = M('paint_nalichnik_blue', '#2E6AB0', rough=0.5, paint=0.06, scale=5)
blue_dk = M('paint_shutter_blue', '#1E4E8E', rough=0.5, paint=0.05)
yellow = M('paint_folk_yellow', '#E6B83A', rough=0.5, paint=0.04)
red = M('paint_folk_red', '#C8202A', rough=0.5, paint=0.04)
glass = M('glass_window_dark', '#3A4A52', rough=0.05, paint=0.02)
frame = M('paint_frame_white', '#E9E4D8', rough=0.5, paint=0.05)

F = ((1, 0, 0), (0, 0, 1))
OW, OH = 0.7, 0.95     # the window opening
Z0 = 0.2
parts = []
# the window itself: glass with a cross frame
parts.append(W.bevbox('glass', -OW / 2, 0.0, Z0, OW / 2, 0.005, Z0 + OH, glass, bevel=0.0, segs=1))
parts.append(W.bevbox('frame_v', -0.02, -0.02, Z0, 0.02, 0.0, Z0 + OH, frame, bevel=0.003, segs=1))
parts.append(W.bevbox('frame_h', -OW / 2, -0.02, Z0 + OH * 0.68 - 0.02, OW / 2, 0.0, Z0 + OH * 0.68 + 0.02, frame, bevel=0.003, segs=1))
# side boards with vines
for s in (-1, 1):
    x = s * (OW / 2 + 0.07)
    parts.append(W.bevbox('side_board', x - 0.07, -0.03, Z0 - 0.04, x + 0.07, 0.0, Z0 + OH + 0.04, blue, bevel=0.004, segs=1))
    sh = [('rect', 0, OH / 2, 0.1, OH, white), ('rect', 0, OH / 2, 0.08, OH - 0.02, blue)]
    for k in range(8):
        z = 0.06 + k * 0.11
        sh += [('disc', 0.02 * (1 if k % 2 else -1), z, 0.025, 0.012, white), ('disc', -0.015 * (1 if k % 2 else -1), z + 0.04, 0.008, 0.008, white)]
    sh.append(('rect', 0, OH / 2, 0.006, OH - 0.06, white))
    parts.append(W.flat('side_carving', (x, -0.0303, Z0), F[0], F[1], sh, c, step=0.0002))
# kokoshnik crown: a pointed board with pierced scrolls and a sun
CZ = Z0 + OH + 0.04
crown = [(-OW / 2 - 0.16, 0.0), (OW / 2 + 0.16, 0.0), (OW / 2 + 0.16, 0.06), (OW / 2 + 0.06, 0.1), (0.2, 0.2), (0.0, 0.36), (-0.2, 0.2), (-OW / 2 - 0.06, 0.1), (-OW / 2 - 0.16, 0.06)]
parts.append(W.slab('crown', crown, (0, -0.03, CZ), F[0], F[1], 0.03, white, bev=0.004))
sh = [('disc', 0, 0.17, 0.08, 0.08, blue), ('disc', 0, 0.17, 0.05, 0.05, yellow)]
for k in range(12):
    a = 2 * math.pi * k / 12
    sh.append(('disc', math.cos(a) * 0.065, 0.17 + math.sin(a) * 0.065, 0.012, 0.006, yellow))
for s in (-1, 1):
    for k in range(3):
        x = s * (0.15 + k * 0.1)
        sh += [('disc', x, 0.06 + (0.02 if k == 0 else 0), 0.035, 0.025, blue), ('disc', x + s * 0.01, 0.065, 0.02, 0.012, white), ('disc', x - s * 0.012, 0.05, 0.008, 0.008, red)]
parts.append(W.flat('crown_fret', (0, -0.0303, CZ), F[0], F[1], sh, c, step=0.0002))
parts.append(tk.lathe('finial', [(0.0, 0.0), (0.014, 0.0), (0.02, 0.03), (0.008, 0.06), (0.012, 0.07), (0.0, 0.1)], (0, -0.015, CZ + 0.36), white, c, segs=10, resample=2))
# sill board with a fringe of pendants
SZ = Z0 - 0.04
parts.append(W.bevbox('sill', -OW / 2 - 0.16, -0.06, SZ - 0.05, OW / 2 + 0.16, 0.0, SZ, white, bevel=0.006, segs=2))
for k in range(13):
    x = -OW / 2 - 0.12 + k * (OW + 0.24) / 12
    parts.append(W.slab('pendant', [(-0.03, 0.0), (0.03, 0.0), (0.02, -0.04), (0.0, -0.07), (-0.02, -0.04)], (x, -0.04, SZ - 0.05), F[0], F[1], 0.015, white, bev=0.002))
    parts.append(W.flat('pendant_dot', (x, -0.0405, SZ - 0.09), F[0], F[1], [('disc', 0, 0, 0.008, 0.008, blue)], c))
# shutters folded open, either side
for s in (-1, 1):
    x0 = s * (OW / 2 + 0.15)
    x1 = s * (OW / 2 + 0.15 + OW / 2)
    lo, hi = min(x0, x1), max(x0, x1)
    parts.append(W.bevbox('shutter', lo, -0.025, Z0, hi, 0.0, Z0 + OH, blue_dk, bevel=0.004, segs=1))
    cx = (lo + hi) / 2
    sh = [('rect', 0, 0, OW / 2 - 0.06, OH - 0.08, white), ('rect', 0, 0, OW / 2 - 0.08, OH - 0.1, blue_dk)]
    sh += W.flower_flat(0, 0.15, 0.07, white, yellow, n=8) + W.flower_flat(0, -0.18, 0.05, white, red, n=6)
    sh += [('disc', 0.06, -0.02, 0.05, 0.015, white), ('disc', -0.06, 0.0, 0.05, 0.015, white), ('rect', 0, -0.02, 0.005, 0.2, white)]
    parts.append(W.flat('shutter_paint', (cx, -0.0253, Z0 + OH / 2), F[0], F[1], sh, c, step=0.0002))
tk.join(parts, 'nalichnik')
K.finish()
