import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('bromelia')
M = tk.mat
c = tk.col('item')
random.seed(59)

# A bromeliad (Guzmania-type, from the Mata Atlântica) in a clay pot: a rosette of long, glossy, arching
# strap leaves in two greens with faint lighter bands, cupped at the centre into a little water tank; rising from
# the middle, a tall flower spike of bright red bracts that stay for months, the tiny yellow-white true flowers
# peeking from their tips. The pot is a rough terracotta with a rolled rim, on a saucer.
leaf = M('plant_bromeliad_leaf', '#3E7A34', rough=0.3, paint=0.06, scale=6)
leaf2 = M('plant_bromeliad_leaf_light', '#5E9A44', rough=0.3, paint=0.06, scale=6)
band = M('plant_bromeliad_band', '#8ABA66', rough=0.3, paint=0.03)
bract = M('plant_bromeliad_bract', '#D8202E', rough=0.3, paint=0.05, scale=6)
bract_tip = M('plant_bromeliad_flower', '#F4E070', rough=0.4, paint=0.03)
pot = M('ceramic_terracotta', '#B86A43', rough=0.8, paint=0.08, scale=5)
soil = M('plant_bark_mix', '#3A2818', rough=0.95, paint=0.08, scale=6)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)

pp = [(0.0, 0.0), (0.075, 0.0), (0.08, 0.01), (0.1, 0.14), (0.11, 0.15), (0.112, 0.165), (0.1, 0.165)]
parts = [tk.lathe('pot', pp + [(0.092, 0.15), (0.0, 0.03)], (0, 0, 0.012), pot, c, segs=36, resample=3)]
parts.append(tk.lathe('saucer', [(0.0, 0.0), (0.1, 0.0), (0.11, 0.014), (0.105, 0.014), (0.095, 0.004), (0.0, 0.004)], (0, 0, 0), pot, c, segs=36, resample=0))
SZ = 0.165
parts.append(W.flat('soil', (0, 0, SZ), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.098, 0.098, soil)], c))
# rosette of leaves: three whorls, inner ones more upright
for whorl, (n, tilt, L) in enumerate(((9, 70, 0.34), (8, 50, 0.3), (6, 28, 0.24))):
    for k in range(n):
        a = 2 * math.pi * (k + 0.5 * whorl) / n + random.uniform(-0.1, 0.1)
        ca, sa = math.cos(a), math.sin(a)
        t = math.radians(tilt + random.uniform(-6, 6))
        base = (ca * 0.01, sa * 0.01, SZ + 0.005 + 0.01 * whorl)
        pts = []
        for j in range(7):
            u = j / 6
            r = L * u
            # rises then arches over and down
            hz = r * math.cos(t) - (r * r) * 1.2 * math.sin(t) * 0.8
            hr = r * math.sin(t) + 0.02
            pts.append((base[0] + ca * hr, base[1] + sa * hr, base[2] + max(-0.08, hz)))
        w = [0.03, 0.034, 0.032, 0.028, 0.022, 0.014, 0.002]
        m = leaf if (k + whorl) % 2 else leaf2
        parts.append(K.sweep('leaf', pts, w, [0.002] * 7, m, c, n=8, resample=3))
        if k % 2 == 0:
            parts.append(K.sweep('leaf_band', [(x, y, z + 0.0025) for x, y, z in pts[1:5]], [0.004] * 4, [0.0005] * 4, band, c, n=4, resample=2))
# the central tank of water
parts.append(W.flat('tank', (0, 0, SZ + 0.045), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.022, 0.022, water)], c))
# flower spike: a cone of red bracts
SB = SZ + 0.06
for k in range(26):
    u = k / 25
    z = SB + 0.02 + u * 0.22
    r = 0.045 * (1 - u) + 0.01
    a = k * 2.4
    ca, sa = math.cos(a), math.sin(a)
    p0 = (ca * r * 0.3, sa * r * 0.3, z)
    p1 = (ca * r * 1.2, sa * r * 1.2, z + 0.035 - 0.015 * u)
    p2 = (ca * r * 1.5, sa * r * 1.5, z + 0.06 - 0.02 * u)
    parts.append(K.sweep('bract', [p0, p1, p2], [0.018 * (1 - 0.4 * u), 0.016 * (1 - 0.4 * u), 0.002], [0.0015] * 3, bract, c, n=6, resample=2))
    if k % 3 == 0:
        parts.append(tk.blob('flower', p2, (0.004, 0.004, 0.006), bract_tip, c, segs=6, rings=4))
parts.append(tk.rod('spike_stem', (0, 0, SZ + 0.02), (0, 0, SB + 0.24), 0.008, bract, c, segs=8))
tk.join(parts, 'bromelia')
K.finish()
