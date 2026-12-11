import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('samambaia')
M = tk.mat
c = tk.col('item')
random.seed(61)

# A samambaia hanging from the ceiling, the fern of every Brazilian veranda: a big Boston-type fern with dozens
# of long fronds arching up and spilling down all round, each frond a midrib with pairs of little leaflets
# shrinking to the tip; in a round pot of xaxim-style tree-fern fibre (dark brown, shaggy), hung by three chains
# from a ceiling hook. Hangs from the ceiling: the hook is the top.
frond = M('plant_fern', '#4E8A34', rough=0.5, paint=0.07, scale=8)
frond2 = M('plant_fern_light', '#76AE48', rough=0.5, paint=0.06, scale=8)
rib = M('plant_fern_rib', '#3E6E2A', rough=0.5, paint=0.05)
fibre = M('wood_xaxim_fibre', '#4A3022', rough=0.95, paint=0.12, scale=10)
fibre2 = M('wood_xaxim_strand', '#6A4630', rough=0.95, paint=0.06)
chain = M('metal_iron_black', '#2E2C2B', rough=0.6, paint=0.05, scale=5)

PZ = 0.0        # pot bottom; fronds spill down below it
PR, PH = 0.13, 0.15
parts = [tk.lathe('pot', [(0.0, 0.0), (PR - 0.02, 0.0), (PR, 0.02), (PR + 0.005, PH), (PR - 0.01, PH), (0.0, PH - 0.02)], (0, 0, PZ), fibre, c, segs=24, resample=2)]
for k in range(60):
    a = random.uniform(0, 6.28)
    z = random.uniform(0.01, PH - 0.01)
    parts.append(tk.rod('strand', (math.cos(a) * (PR + 0.003), math.sin(a) * (PR + 0.003), PZ + z), (math.cos(a + 0.1) * (PR + 0.004), math.sin(a + 0.1) * (PR + 0.004), PZ + z + random.uniform(-0.03, 0.03)), 0.0025, fibre2, c, segs=3))
# fronds
for k in range(46):
    a = 2 * math.pi * k / 46 + random.uniform(-0.05, 0.05)
    ca, sa = math.cos(a), math.sin(a)
    L = random.uniform(0.35, 0.6)
    rise = random.uniform(0.05, 0.2)
    base = (ca * 0.03 * random.random(), sa * 0.03 * random.random(), PZ + PH - 0.01)
    pts = []
    for j in range(9):
        u = j / 8
        r = 0.02 + L * 0.75 * u
        z = rise * math.sin(math.pi * u * 0.6) - L * 0.9 * u * u
        pts.append((base[0] + ca * r, base[1] + sa * r, base[2] + z))
    m = frond if k % 3 else frond2
    parts.append(tk.tube_path('midrib', pts, 0.0018, rib, c, segs=4))
    # leaflets: flat strips perpendicular to the rib, alternate sides, shrinking to the tip
    for j in range(1, 8):
        p = pts[j]
        q = pts[j + 1]
        d = (q[0] - p[0], q[1] - p[1], q[2] - p[2])
        ln = math.sqrt(sum(x * x for x in d)) or 1
        side = (-sa, ca, 0)
        for t in range(3):
            f = t / 3
            c0 = (p[0] + d[0] * f, p[1] + d[1] * f, p[2] + d[2] * f)
            ll = 0.045 * (1 - j / 9) + 0.008
            for s in (-1, 1):
                tip = (c0[0] + side[0] * s * ll + d[0] / ln * 0.012, c0[1] + side[1] * s * ll + d[1] / ln * 0.012, c0[2] + d[2] / ln * 0.012 - 0.004)
                parts.append(K.sweep('leaflet', [c0, tip], [0.009 * (1 - j / 10), 0.002], [0.0006, 0.0006], m, c, n=4, resample=0))
# three chains up to a hook
HZ = PZ + PH + 0.45
for k in range(3):
    a = 2 * math.pi * k / 3
    p0 = (math.cos(a) * (PR - 0.005), math.sin(a) * (PR - 0.005), PZ + PH - 0.005)
    p1 = (0, 0, HZ)
    n = 18
    for j in range(n):
        u = (j + 0.5) / n
        p = (p0[0] + (p1[0] - p0[0]) * u, p0[1] + (p1[1] - p0[1]) * u, p0[2] + (p1[2] - p0[2]) * u)
        parts.append(tk.arc('link', p, 0.008, 0, 360, 0.0016, chain, c, plane='xz' if j % 2 else 'yz', steps=8, segs=4))
parts.append(tk.arc('hook_ring', (0, 0, HZ + 0.012), 0.014, 0, 360, 0.0025, chain, c, plane='xz', steps=12, segs=5))
parts.append(tk.arc('hook', (0, 0, HZ + 0.04), 0.016, -90, 200, 0.003, chain, c, plane='xz', steps=12, segs=5))
tk.join(parts, 'samambaia')
K.finish()
