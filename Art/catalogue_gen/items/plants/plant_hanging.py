import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_hanging')
M = tk.mat
c = tk.col('item')
pot_m = M('ceramic_peach', '#F7C3A8', rough=0.4, paint=0.03)
soil = M('plant_soil', '#5A4234', paint=0.08, scale=8)
rope = M('fabric_macrame', '#EDE0C8', rough=0.9, paint=0.04, scale=12)
lf = M('plant_trailing_green', '#5DA66B', rough=0.5, paint=0.07, scale=4)
rnd = P.rnd(9)

parts = []
# the hanging pot, rim at about z = 0.47
p, s, top = P.pot('pot_hanging', 0, 0, 0.14, 0.18, pot_m, soil, c, z0=0.3)
parts += [p, s]
# macrame: hoop at the top, four cords down to the rim, a knotted ring halfway
parts.append(tk.arc('hoop', (0, 0, 1.0), 0.11, 0, 360, 0.006, rope, c, plane='xy', steps=24, segs=6))
for k in range(4):
    a = k * math.pi / 2 + math.pi / 4
    top_pt = (0.11 * math.cos(a), 0.11 * math.sin(a), 1.0)
    rim = (0.14 * math.cos(a), 0.14 * math.sin(a), top - 0.01)
    mid = ((top_pt[0] + rim[0]) / 2 * 0.9, (top_pt[1] + rim[1]) / 2 * 0.9, (top_pt[2] + rim[2]) / 2)
    parts.append(tk.tube_path('cord', [top_pt, mid, rim], 0.0045, rope, c, segs=5))
parts.append(tk.lathe('knot_ring', [(0.0, 0.0), (0.0085, 0.0), (0.0085, 0.01)], (0, 0, 0.7), rope, c, segs=12, resample=0))
parts.append(tk.arc('knot_ring2', (0, 0, 0.7), 0.13, 0, 360, 0.005, rope, c, plane='xy', steps=24, segs=6))
# trailing vines spilling over the rim, with leaves along them
for k in range(9):
    a = k * 2 * math.pi / 9 + rnd.uniform(-0.2, 0.2)
    cx, cy = math.cos(a), math.sin(a)
    pts = []
    for i in range(6):
        t = i / 5
        r = 0.14 + 0.1 * t + 0.02 * t * t
        z = (top - 0.05) - 0.5 * t * t * rnd.uniform(0.9, 1.1) * (1 + 0.2 * math.sin(a * 3))
        pts.append((cx * r, cy * r, z))
    parts.append(tk.tube_path('vine', pts, [0.004] * 6, lf, c, segs=4))
    for i in range(1, 6):
        q = pts[i]
        d = (cx, cy, -0.35)
        parts.append(P.leaf(c, q, d, 0.075, 0.045, lf, droop=0.1, fold=0.2, cols=4, rows=3, name='vleaf'))
        parts.append(P.leaf(c, q, (cx * 0.5 + 0.2, cy * 0.5 - 0.2, -0.1), 0.06, 0.035, lf, droop=0.1, fold=0.2, cols=4, rows=3, name='vleaf2'))
M_obj = P.gather('plant_hanging')
K.finish()
