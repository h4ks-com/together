import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('floor_cushion_square')
M = tk.mat
c = tk.col('item')

butter = M('fabric_butter', '#F7E3A1', paint=0.06, scale=6)
butter_dk = M('fabric_butter_deep', '#EFD27E', paint=0.06, scale=6)
parts = []

# the cushion itself: a square, plump slab
parts.append(tk.soft('cushion', -0.3, -0.3, 0.0, 0.3, 0.3, 0.13, butter, c, r=0.05, puff=0.06, cuts=9))
# piping round the top and bottom edges
for z in (0.125, 0.005):
    pts = [(-0.27, -0.27, z), (0.27, -0.27, z), (0.27, 0.27, z), (-0.27, 0.27, z)]
    parts.append(tk.tube_path('piping', pts, 0.0045, butter_dk, c, segs=8, closed=True))
# tassels hanging from each corner
for sx in (-1, 1):
    for sy in (-1, 1):
        x, y = sx * 0.28, sy * 0.28
        parts.append(tk.tube_path('tassel_cord', [(x, y, 0.04), (x + sx * 0.02, y + sy * 0.02, 0.0)], 0.0045, butter_dk, c, segs=6))
        parts.append(tk.blob('tassel_head', (x + sx * 0.024, y + sy * 0.024, -0.01), (0.017, 0.017, 0.022), butter_dk, c, segs=10, rings=6))
        for k in range(4):
            a = math.radians(45 + 90 * k)
            parts.append(tk.tube_path('tassel_thread', [(x + sx * 0.024, y + sy * 0.024, -0.005),
                                                       (x + sx * 0.024 + 0.006 * math.cos(a), y + sy * 0.024 + 0.006 * math.sin(a), -0.035)],
                                      0.0028, butter_dk, c, segs=5))

tk.join(parts, 'floor_cushion_square')
K.finish()
