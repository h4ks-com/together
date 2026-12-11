import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('altar_table')
M = tk.mat
c = tk.col('item')

# A qiaotou'an altar table in huanghuali: a long narrow top whose ends sweep up into everted flanges, a deep apron
# with cloud-scroll spandrels at the legs, recessed legs splayed slightly, each pair joined by a carved openwork
# end panel (a ruyi-cloud motif) and standing on a shoe-foot runner. Plain on top, ready for a vase or an
# incense burner.
wood = M('wood_huanghuali', '#9A5E2E', rough=0.35, paint=0.06, scale=4)
wood_dk = M('wood_huanghuali_dark', '#6C3E1E', rough=0.4, paint=0.06, scale=4)

L, D, H = 1.9, 0.42, 0.86
T = 0.04
parts = []
# top with everted ends: a slab whose end profile curls up
prof = [(-L / 2, H - T), (L / 2, H - T), (L / 2 + 0.03, H + 0.03), (L / 2 + 0.05, H + 0.06), (L / 2 + 0.03, H + 0.055), (L / 2 - 0.02, H), (-L / 2 + 0.02, H), (-L / 2 - 0.03, H + 0.055), (-L / 2 - 0.05, H + 0.06), (-L / 2 - 0.03, H + 0.03)]
parts.append(W.slab('top', prof, (0, -D / 2, 0), (1, 0, 0), (0, 0, 1), D, wood, bev=0.004))
# apron front and back
for y in (-D / 2 + 0.02, D / 2 - 0.04):
    parts.append(W.bevbox('apron', -L / 2 + 0.12, y, H - T - 0.08, L / 2 - 0.12, y + 0.02, H - T, wood, bevel=0.003, segs=1))
    for sx in (-1, 1):
        x = sx * (L / 2 - 0.2)
        sp = [(0, 0), (0.12, 0), (0.1, -0.02), (0.06, -0.025), (0.04, -0.05), (0.02, -0.07), (0.0, -0.08)]
        sp = [(x - sx * 0.025 - sx * u, v) for u, v in sp] if True else sp
        parts.append(W.slab('spandrel', [(u, v) for u, v in sp], (0, y, H - T - 0.08), (1, 0, 0), (0, 0, 1), 0.02, wood, bev=0.002) if sx < 0 else W.slab('spandrel', [(u, v) for u, v in reversed(sp)], (0, y, H - T - 0.08), (1, 0, 0), (0, 0, 1), 0.02, wood, bev=0.002))
# legs: recessed from the ends, a little splayed, oval in section (rods)
LX = L / 2 - 0.2
for sx in (-1, 1):
    for sy in (-1, 1):
        top = (sx * LX, sy * (D / 2 - 0.05), H - T)
        bot = (sx * (LX + 0.03), sy * (D / 2 - 0.035), 0.05)
        parts.append(tk.rod('leg', top, bot, 0.022, wood, c, segs=12))
    # shoe-foot runner
    parts.append(W.bevbox('runner', sx * (LX + 0.03) - 0.03, -D / 2 + 0.01, 0.0, sx * (LX + 0.03) + 0.03, D / 2 - 0.01, 0.05, wood_dk, bevel=0.006, segs=2))
    # openwork end panel between the legs: a frame and a ruyi cloud
    xp = sx * (LX + 0.012)
    zf0, zf1 = 0.12, H - T - 0.1
    for z in (zf0, zf1):
        parts.append(W.bevbox('end_rail', xp - 0.012, -D / 2 + 0.06, z - 0.012, xp + 0.012, D / 2 - 0.06, z + 0.012, wood, bevel=0.002, segs=1))
    # ruyi: a heart-shaped cloud head and scroll, in the middle of the panel, made of short tubes
    cz = (zf0 + zf1) / 2
    for half in (-1, 1):
        pts = [(xp, 0.0, cz - 0.15), (xp, half * 0.05, cz - 0.08), (xp, half * 0.09, cz + 0.0), (xp, half * 0.07, cz + 0.08), (xp, half * 0.02, cz + 0.1), (xp, 0.0, cz + 0.06)]
        parts.append(tk.tube_path('ruyi', tk.densify(pts, 3), 0.009, wood, c, segs=8))
        parts.append(tk.tube_path('ruyi_curl', tk.densify([(xp, half * 0.09, cz + 0.0), (xp, half * 0.12, cz - 0.04), (xp, half * 0.1, cz - 0.07), (xp, half * 0.08, cz - 0.05)], 3), 0.007, wood, c, segs=8))
        parts.append(tk.rod('ruyi_tie', (xp, half * 0.12, cz - 0.04), (xp, half * (D / 2 - 0.06), cz - 0.04), 0.007, wood, c, segs=6))
    parts.append(tk.rod('ruyi_stem', (xp, 0.0, cz - 0.15), (xp, 0.0, zf0 + 0.012), 0.008, wood, c, segs=6))
    parts.append(tk.rod('ruyi_top', (xp, 0.0, cz + 0.06), (xp, 0.0, zf1 - 0.012), 0.008, wood, c, segs=6))
K.inside('top', (-L / 2 + 0.05, -D / 2 + 0.03, H + 0.001), (L / 2 - 0.05, D / 2 - 0.03, H + 0.4))
tk.join(parts, 'altar_table')
K.finish()
