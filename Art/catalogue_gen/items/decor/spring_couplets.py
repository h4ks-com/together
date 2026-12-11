import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('spring_couplets')
M = tk.mat
c = tk.col('item')

# Spring couplets (chunlian) to go round a door at New Year: two long vertical red paper banners, one each side
# of the door, with seven gold characters down each; a horizontal banner across the top of the doorway; and a
# diamond-set square with 福 in the middle, for the door itself. Red paper flecked with gold, the characters in
# gold brushwork with a dark outline; flat against the wall, facing out (-y). They sit round a doorway 0.9 m wide.
red = M('fabric_paper_red', '#C8161D', rough=0.7, paint=0.05, scale=6)
fleck = M('paint_gold_fleck', '#E2B443', rough=0.4, paint=0.03)
gold = M('paint_gold_leaf', '#E9BE4C', rough=0.35, paint=0.03)
dark = M('paint_ink_dark_red', '#5A0A0C', rough=0.6, paint=0.02)

F = ((1, 0, 0), (0, 0, 1))
DW = 0.9       # doorway width
BW, BH = 0.2, 1.45
Z0 = 0.45
parts = []
import random
random.seed(4)
left = '春回大地千山秀'
right = '福滿人間萬象新'
top = '萬象更新'
def banner(x, z, w, h, text, vertical):
    out = [W.bevbox('banner', x - w / 2, -0.0015, z, x + w / 2, 0.0, z + h, red, bevel=0.0003, segs=1)]
    sh = [('disc', random.uniform(-w / 2 + 0.01, w / 2 - 0.01), random.uniform(0.01, h - 0.01), 0.003, 0.002, fleck) for _ in range(int(w * h * 500))]
    sh += [('rect', 0, 0.006, w - 0.012, 0.002, gold), ('rect', 0, h - 0.006, w - 0.012, 0.002, gold)]
    sh += [('rect', -w / 2 + 0.006, h / 2, 0.002, h - 0.012, gold), ('rect', w / 2 - 0.006, h / 2, 0.002, h - 0.012, gold)]
    out.append(W.flat('flecks', (x, -0.0016, z), F[0], F[1], sh, c, step=0.0001))
    n = len(text)
    for i, ch in enumerate(text):
        if vertical:
            p = (x, -0.0022, z + h - (i + 0.5) * h / n)
            sz = min(w * 0.75, h / n * 0.8)
        else:
            p = (x - w / 2 + (i + 0.5) * w / n, -0.0022, z + h / 2)
            sz = min(h * 0.75, w / n * 0.8)
        out.append(W.glyphs('shadow', ch, (p[0] + 0.002, p[1] + 0.0003, p[2] - 0.002), F[0], F[1], sz, dark, depth=0.0))
        out.append(W.glyphs('char', ch, p, F[0], F[1], sz, gold, depth=0.0))
    return out
# Read right to left: the first line goes on the right as you face the door.
parts += banner(DW / 2 + 0.06 + BW / 2, Z0, BW, BH, left, True)
parts += banner(-DW / 2 - 0.06 - BW / 2, Z0, BW, BH, right, True)
parts += banner(0.0, Z0 + BH + 0.08, DW + 0.1, 0.2, top[::-1] if False else top, False)
# the diamond fu square, in the middle of the door
D = 0.3
FZ = Z0 + 0.85
diamond = [(0.0, -D / 2 * 1.41), (D / 2 * 1.41, 0.0), (0.0, D / 2 * 1.41), (-D / 2 * 1.41, 0.0)]
parts.append(W.slab('fu_square', diamond, (0, -0.0015, FZ), F[0], F[1], 0.0015, red, bev=0.0))
parts.append(W.flat('fu_flecks', (0, -0.0016, FZ), F[0], F[1], [('disc', random.uniform(-0.1, 0.1), random.uniform(-0.1, 0.1), 0.003, 0.002, fleck) for _ in range(40)], c, step=0.0001))
# 福 upside down: 'fu dao', fortune has arrived
parts.append(W.glyphs('fu_shadow', '福', (0.003, -0.0019, FZ - 0.003), (-1, 0, 0), (0, 0, -1), 0.22, dark, depth=0.0))
parts.append(W.glyphs('fu', '福', (0.0, -0.0022, FZ), (-1, 0, 0), (0, 0, -1), 0.22, gold, depth=0.0))
tk.join(parts, 'spring_couplets')
K.finish()
