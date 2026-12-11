import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('xiangqi_board')
M = tk.mat
c = tk.col('item')

# Xiangqi set out for a game: a wooden board ruled 9 lines by 10 with the river across the middle (楚河 漢界 written
# in it), the two palaces with their crossed diagonals and the little corner marks at the soldiers' and cannons'
# points; thirty-two round flat wooden pieces, each with its character cut in and coloured red or black, standing
# on their starting points. Each piece can be picked up.
board = M('wood_xiangqi_board', '#D7B07A', rough=0.5, paint=0.05, scale=4)
edge = M('wood_xiangqi_edge', '#8A5A30', rough=0.5, paint=0.05, scale=4)
ink = M('paint_ink_black', '#1B1A19', rough=0.6, paint=0.02)
piece = M('wood_boxwood', '#E9CF98', rough=0.45, paint=0.05, scale=5)
red = M('paint_xiangqi_red', '#B32222', rough=0.5, paint=0.02)
blk = M('paint_xiangqi_black', '#1E1C1B', rough=0.5, paint=0.02)

S = 0.045       # spacing
BW, BH = 8 * S + 0.07, 9 * S + 0.07
T = 0.022
parts = [W.bevbox('board', -BW / 2, -BH / 2, 0.0, BW / 2, BH / 2, T, board, bevel=0.003, segs=1)]
for s in (-1, 1):
    parts.append(W.bevbox('edge', -BW / 2 - 0.006, s * BH / 2 - 0.006, 0.0, BW / 2 + 0.006, s * BH / 2 + 0.006, T + 0.002, edge, bevel=0.002, segs=1))
    parts.append(W.bevbox('edge', s * BW / 2 - 0.006, -BH / 2, 0.0, s * BW / 2 + 0.006, BH / 2, T + 0.002, edge, bevel=0.002, segs=1))
def P(i, j):
    return (-4 * S + i * S, -4.5 * S + j * S)
lw = 0.0013
sh = []
for j in range(10):
    x, y = P(4, j)
    sh.append(('rect', x, y, 8 * S + lw, lw, ink))
for i in range(9):
    if i in (0, 8):
        x, y = P(i, 4.5)
        sh.append(('rect', x, y, lw, 9 * S + lw, ink))
    else:
        for j0, j1 in ((0, 4), (5, 9)):
            x, y = P(i, (j0 + j1) / 2)
            sh.append(('rect', x, y, lw, 4 * S + lw, ink))
# palace diagonals, built as rotated thin rects via short dots
for j0 in (0, 7):
    for (i0, ja), (i1, jb) in (((3, j0), (5, j0 + 2)), ((5, j0), (3, j0 + 2))):
        for t in range(41):
            u = t / 40
            x0, y0 = P(i0 + (i1 - i0) * u, ja + (jb - ja) * u)
            sh.append(('disc', x0, y0, lw * 0.6, lw * 0.6, ink))
# point marks for cannons and soldiers
for (i, j) in [(1, 2), (7, 2), (1, 7), (7, 7)] + [(i, 3) for i in (0, 2, 4, 6, 8)] + [(i, 6) for i in (0, 2, 4, 6, 8)]:
    x, y = P(i, j)
    for dx in (-1, 1):
        for dy in (-1, 1):
            if (i == 0 and dx < 0) or (i == 8 and dx > 0):
                continue
            sh.append(('rect', x + dx * 0.006, y + dy * 0.0035, lw, 0.005, ink))
            sh.append(('rect', x + dx * 0.0085, y + dy * 0.0035 + dy * -0.0023, 0.005, lw, ink))
parts.append(W.flat('lines', (0, 0, T), (1, 0, 0), (0, 1, 0), sh, c, step=0.0002))
for k, (txt, i) in enumerate((('楚河', 1.5), ('漢界', 6.5))):
    x, y = P(i, 4.5)
    parts.append(W.glyphs('river', txt, (x, y, T + 0.0005), (1, 0, 0) if k == 0 else (-1, 0, 0), (0, 1, 0) if k == 0 else (0, -1, 0), 0.026, ink, depth=0.0))
# pieces
back_red = '俥傌相仕帥仕相傌俥'
back_blk = '車馬象士將士象馬車'
layout = []
for i, ch in enumerate(back_red):
    layout.append((i, 0, ch, red))
for i, ch in enumerate(back_blk):
    layout.append((i, 9, ch, blk))
layout += [(1, 2, '炮', red), (7, 2, '炮', red), (1, 7, '砲', blk), (7, 7, '砲', blk)]
layout += [(i, 3, '兵', red) for i in (0, 2, 4, 6, 8)] + [(i, 6, '卒', blk) for i in (0, 2, 4, 6, 8)]
counts = {}
for i, j, ch, m in layout:
    x, y = P(i, j)
    side = 'red' if m is red else 'black'
    key = '%s_%s' % (side, ch)
    counts[key] = counts.get(key, 0) + 1
    pc = [tk.lathe('piece', [(0.0, 0.0), (0.017, 0.0), (0.0195, 0.003), (0.0195, 0.009), (0.017, 0.012), (0.0, 0.012)], (x, y, T), piece, c, segs=24, resample=2)]
    fr = (1, 0, 0) if m is red else (-1, 0, 0)
    up = (0, 1, 0) if m is red else (0, -1, 0)
    pc.append(W.flat('piece_ring', (x, y, T + 0.012), fr, up, [('ring', 0, 0, 0.0145, 0.0012, m)], c))
    pc.append(W.glyphs('piece_char', ch, (x, y, T + 0.0124), fr, up, 0.02, m, depth=0.0))
    K.piece('%s_%d_%d' % (side, i, j), pc)
K.mark('play_red', (0.0, -0.45, 0.0))
K.mark('play_black', (0.0, 0.45, 0.0))
tk.join(parts, 'xiangqi_board')
K.finish()
