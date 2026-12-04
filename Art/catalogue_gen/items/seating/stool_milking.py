import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('stool_milking')
M = tk.mat
c = tk.col('item')

wood = M('wood_honey', '#DA9970', rough=0.7, paint=0.04, scale=3)
peg = M('wood_caramel', '#CC9367', rough=0.7, paint=0.04, scale=3)

H_TOP = 0.30     # underside of the seat
parts = []

# round seat, a little dome on top with a rounded edge
parts.append(tk.lathe('seat', [(0.0, 0.295), (0.12, 0.295), (0.15, 0.30), (0.158, 0.315), (0.156, 0.335),
                               (0.142, 0.35), (0.11, 0.357), (0.0, 0.36)], (0, 0, 0), wood, c, segs=48, resample=3))

# three turned legs, splayed outward, pegs through the seat
leg_prof = [(0.0, 0.0), (0.016, 0.0), (0.019, 0.008), (0.015, 0.02), (0.012, 0.09), (0.017, 0.16), (0.011, 0.2),
            (0.022, 0.25), (0.02, 0.29), (0.016, 0.31), (0.0, 0.315)]
for k, ang in enumerate((90, 210, 330)):
    a = math.radians(ang)
    L = tk.lathe('leg', leg_prof, (0, 0, 0), wood, c, segs=20, resample=3)
    tk.rot(L, rx=8 * math.sin(a), ry=-8 * math.cos(a), pivot=(0, 0, 0.315))
    rt = 0.07
    tk.rot(L, pivot=(0, 0, 0))
    for v in L.data.vertices:
        v.co += tk.Vector((rt * math.cos(a), rt * math.sin(a), H_TOP - 0.315))
    L.data.update()
    parts.append(L)
    parts.append(tk.blob('peg', (rt * math.cos(a) * 1.0, rt * math.sin(a) * 1.0, H_TOP + 0.04), (0.02, 0.02, 0.006),
                         peg, c, segs=14, rings=8))

# stretcher ring that ties the legs together
ring = []
for i in range(9):
    t = 2 * math.pi * i / 9
    ring.append((0.0, 0.0, 0.0))
pts = []
for ang in (90, 210, 330, 90):
    a = math.radians(ang)
    pts.append((0.1 * math.cos(a), 0.1 * math.sin(a), 0.11))
    mid = math.radians(ang + 60)
    pts.append((0.085 * math.cos(mid), 0.085 * math.sin(mid), 0.1))
pts = pts[:-2]
pts = [tuple(p) for p in pts]
parts.append(tk.tube_path('stretcher', tk.densify(pts + [pts[0]], 3)[:-1], 0.0085, peg, c, segs=10, closed=True))

tk.join(parts, 'stool_milking')
K.finish()
