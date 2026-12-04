import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('pot_plant_herbs')
M = tk.mat
c = tk.col('item')

wood = M('wood_pale', '#E8C9A8', rough=0.7, paint=0.05, scale=2)
terra = M('ceramic_terracotta', '#F0B9A0', rough=0.45, paint=0.04)
terra2 = M('ceramic_sage', '#CFE3CB', rough=0.45, paint=0.04)
soil = M('paper_soil', '#8C6B55', rough=0.95, paint=0.06)
leaf1 = M('plant_basil', '#7FB77E', rough=0.6, paint=0.06)
leaf2 = M('plant_mint', '#9ED5B5', rough=0.6, paint=0.06)
leaf3 = M('plant_sage', '#A8C9A0', rough=0.6, paint=0.06)

parts = []
# wooden tray with a bevelled edge
parts.append(tk.box('tray', -0.2, -0.1, 0.0, 0.2, 0.1, 0.02, wood, c, bevel=0.006, segs=2))

def herb_pot(x, y, pot_mat, leaves, lean):
    q = []
    # turned pot with a rolled rim
    q.append(tk.lathe('pot', [(0.0, 0.02), (0.04, 0.02), (0.05, 0.03), (0.06, 0.07), (0.062, 0.085), (0.057, 0.09), (0.05, 0.088),
                              (0.0, 0.088)], (x, y, 0.02), pot_mat, c, segs=32))
    q.append(tk.lathe('soil', [(0.0, 0.082), (0.052, 0.082), (0.053, 0.086), (0.0, 0.086)], (x, y, 0.02), soil, c, segs=32, resample=0))
    # herb leaves on little stems, fanning out
    for i in range(7):
        a = math.radians(i * 52 + lean)
        h = 0.11 + 0.03 * (i % 3)
        sx, sy = x + 0.01 * math.cos(a), y + 0.01 * math.sin(a)
        ex, ey = x + 0.04 * math.cos(a), y + 0.04 * math.sin(a)
        q.append(tk.rod('stem', (sx, sy, 0.09), (ex, ey, 0.02 + h - 0.02), 0.003, leaves, c, segs=6))
        q.append(tk.blob('leaf', (ex * 1.0 + 0.01 * math.cos(a), ey + 0.01 * math.sin(a), 0.02 + h),
                         (0.026, 0.012, 0.012), leaves, c, rz=i * 52 + lean, segs=10, rings=6))
    return tk.join(q, 'herb_pot_%d' % int(x * 100 + 50))

parts.append(herb_pot(-0.12, 0.0, terra, leaf1, 0))
parts.append(herb_pot(0.0, 0.0, terra2, leaf2, 40))
parts.append(herb_pot(0.12, 0.0, terra, leaf3, 80))

tk.join(parts, 'pot_plant_herbs')
K.finish()
