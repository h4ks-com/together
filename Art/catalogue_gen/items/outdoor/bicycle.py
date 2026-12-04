import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bicycle')
M = tk.mat
c = tk.col('item')
frame = M('paint_bike_mint', '#A8E6CF', rough=0.4, paint=0.04)
tyre = M('rubber_bike_tyre', '#2E2E36', rough=0.7, paint=0.02)
chrome = M('metal_bike_chrome', '#D8DCE6', rough=0.25, paint=0.02)
saddle = M('plastic_bike_saddle', '#F2C6DE', rough=0.5, paint=0.03)
wicker = M('wood_bike_basket', '#D9B98A', rough=0.8, paint=0.06, scale=10)
grip = M('rubber_bike_grip', '#5E4A5C', rough=0.8, paint=0.02)
parts = []
R = 0.33
# two wheels in the side plane: tyre, rim, hub and spokes
for wx in (-0.5, 0.5):
    parts.append(tk.arc('tyre', (wx, 0, R), R, 0, 360, 0.024, tyre, c, plane='xz', steps=40, segs=8))
    parts.append(tk.arc('rim', (wx, 0, R), R - 0.02, 0, 360, 0.006, chrome, c, plane='xz', steps=40, segs=6))
    parts.append(tk.blob('hub', (wx, 0, R), (0.03, 0.02, 0.03), chrome, c, segs=10, rings=6))
    for k in range(14):
        a = k * 2 * math.pi / 14
        ex, ez = wx + math.cos(a) * (R - 0.02), R + math.sin(a) * (R - 0.02)
        parts.append(tk.rod('spoke', (wx, 0, R), (ex, 0, ez), 0.0025, chrome, c, segs=4))
# frame: main triangle, head tube and fork, drawn in one plane so it reads from the side
BB = (0.0, 0.0, R)
seat_top = (-0.22, 0.0, 0.9)
head_top = (0.42, 0.0, 0.95)
head_bot = (0.45, 0.0, 0.72)
rear = (-0.5, 0.0, R)
front = (0.5, 0.0, R)
for a, b, rr in [(BB, seat_top, 0.017), (BB, head_bot, 0.02), (seat_top, head_top, 0.015), (head_top, head_bot, 0.02),
                 (BB, rear, 0.014), (seat_top, rear, 0.012), (head_bot, front, 0.013)]:
    parts.append(tk.rod('tube', a, b, rr, frame, c, segs=8))
parts.append(tk.rod('seat_post', (-0.22, 0.0, 0.84), seat_top, 0.012, chrome, c, segs=8))
parts.append(tk.blob('saddle', (-0.22, 0.0, 0.92), (0.1, 0.045, 0.02), saddle, c, segs=12, rings=6))
parts.append(tk.rod('stem', (0.42, 0.0, 0.95), (0.42, 0.0, 1.05), 0.014, chrome, c, segs=8))
# swept handlebar with grips
parts.append(tk.tube_path('handlebar', [(0.42, -0.22, 1.02), (0.43, -0.1, 1.06), (0.42, 0.0, 1.07), (0.43, 0.1, 1.06), (0.42, 0.22, 1.02)],
                          0.012, chrome, c, segs=8))
for sy in (-0.22, 0.22):
    parts.append(tk.rod('grip', (0.42, sy * 0.9, 1.02), (0.42, sy, 1.02), 0.022, grip, c, segs=8))
# front basket hung in front of the handlebar
parts.append(tk.box('basket', 0.56, -0.14, 0.82, 0.8, 0.14, 1.0, wicker, c, bevel=0.02, segs=3))
parts.append(tk.box('basket_rim', 0.55, -0.15, 0.99, 0.81, 0.15, 1.02, chrome, c, bevel=0.006, segs=2))
K.finish()
