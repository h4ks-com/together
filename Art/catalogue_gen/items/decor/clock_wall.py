import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('clock_wall')
M = tk.mat
c = tk.col('item')
from mathutils import Vector

Z = 0.175       # dial centre height (the clock is a round face on the -y side)
paint = M('paint_clock_mint', '#B9E4D3', rough=0.5, paint=0.03, scale=4)
face = M('paint_clock_cream', '#FFF8EC', rough=0.4, paint=0.02, scale=4)
ink = M('paint_clock_ink', '#5B4B6B', rough=0.5, paint=0.02, scale=4)
brass = M('metal_brass_clock', '#D8A95B', rough=0.3, paint=0.03, scale=10)

# rim: a flat turned ring, facing the viewer (turning axis along y)
tk.lathe('clock_rim', [(0.15, 0.0), (0.175, 0.0), (0.178, 0.02), (0.175, 0.03), (0.15, 0.03)],
         (0, 0.0, Z), paint, c, segs=64, resample=0, axis='y', closed=True)
# dial
tk.lathe('clock_dial', [(0.0, 0.0), (0.152, 0.0), (0.152, 0.004), (0.0, 0.004)],
         (0, 0.0, Z), face, c, segs=64, resample=0, axis='y')
# hour ticks, on the front face
for h in range(12):
    a = math.radians(90 - h * 30)
    x, zz = math.cos(a) * 0.125, Z + math.sin(a) * 0.125
    big = h % 3 == 0
    tk.box('tick%d' % h, x - (0.008 if big else 0.005), -0.006, zz - (0.008 if big else 0.005),
           x + (0.008 if big else 0.005), -0.002, zz + (0.008 if big else 0.005), ink, c)
# hands, from the centre
tk.rod('hand_hour', (0, -0.008, Z), (0.045, -0.008, Z + 0.04), 0.005, ink, c, segs=6)
tk.rod('hand_minute', (0, -0.008, Z), (-0.005, -0.008, Z + 0.095), 0.0035, ink, c, segs=6)
tk.rod('hand_second', (0, -0.008, Z), (0.04, -0.008, Z - 0.05), 0.0018, brass, c, segs=4)
tk.blob('hub', (0, -0.008, Z), (0.009, 0.006, 0.009), brass, c, segs=12, rings=8)
# a hanging loop on top
tk.arc('hanger', (0, 0.0, Z + 0.19), 0.02, 0, 360, 0.0035, brass, c, plane='xz', steps=12, segs=6)

K.finish()
