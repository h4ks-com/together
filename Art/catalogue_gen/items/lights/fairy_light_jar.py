import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fairy_light_jar')
M = tk.mat
c = tk.col('item')

glass = M('glass_clear', '#EAF6FF', rough=0.05, paint=0)
cork = M('wood_cork', '#C9A27A', rough=0.9, paint=0.05, scale=12)
wire = M('plastic_clear_wire', '#E9E4DC', rough=0.5, paint=0.01)
bulb = M('fairy_light', '#FFF0C0', paint=0.0, emit='#FFE08A', emit_strength=6.0)
fill = M('fabric_fill_cream', '#FBF4E4', paint=0.03, scale=20)

# glass jar: a thick-walled tapered jar with a slightly flared mouth
tk.lathe('Jar', [(0.0, 0.0), (0.07, 0.0), (0.075, 0.01), (0.075, 0.13), (0.068, 0.16), (0.058, 0.17), (0.0, 0.17)],
         (0.0, 0.0, 0.0), glass, c, segs=40, axis='z', resample=3)
# a soft fill of cream paper at the bottom so the jar looks lived in
tk.lathe('Fill', [(0.0, 0.0), (0.068, 0.0), (0.068, 0.025), (0.0, 0.025)], (0.0, 0.0, 0.004), fill, c, segs=32,
         axis='z', resample=0)
# cork stopper with a bevelled top
tk.lathe('Cork', [(0.0, 0.0), (0.05, 0.0), (0.056, 0.006), (0.058, 0.02), (0.052, 0.03), (0.0, 0.03)], (0.0, 0.0, 0.17),
         cork, c, segs=36, axis='z', resample=3)

# a string of fairy lights wandering through the jar: a thin wire with bulbs along it
pts = []
N = 40
for k in range(N):
    t = k / (N - 1)
    a = t * 4.2 * math.pi
    r = 0.045 + 0.012 * math.sin(a * 1.3)
    pts.append((r * math.cos(a), r * math.sin(a), 0.03 + t * 0.12))
tk.tube_path('Wire', pts, 0.0022, wire, c, segs=5)
bl = []
for k in range(0, N, 4):
    x, y, z = pts[k]
    bl.append(tk.blob('Bulb', (x, y, z), (0.0055, 0.0055, 0.0075), bulb, c, segs=6, rings=4))
tk.join(bl, 'Bulbs')
K.finish()
