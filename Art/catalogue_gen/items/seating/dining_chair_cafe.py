import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('dining_chair_cafe')
M = tk.mat
c = tk.col('item')

dark = M('wood_bentwood_dark', '#5E3B24', rough=0.5, paint=0.04, scale=3)
dark_dk = M('wood_bentwood_shadow', '#4C2F1B', rough=0.5, paint=0.04, scale=3)
parts = []

# round seat, a slightly domed disc with a rolled edge
parts.append(tk.lathe('seat', [(0.0, 0.43), (0.16, 0.43), (0.19, 0.44), (0.2, 0.455), (0.19, 0.47), (0.15, 0.478), (0.0, 0.48)],
                      (0, 0, 0), dark, c, segs=48, resample=3))
# the seat's underside bracket ring, so the legs read as fixed to it
parts.append(tk.arc('bracket', (0, 0, 0.42), 0.155, 0, 360, 0.008, dark_dk, c, plane='xy', steps=24, segs=8))

# four bent legs, splayed outward
legs = [(-0.16, -0.16, 0.0), (0.16, -0.16, 0.0), (-0.16, 0.16, 0.0), (0.16, 0.16, 0.0)]
for x, y, _ in legs:
    bot = (x * 1.18, y * 1.18, 0.0)
    top = (x * 0.9, y * 0.9, 0.43)
    mid = ((top[0] + bot[0]) / 2, (top[1] + bot[1]) / 2, 0.22)
    parts.append(tk.tube_path('leg', tk.densify([bot, mid, top], 4), 0.013, dark, c, segs=12))
    # round foot cap
    parts.append(tk.blob('foot', (bot[0], bot[1], 0.007), (0.016, 0.016, 0.008), dark_dk, c, segs=12, rings=6))

# low stretcher ring
ring = [(0.17 * math.cos(math.radians(a)), 0.17 * math.sin(math.radians(a)), 0.13) for a in range(0, 360, 45)]
parts.append(tk.tube_path('stretcher', ring, 0.0105, dark, c, segs=10, closed=True))

# bentwood back: a looped hoop, rising from the rear legs and bending over the top
hoop = tk.arc('hoop', (0, 0.2, 0.65), 0.19, 180, 0, 0.0145, dark, c, plane='xz', steps=22, segs=12)
parts.append(hoop)
for x in (-0.19, 0.19):
    parts.append(tk.tube_path('hoop_leg', [(x * 0.9, 0.16, 0.43), (x * 1.0, 0.2, 0.62)], 0.0145, dark, c, segs=10))

tk.join(parts, 'dining_chair_cafe')
K.finish()
