import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_table_mushroom')
M = tk.mat
c = tk.col('item')

cap = M('lamp_shade_pink', '#F5A3C0', paint=0.03, emit='#FFB8D0', emit_strength=1.8)
spot = M('paint_cap_spot', '#FFF4F8', rough=0.5, paint=0.02)
stem = M('ceramic_cream', '#F6EFE2', rough=0.35, paint=0.03)
base = M('ceramic_cream_dark', '#E8DCC8', rough=0.35, paint=0.03)
gold = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)

# turned stem on a flared foot, with a brass ring at the top
tk.lathe('Stem', [(0.0, 0.0), (0.075, 0.0), (0.08, 0.01), (0.07, 0.025), (0.04, 0.05), (0.035, 0.12), (0.045, 0.15),
                  (0.05, 0.16), (0.0, 0.16)], (0.0, 0.0, 0.0), stem, c, segs=40, axis='z', resample=3)
tk.lathe('FootRing', [(0.078, 0.0), (0.082, 0.006), (0.076, 0.012), (0.07, 0.006)], (0.0, 0.0, 0.0), base, c,
         segs=40, axis='z', resample=0, closed=True)
tk.lathe('Collar', [(0.05, 0.0), (0.055, 0.008), (0.05, 0.016), (0.0, 0.016)], (0.0, 0.0, 0.15), gold, c, segs=28,
         axis='z', resample=0)

# the glowing cap: a dome with a rolled edge, lit from inside
tk.lathe('Cap', [(0.16, 0.13), (0.165, 0.15), (0.155, 0.18), (0.12, 0.215), (0.07, 0.24), (0.0, 0.25)],
         (0.0, 0.0, 0.0), cap, c, segs=56, axis='z', resample=4)
tk.lathe('CapRim', [(0.0, 0.0), (0.158, 0.0), (0.162, 0.006), (0.158, 0.012), (0.0, 0.012)], (0.0, 0.0, 0.125), cap, c,
         segs=56, axis='z', resample=0)
tk.lathe('Bulb', [(0.0, 0.0), (0.05, 0.0), (0.055, 0.03), (0.04, 0.06), (0.0, 0.065)], (0.0, 0.0, 0.11), bulb, c,
         segs=24, axis='z', resample=3)

# small dots on the cap
dots = []
for k, (r, n) in enumerate(((0.0, 1), (0.08, 5), (0.14, 7))):
    for j in range(n):
        a = 2 * math.pi * j / max(n, 1) + k * 0.4
        h = 0.25 - (r * r) * 1.5
        dots.append(tk.blob('Spot', (math.cos(a) * r, math.sin(a) * r, max(h, 0.09) - 0.003), (0.017, 0.017, 0.006),
                            spot, c, segs=8, rings=5))
tk.join(dots, 'CapSpots')
K.finish()
