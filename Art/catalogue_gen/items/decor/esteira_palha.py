import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('esteira_palha')
M = tk.mat
c = tk.col('item')
random.seed(23)

# An esteira: a woven straw mat for the floor or the veranda, made of dried taboa reed plaited in a herringbone
# twill, the natural straw colour with bands of reed dyed deep red and green woven in near each end, and the ends
# finished with bound-off edges and a short fringe.
straw = M('fabric_straw', '#D6BC82', rough=0.8, paint=0.08, scale=8)
straw_dk = M('fabric_straw_shade', '#B79A62', rough=0.8, paint=0.06)
red = M('fabric_straw_red', '#9E2E26', rough=0.8, paint=0.05)
green = M('fabric_straw_green', '#3E6E3A', rough=0.8, paint=0.05)

L, Wd = 1.8, 0.9
parts = [W.bevbox('mat', -L / 2, -Wd / 2, 0.0, L / 2, Wd / 2, 0.006, straw, bevel=0.002, segs=1)]
sh = []
# herringbone twill: short diagonal dashes alternating direction column by column
S = 0.03
for i in range(int(L / S) - 1):
    x = -L / 2 + (i + 0.5) * S + S / 2
    m = straw_dk
    for j in range(int(Wd / S) - 1):
        y = -Wd / 2 + (j + 0.5) * S + S / 2
        if (i + j) % 3 == 0:
            sh.append(('rect', x, y, S * 0.9, 0.0045, m) if (i // 4) % 2 else ('rect', x, y, 0.0045, S * 0.9, m))
# coloured bands near each end
for s in (-1, 1):
    for k, (off, m) in enumerate(((0.12, red), (0.16, green), (0.2, red))):
        sh.append(('rect', s * (L / 2 - off), 0, 0.018, Wd - 0.03, m))
    sh.append(('rect', s * (L / 2 - 0.02), 0, 0.012, Wd, straw_dk))
parts.append(W.flat('weave', (0, 0, 0.0062), (1, 0, 0), (0, 1, 0), sh, c, step=0.0002))
# fringe
for s in (-1, 1):
    for k in range(40):
        y = -Wd / 2 + 0.02 + k * (Wd - 0.04) / 39
        x = s * (L / 2)
        parts.append(tk.rod('fringe', (x, y, 0.003), (x + s * random.uniform(0.03, 0.045), y + random.uniform(-0.005, 0.005), 0.002), 0.0025, straw, c, segs=3))
tk.join(parts, 'esteira_palha')
K.finish()
