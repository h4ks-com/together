import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('christmas_tree')
M = tk.mat
c = tk.col('item')
needles = M('plant_christmas_green', '#2F7D4E', rough=0.7, paint=0.08, scale=6)
needles2 = M('plant_christmas_deep', '#276B43', rough=0.7, paint=0.08, scale=6)
trunk = M('wood_tree_trunk', '#8C6446', rough=0.85, paint=0.06, scale=6)
stand = M('ceramic_tree_stand', '#E85D5D', rough=0.4, paint=0.03)
orn = [M('paint_bauble_%d' % i, h, rough=0.25, paint=0.03) for i, h in enumerate(['#FF9EC1', '#FFD36E', '#C9A6F2', '#9ED8F0'])]
gold = M('metal_star_gold', '#F5C84C', rough=0.3, paint=0.03)
bulb = M('fairy_light_warm', '#FFF1B0', paint=0.02, emit='#FFD36E', emit_strength=4.0)
rnd = random.Random(8)
parts = []
# stand and trunk
parts.append(tk.lathe('stand', [(0.0, 0.0), (0.33, 0.0), (0.36, 0.08), (0.3, 0.25), (0.0, 0.25)], (0, 0, 0), stand, c, segs=40))
parts.append(tk.cyl('trunk', 0, 0, 0.2, 0.5, 0.05, 0.04, trunk, c, segs=14))
# four tiers of pleated cones, each a little smaller and higher, with a slight tilt in the foliage
tiers = [(0.25, 0.9, 0.82), (0.62, 0.74, 0.7), (1.0, 0.56, 0.6), (1.32, 0.38, 0.5)]
for i, (z, r, h) in enumerate(tiers):
    parts.append(tk.lathe('tier', [(0.0, 0.0), (r, 0.0), (r * 1.01, 0.01), (r * 0.5, h * 0.5), (0.0, h)], (0, 0, z), needles if i % 2 else needles2,
                          c, segs=60, pleats=(14, 0.07), resample=0, smooth_angle=60))
# baubles on the tier surfaces, a little inside the outer edge
for i, (z, r, h) in enumerate(tiers):
    for k in range(10 - i * 2):
        a = rnd.uniform(0, 2 * math.pi)
        zz = z + h * rnd.uniform(0.15, 0.8)
        rr = r * (1 - (zz - z) / h) * 0.9
        parts.append(tk.blob('bauble', (math.cos(a) * rr, math.sin(a) * rr, zz), (0.045, 0.045, 0.045), orn[(i + k) % 4], c, segs=10, rings=6))
# fairy lights: tiny warm glows spread over the tree
for i in range(40):
    a = rnd.uniform(0, 2 * math.pi)
    t = rnd.uniform(0.1, 0.95)
    zi = 0.25 + 1.95 * t
    tier = tiers[min(3, int(max(0, (zi - 0.25)) // 0.35))]
    rr = 0.92 * (1 - t) * 0.95
    parts.append(tk.blob('light', (math.cos(a) * rr, math.sin(a) * rr, zi), (0.018, 0.018, 0.018), bulb, c, segs=6, rings=4))
# star on top
parts.append(tk.lathe('star', [(0.0, 0.0), (0.09, 0.0), (0.035, 0.035), (0.085, 0.09), (0.0, 0.1)], (0, 0, 2.0), gold, c, segs=10, resample=0))
K.finish()
