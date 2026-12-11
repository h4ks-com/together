import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('round_table_lazy_susan')
M = tk.mat
c = tk.col('item')

# A Chinese round dining table for eight: a thick round top in dark red-brown hardwood with a moulded edge, a
# deep carved apron (a band of key-fret above cusped cloud panels), five curved cabriole legs ending in ball-and-claw
# feet, joined low down by a round stretcher ring; on top, a big lazy Susan in the same wood on a brass bearing,
# which turns.
wood = M('wood_hongmu', '#5B2A1F', rough=0.35, paint=0.05, scale=4)
wood_dk = M('wood_hongmu_dark', '#3A1812', rough=0.4, paint=0.05, scale=4)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)

R, H = 0.65, 0.76
parts = [tk.lathe('top', [(0.0, H - 0.045), (R - 0.01, H - 0.045), (R, H - 0.035), (R + 0.004, H - 0.02), (R, H - 0.006), (R - 0.006, H), (0.0, H)], (0, 0, 0), wood, c, segs=96, resample=2)]
# apron: a ring with a key-fret band and cusped panels
AR = R - 0.05
parts.append(tk.lathe('apron', [(AR - 0.02, H - 0.045), (AR, H - 0.045), (AR + 0.004, H - 0.06), (AR, H - 0.14), (AR - 0.02, H - 0.14)], (0, 0, 0), wood, c, segs=96, resample=0, closed=True))
fr = lambda z: AR + 0.002
for k in range(40):
    a = 2 * math.pi * k / 40
    sh = [('rect', 0, 0, 0.05, 0.002, wood_dk), ('rect', -0.024, -0.006, 0.002, 0.012, wood_dk), ('rect', 0.0, -0.012, 0.05, 0.002, wood_dk), ('rect', 0.012, -0.004, 0.002, 0.014, wood_dk)]
    parts.append(W.on_turned('fret', lambda z: AR + 0.0025, (0, 0, 0), a, H - 0.062, sh))
for k in range(10):
    a = 2 * math.pi * (k + 0.5) / 10
    ca, sa = math.cos(a), math.sin(a)
    pts = []
    for j in range(13):
        u = -1 + 2 * j / 12
        aa = a + u * 0.22
        z = H - 0.14 - 0.035 * (1 - abs(u)) ** 0.5 - 0.012 * math.cos(u * math.pi * 3) * (1 - abs(u))
        pts.append((math.cos(aa) * (AR - 0.01), math.sin(aa) * (AR - 0.01), z))
    parts.append(tk.tube_path('cusp', pts, 0.008, wood, c, segs=6))
# five cabriole legs with ball-and-claw feet
for k in range(5):
    a = 2 * math.pi * k / 5
    ca, sa = math.cos(a), math.sin(a)
    def P(r, z):
        return (ca * r, sa * r, z)
    pts = tk.densify([P(AR - 0.03, H - 0.05), P(AR + 0.02, H - 0.2), P(AR - 0.03, H - 0.42), P(AR - 0.07, 0.2), P(AR - 0.04, 0.06)], 3)
    parts.append(tk.tube_path('leg', pts, [0.04, 0.042, 0.038, 0.032, 0.028, 0.026, 0.024, 0.024, 0.026, 0.028, 0.03, 0.03, 0.03], wood, c, segs=12))
    parts.append(tk.blob('ball', P(AR - 0.035, 0.03), (0.035, 0.035, 0.03), wood_dk, c, segs=14, rings=8))
    for j in range(3):
        b = a + (j - 1) * 0.06
        parts.append(tk.tube_path('claw', [(math.cos(b) * (AR - 0.02), math.sin(b) * (AR - 0.02), 0.07), (math.cos(b) * (AR + 0.005), math.sin(b) * (AR + 0.005), 0.035), (math.cos(b) * (AR - 0.005), math.sin(b) * (AR - 0.005), 0.004)], 0.008, wood, c, segs=6))
# stretcher ring low down
parts.append(tk.arc('stretcher', (0, 0, 0.17), AR - 0.07, 0, 360, 0.016, wood, c, plane='xy', steps=80, segs=8))
# lazy Susan
ls = [tk.lathe('lazy_susan', [(0.0, H + 0.012), (0.36, H + 0.012), (0.365, H + 0.018), (0.36, H + 0.03), (0.0, H + 0.03)], (0, 0, 0), wood, c, segs=72, resample=2)]
ls.append(tk.arc('susan_bead', (0, 0, H + 0.03), 0.33, 0, 360, 0.003, wood_dk, c, plane='xy', steps=72, segs=4))
K.part('lazy_susan', ls, kind='turn', hinge=(0, 0, H), angle=360) if False else parts.extend(ls)
parts.append(tk.lathe('bearing', [(0.0, H), (0.12, H), (0.12, H + 0.012), (0.0, H + 0.012)], (0, 0, 0), brass, c, segs=36, resample=0))
K.inside('top', (-0.55, -0.55, H + 0.031), (0.55, 0.55, H + 0.4))
tk.join(parts, 'round_table_lazy_susan')
K.finish()
