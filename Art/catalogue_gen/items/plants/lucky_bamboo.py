import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lucky_bamboo')
M = tk.mat
c = tk.col('item')
random.seed(11)

# Lucky bamboo in a blue-and-white pot: three tiers of stalks (tall, middle, short) bound with a gold ribbon, each
# stalk jointed at its nodes and cut flat at the top, with slim leaves sprouting from shoots near the tops (and
# one stalk trained into a spiral); they stand in water among white pebbles in a round blue-and-white porcelain
# pot painted with a lotus scroll.
stalk = M('plant_bamboo_stalk', '#7FA84A', rough=0.5, paint=0.05, scale=5)
node = M('plant_bamboo_node', '#5E8636', rough=0.5, paint=0.05)
cutm = M('plant_bamboo_cut', '#C9D79A', rough=0.6, paint=0.04)
leaf = M('plant_leaf', '#4F8A35', rough=0.55, paint=0.06, scale=6)
leaf2 = M('plant_leaf_young', '#7BAE45', rough=0.55, paint=0.06, scale=6)
pot = M('ceramic_blue_white', '#F2F2EE', rough=0.2, paint=0.03, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
pebble = M('ceramic_pebble_white', '#E8E4DA', rough=0.6, paint=0.05)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)
gold = M('fabric_ribbon_gold', '#D4A63A', rough=0.4, paint=0.03)

prof = [(0.0, 0.0), (0.07, 0.0), (0.075, 0.008), (0.095, 0.04), (0.1, 0.07), (0.095, 0.1), (0.098, 0.11), (0.09, 0.112)]
parts = [tk.lathe('pot', prof + [(0.084, 0.108), (0.0, 0.03)], (0, 0, 0), pot, c, segs=40, resample=4)]
r_at = W.radius_fn(prof)
for k in range(8):
    a = 2 * math.pi * k / 8
    sh = [('disc', 0, 0, 0.018, 0.018, cobalt), ('disc', 0, 0, 0.012, 0.012, pot)] + W.flower_flat(0, 0, 0.01, cobalt, cobalt, n=6)
    sh += [('disc', 0.028, 0.008, 0.009, 0.004, cobalt), ('disc', -0.028, -0.008, 0.009, 0.004, cobalt)]
    parts.append(W.on_turned('lotus', r_at, (0, 0, 0), a, 0.065, sh))
for z in (0.016, 0.1):
    parts.append(tk.arc('band', (0, 0, z), r_at(z) + 0.0012, 0, 360, 0.0015, cobalt, c, plane='xy', steps=48, segs=4))
parts.append(W.flat('water', (0, 0, 0.094), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.088, 0.088, water)], c))
for k in range(26):
    a, r = random.uniform(0, 6.28), random.uniform(0.02, 0.08)
    parts.append(tk.blob('pebble', (math.cos(a) * r, math.sin(a) * r, 0.094), (0.011, 0.009, 0.006), pebble, c, segs=8, rings=5))

def stalk_up(x, y, z0, h, r=0.0075, curl=None):
    pts = []
    n = 14
    for i in range(n + 1):
        t = i / n
        if curl:
            a = t * curl
            pts.append((x + 0.03 * math.sin(a), y + 0.03 * (1 - math.cos(a)), z0 + h * t))
        else:
            pts.append((x + 0.004 * math.sin(t * 3), y, z0 + h * t))
    out = [tk.tube_path('stalk', pts, r, stalk, c, segs=10)]
    for i in range(1, 4):
        p = pts[int(n * i / 4)]
        out.append(tk.arc('node', p, r + 0.0008, 0, 360, 0.0012, node, c, plane='xy', steps=12, segs=4))
    out.append(W.flat('cut', (pts[-1][0], pts[-1][1], pts[-1][2] + 0.0003), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, r * 0.95, r * 0.95, cutm)], c))
    # a shoot with leaves near the top
    top = pts[-3]
    a0 = random.uniform(0, 6.28)
    sh = (top[0] + math.cos(a0) * 0.03, top[1] + math.sin(a0) * 0.03, top[2] + 0.05)
    out.append(tk.rod('shoot', top, sh, 0.0025, leaf2, c, segs=5))
    for j in range(4):
        b = a0 + (j - 1.5) * 0.7
        L = 0.09 + 0.02 * random.random()
        tip = (sh[0] + math.cos(b) * L, sh[1] + math.sin(b) * L, sh[2] + 0.02 - 0.03 * random.random())
        mid = ((sh[0] + tip[0]) / 2, (sh[1] + tip[1]) / 2, (sh[2] + tip[2]) / 2 + 0.025)
        out.append(K.sweep('leaf', [sh, mid, tip], [0.004, 0.012, 0.0005], [0.0008, 0.0008, 0.0005], leaf if j % 2 else leaf2, c, n=8, resample=3))
    return out

for k in range(3):
    a = 2 * math.pi * k / 3
    parts += stalk_up(math.cos(a) * 0.02, math.sin(a) * 0.02, 0.04, 0.48)
for k in range(5):
    a = 2 * math.pi * k / 5 + 0.3
    parts += stalk_up(math.cos(a) * 0.045, math.sin(a) * 0.045, 0.04, 0.33)
for k in range(7):
    a = 2 * math.pi * k / 7 + 0.1
    parts += stalk_up(math.cos(a) * 0.068, math.sin(a) * 0.068, 0.04, 0.2)
parts += stalk_up(-0.01, -0.01, 0.04, 0.42, curl=6.0)
# the gold ribbons round each tier
for r, z in ((0.03, 0.3), (0.056, 0.2), (0.078, 0.13)):
    parts.append(tk.arc('ribbon', (0, 0, z), r, 0, 360, 0.004, gold, c, plane='xy', steps=36, segs=4))
tk.join(parts, 'lucky_bamboo')
K.finish()
