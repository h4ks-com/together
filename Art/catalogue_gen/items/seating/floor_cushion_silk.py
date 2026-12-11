import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('floor_cushion_silk')
M = tk.mat
c = tk.col('item')

# A round Chinese floor cushion in red silk brocade: plump, piped round both edges in gold cord, the top worked
# with a ring of gold medallions (shou longevity roundels) and drawn in at the centre under a knotted button.
silk = M('fabric_brocade_red', '#B3202A', rough=0.55, paint=0.06, scale=10)
gold = M('fabric_cord_gold', '#D8A93E', rough=0.45, paint=0.04, scale=10)
gold_dk = M('fabric_brocade_gold', '#C08A2A', rough=0.5, paint=0.04, scale=10)

R, H = 0.27, 0.13
parts = []
# the body: a lathe that bulges at its sides and dips at the middle where it is tufted
prof = [(0.0, 0.012), (0.06, 0.006), (0.16, 0.002), (R - 0.02, 0.006), (R, 0.03), (R + 0.006, H / 2), (R, H - 0.03),
        (R - 0.02, H - 0.006), (0.16, H - 0.002), (0.07, H - 0.012), (0.02, H - 0.03), (0.0, H - 0.034)]
parts.append(tk.lathe('cushion', prof, (0, 0, 0), silk, c, segs=48, resample=5))
# piping round the upper and lower edges
for z in (0.012, H - 0.012):
    parts.append(tk.arc('piping', (0, 0, z), R - 0.006, 0, 360, 0.006, gold, c, plane='xy', steps=64, segs=8))
# eight gold medallions on top, laid on the gentle slope
for k in range(8):
    a = 2 * math.pi * k / 8
    x, y = math.cos(a) * 0.17, math.sin(a) * 0.17
    z = H - 0.002 + 0.0015
    parts.append(W.flat('medallion', (x, y, z), (math.cos(a), math.sin(a), 0), (-math.sin(a), math.cos(a), 0),
                         [('disc', 0, 0, 0.034, 0.034, gold_dk), ('disc', 0, 0, 0.026, 0.026, silk), ('rect', 0, 0, 0.03, 0.006, gold_dk),
                          ('rect', 0, 0, 0.006, 0.03, gold_dk), ('disc', 0, 0, 0.008, 0.008, gold_dk)], c))
# the tuft: a knotted button and four little radiating pleats
parts.append(tk.blob('button', (0, 0, H - 0.03), (0.022, 0.022, 0.014), gold, c, segs=14, rings=8))
for k in range(6):
    a = 2 * math.pi * k / 6
    parts.append(tk.rod('pleat', (math.cos(a) * 0.03, math.sin(a) * 0.03, H - 0.031), (math.cos(a) * 0.09, math.sin(a) * 0.09, H - 0.014), 0.005, silk, c, segs=6))
# corner tassels? round cushions carry two, hanging from the piping at the front
parts += W.tassel('tassel', (0.0, -R - 0.004, H / 2), 0.05, gold, gold, n=12, r=0.009)

tk.join(parts, 'floor_cushion_silk')
K.finish()
