import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_neon_heart')
M = tk.mat
c = tk.col('item')

neon = M('paint_neon_pink', '#FF7FB8', rough=0.3, paint=0.02, emit='#FF6FAE', emit_strength=4.0)
board = M('wood_plate_dark', '#4A3A4E', rough=0.6, paint=0.04, scale=4)
clip = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)

# backing board: a dark rounded plate with a brass hanging loop at the top
tk.box('Board', -0.25, 0.0, 0.05, 0.25, 0.02, 0.48, board, c, bevel=0.02, segs=4)
tk.arc('HangLoop', (0.0, 0.02, 0.5), 0.025, 0, 360, 0.004, clip, c, plane='xz', steps=14, segs=6)

# the heart: a neon tube traced along the classic heart curve, standing just in front of the board
# (the curve runs about -0.23 to +0.16 vertically; the centre is placed at z = 0.27)
pts = []
N = 56
for k in range(N):
    t = 2 * math.pi * k / N
    x = 16 * math.sin(t) ** 3
    z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
    s = 0.0135
    pts.append((x * s, -0.012, 0.305 + z * s))
tk.tube_path('NeonHeart', pts, 0.0095, neon, c, segs=8, closed=True)
K.finish()
