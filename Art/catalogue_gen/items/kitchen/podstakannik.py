import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('podstakannik')
M = tk.mat
c = tk.col('item')

# Two glasses of tea in podstakanniki, the way it's served on Russian trains and at home: faceted glasses of
# strong amber tea with a slice of lemon, in nickel-silver holders with pierced, embossed sides (a Kremlin tower
# and a sputnik motif in relief) and curled handles; a spoon standing in one; on a little saucer with sugar cubes.
silver = M('metal_nickel_silver', '#C5C3B8', rough=0.25, paint=0.05, scale=5)
silver_dk = M('metal_nickel_shadow', '#7E7C74', rough=0.4, paint=0.04)
glass = M('glass_faceted', '#E3EEF0', rough=0.03, paint=0.02, scale=5)
tea = M('paint_tea_amber', '#9A4E14', rough=0.1, paint=0.02)
lemon = M('plant_lemon_slice', '#F4E06A', rough=0.4, paint=0.03)
rind = M('plant_lemon_rind', '#E8C42A', rough=0.4, paint=0.03)
por = M('ceramic_porcelain_white', '#F4F2EC', rough=0.15, paint=0.03)
sugar = M('paint_sugar', '#FBFAF4', rough=0.8, paint=0.03)

def holder(x, y, spoon):
    out = []
    hp = [(0.0, 0.0), (0.03, 0.0), (0.033, 0.006), (0.031, 0.012), (0.034, 0.02), (0.037, 0.07), (0.039, 0.075)]
    out.append(tk.lathe('holder', hp + [(0.0365, 0.075), (0.0345, 0.02), (0.0, 0.012)], (x, y, 0), silver, c, segs=28, resample=2))
    r_at = W.radius_fn(hp)
    for k in range(6):
        a = 2 * math.pi * k / 6
        sh = [('rect', 0, 0, 0.022, 0.04, silver_dk), ('rect', 0, 0, 0.018, 0.036, silver)]
        if k == 4:
            sh += [('rect', 0, -0.004, 0.008, 0.022, silver_dk), ('disc', 0, 0.011, 0.005, 0.008, silver_dk, 0, 180), ('disc', 0, 0.018, 0.0015, 0.003, M('paint_star_red', '#B8202A'))]
        elif k == 1:
            sh += [('disc', 0, 0.0, 0.006, 0.006, silver_dk)] + [('rect', math.cos(t) * 0.009, math.sin(t) * 0.009, 0.008, 0.0012, silver_dk) for t in (0.5, 1.5, 2.5)]
        else:
            sh += [('disc', 0, 0, 0.006, 0.012, silver_dk), ('disc', 0, 0, 0.003, 0.008, silver)]
        out.append(W.on_turned('relief', r_at, (x, y, 0), a, 0.045, sh, step=0.0002))
    out.append(tk.tube_path('handle', [(x + 0.036, y, 0.065), (x + 0.058, y, 0.064), (x + 0.064, y, 0.045), (x + 0.056, y, 0.024), (x + 0.036, y, 0.018)], 0.0035, silver, c, segs=8))
    gp = [(0.0, 0.012), (0.03, 0.012), (0.0335, 0.1), (0.0315, 0.1), (0.028, 0.016), (0.0, 0.016)]
    out.append(tk.lathe('glass', gp, (x, y, 0), glass, c, segs=14, resample=0))
    out.append(W.flat('tea', (x, y, 0.085), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.031, 0.031, tea)], c))
    out.append(tk.lathe('lemon', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.004), (0.0, 0.004)], (x - 0.006, y + 0.004, 0.0852), rind, c, segs=16, resample=0))
    sl = [('disc', 0, 0, 0.0145, 0.0145, lemon)] + [('rect', math.cos(a) * 0.007, math.sin(a) * 0.007, 0.012, 0.0008, rind) for a in [k * math.pi / 4 for k in range(4)]]
    out.append(W.flat('lemon_face', (x - 0.006, y + 0.004, 0.0893), (1, 0, 0), (0, 1, 0), sl, c))
    if spoon:
        out.append(tk.rod('spoon', (x + 0.01, y - 0.01, 0.03), (x + 0.022, y - 0.018, 0.15), 0.0022, silver, c, segs=5))
        out.append(tk.blob('spoon_end', (x + 0.023, y - 0.019, 0.152), (0.004, 0.003, 0.006), silver, c, segs=6, rings=4))
    return out
parts = [tk.lathe('saucer', [(0.0, 0.0), (0.06, 0.0), (0.075, 0.012), (0.0, 0.005)], (0.0, -0.06, 0.0), por, c, segs=28, resample=0)]
for k in range(4):
    parts.append(W.bevbox('sugar', -0.02 + (k % 2) * 0.022, -0.07 + (k // 2) * 0.02, 0.006 + 0.0, 0.0 + (k % 2) * 0.022 - 0.002, -0.05 + (k // 2) * 0.02 - 0.002, 0.022 + 0.016 * (k == 3), sugar, bevel=0.0015, segs=1))
K.piece('glass_1', holder(-0.05, 0.04, True))
K.piece('glass_2', holder(0.06, 0.04, False))
tk.join(parts, 'podstakannik')
K.finish()
