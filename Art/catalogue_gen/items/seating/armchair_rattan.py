import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('armchair_rattan')
M = tk.mat
c = tk.col('item')
V = tk.Vector

rattan = M('wood_rattan', '#D9B27C', rough=0.6, paint=0.04, scale=3)
rattan_dk = M('wood_rattan_dark', '#B98E5C', rough=0.6, paint=0.04, scale=3)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
parts = []

SEAT_Z = 0.42
X0, X1 = -0.33, 0.33          # seat half-width
Y0, Y1 = -0.3, 0.26           # front and back edge of the seat

# four turned legs under the bowl
leg = [(0.0, 0.0), (0.02, 0.0), (0.022, 0.01), (0.016, 0.03), (0.014, 0.2), (0.02, 0.36), (0.02, 0.42), (0.0, 0.43)]
for x in (-0.3, 0.3):
    for y in (-0.26, 0.22):
        parts.append(tk.lathe('leg', leg, (x, y, 0.0), rattan, c, segs=14, resample=2))

# seat frame: a square of rods, then the weave laid across it
frame_pts = [(X0, Y0, SEAT_Z), (X1, Y0, SEAT_Z), (X1, Y1, SEAT_Z), (X0, Y1, SEAT_Z)]
parts.append(tk.tube_path('seatframe', frame_pts, 0.014, rattan, c, segs=10, closed=True))
for i in range(7):
    y = Y0 + 0.02 + i * (Y1 - Y0 - 0.04) / 6
    parts.append(tk.tube_path('weave_x', [(X0 + 0.02, y, SEAT_Z + 0.008), (X1 - 0.02, y, SEAT_Z + 0.008)], 0.008, rattan_dk, c, segs=6))
for i in range(7):
    x = X0 + 0.04 + i * (X1 - X0 - 0.08) / 6
    parts.append(tk.tube_path('weave_y', [(x, Y0 + 0.02, SEAT_Z + 0.016), (x, Y1 - 0.02, SEAT_Z + 0.016)], 0.008, rattan, c, segs=6))

# back spokes, tilted back, and woven bands across them
for x in (-0.3, -0.15, 0.0, 0.15, 0.3):
    parts.append(tk.tube_path('spoke', tk.densify([(x, Y1 - 0.01, SEAT_Z), (x, Y1 + 0.04, 0.66), (x, Y1 + 0.1, 0.9)], 4),
                              0.011, rattan, c, segs=8))
for z in (0.55, 0.7, 0.85):
    t = (z - SEAT_Z) / (0.9 - SEAT_Z)
    yb = Y1 + 0.1 * t
    band = [(x, yb + 0.022 * math.sin(math.pi * (x - -0.3) / 0.6) + 0.003, z) for x in
            [-0.3 + 0.6 * i / 6 for i in range(7)]]
    parts.append(tk.tube_path('band', tk.densify(band, 3), 0.0085, rattan_dk, c, segs=8))

# arms: front posts, back posts, and a bent arm rail on each side
for s in (-1, 1):
    x = s * 0.34
    parts.append(tk.tube_path('arm_front', [(x, -0.3, SEAT_Z), (x, -0.31, 0.6)], 0.014, rattan, c, segs=8))
    parts.append(tk.tube_path('arm_back', [(x, Y1, SEAT_Z), (x, Y1 + 0.02, 0.6)], 0.014, rattan, c, segs=8))
    parts.append(tk.tube_path('arm_rail', tk.densify([(x, -0.34, 0.62), (x, -0.1, 0.645), (x, 0.2, 0.62)], 5), 0.017, rattan, c, segs=10))

# cream cushions: seat and back
parts.append(tk.soft('seat_cushion', -0.3, -0.25, 0.44, 0.3, 0.22, 0.54, cream, c, r=0.07, puff=0.04, cuts=9))
parts.append(tk.soft('back_cushion', -0.27, 0.2, 0.5, 0.27, 0.3, 0.86, cream, c, r=0.08, puff=0.05, cuts=9))

tk.join(parts, 'armchair_rattan')
K.finish()
