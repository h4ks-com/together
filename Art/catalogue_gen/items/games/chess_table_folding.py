import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('chess_table_folding')
M = tk.mat
c = tk.col('item')

# The Soviet folding chessboard (the kind every flat had) opened out on a small square side table: the board
# in two hinged halves of lacquered wood with inlaid light and dark squares, a brass hinge and clasp, letters and
# numbers round the edge; the classic Soviet Staunton-style pieces in natural boxwood and dark-stained wood set
# up for a game. Each piece can be picked up. A chess clock sits beside it.
wood = M('wood_side_table', '#7A4A2A', rough=0.4, paint=0.05, scale=4)
board_e = M('wood_board_edge', '#5A321C', rough=0.3, paint=0.04, scale=4)
light = M('wood_square_light', '#E0C28E', rough=0.3, paint=0.04, scale=4)
dark = M('wood_square_dark', '#7A4A26', rough=0.3, paint=0.04, scale=4)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05)
white_p = M('wood_boxwood', '#E9CF98', rough=0.35, paint=0.05, scale=5)
black_p = M('wood_ebonised', '#2A1C14', rough=0.3, paint=0.05, scale=5)
ink = M('paint_ink_light', '#E9DCC0', rough=0.5, paint=0.02)
clock = M('plastic_clock_case', '#5A3A24', rough=0.35, paint=0.05)
face = M('ceramic_clock_face', '#F1ECE0', rough=0.3, paint=0.03)
red = M('paint_flag_red', '#C8202A', rough=0.4, paint=0.02)

H = 0.62
parts = [W.bevbox('table_top', -0.3, -0.3, H - 0.03, 0.3, 0.3, H, wood, bevel=0.006, segs=2)]
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(W.bevbox('leg', sx * 0.25 - 0.02, sy * 0.25 - 0.02, 0.0, sx * 0.25 + 0.02, sy * 0.25 + 0.02, H - 0.03, wood, bevel=0.004, segs=1))
    parts.append(W.bevbox('apron', sx * 0.25 - 0.01, -0.23, H - 0.1, sx * 0.25 + 0.01, 0.23, H - 0.03, wood, bevel=0.002, segs=1))
    parts.append(W.bevbox('apron', -0.23, sx * 0.25 - 0.01, H - 0.1, 0.23, sx * 0.25 + 0.01, H - 0.03, wood, bevel=0.002, segs=1))
# board
S = 0.04
B = 8 * S + 0.04
BZ = H + 0.018
parts.append(W.bevbox('board', -B / 2, -B / 2, H, B / 2, B / 2, BZ, board_e, bevel=0.003, segs=1))
sh = []
for i in range(8):
    for j in range(8):
        sh.append(('rect', -4 * S + (i + 0.5) * S, -4 * S + (j + 0.5) * S, S, S, light if (i + j) % 2 else dark))
parts.append(W.flat('squares', (0, 0, BZ), (1, 0, 0), (0, 1, 0), sh, c))
for i, ch in enumerate('abcdefgh'):
    parts.append(W.glyphs('file', ch, (-4 * S + (i + 0.5) * S, -B / 2 + 0.01, BZ + 0.0003), (1, 0, 0), (0, 1, 0), 0.012, ink, depth=0.0, font='serif'))
for j in range(8):
    parts.append(W.glyphs('rank', str(j + 1), (-B / 2 + 0.01, -4 * S + (j + 0.5) * S, BZ + 0.0003), (1, 0, 0), (0, 1, 0), 0.012, ink, depth=0.0, font='serif'))
parts.append(W.flat('fold_line', (0, 0, BZ + 0.0004), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, B, 0.0012, board_e)], c))
for s in (-1, 1):
    parts.append(tk.lathe('hinge', [(0.0, 0.0), (0.004, 0.0), (0.004, 0.05), (0.0, 0.05)], (s * 0.1 - 0.025, B / 2 + 0.002, H + 0.009), brass, c, segs=8, axis='x', resample=0))
parts.append(W.bevbox('clasp', -0.015, -B / 2 - 0.004, H + 0.004, 0.015, -B / 2, H + 0.014, brass, bevel=0.001, segs=1))
# pieces: Soviet Staunton (lathe profiles), with small toppers
def prof(kind, s=1.0):
    base = [(0.0, 0.0), (0.014, 0.0), (0.0145, 0.004), (0.011, 0.007)]
    if kind == 'p':
        p = base + [(0.006, 0.014), (0.005, 0.02), (0.009, 0.022), (0.006, 0.024), (0.008, 0.03), (0.006, 0.036), (0.0, 0.038)]
    elif kind == 'r':
        p = base + [(0.009, 0.012), (0.008, 0.03), (0.011, 0.034), (0.011, 0.042), (0.0, 0.042)]
    elif kind == 'n':
        p = base + [(0.008, 0.012), (0.0085, 0.02), (0.0, 0.02)]
    elif kind == 'b':
        p = base + [(0.006, 0.016), (0.005, 0.03), (0.009, 0.032), (0.006, 0.034), (0.008, 0.042), (0.006, 0.05), (0.002, 0.054), (0.003, 0.057), (0.0, 0.058)]
    elif kind == 'q':
        p = base + [(0.007, 0.018), (0.0055, 0.04), (0.01, 0.043), (0.007, 0.046), (0.009, 0.056), (0.006, 0.06), (0.0035, 0.062), (0.0, 0.064)]
    else:
        p = base + [(0.0075, 0.018), (0.006, 0.044), (0.011, 0.047), (0.008, 0.05), (0.009, 0.06), (0.004, 0.064), (0.0, 0.065)]
    return [(r * s, z * s) for r, z in p]
order = 'rnbqkbnr'
for side, (m, rank0, rank1, rot) in (('white', (white_p, 0, 1, 0)), ('black', (black_p, 7, 6, 180))):
    for i in range(8):
        for kind, j in ((order[i], rank0), ('p', rank1)):
            x, y = -4 * S + (i + 0.5) * S, -4 * S + (j + 0.5) * S
            p = [tk.lathe('piece', prof(kind, 0.9 if kind == 'p' else 1.0), (x, y, BZ), m, c, segs=16, resample=3)]
            if kind == 'n':
                hy = 1 if side == 'white' else -1
                p.append(K.sweep('horse', [(x, y - hy * 0.002, BZ + 0.018), (x, y + hy * 0.002, BZ + 0.038), (x, y + hy * 0.008, BZ + 0.048), (x, y - hy * 0.006, BZ + 0.05)], [0.011, 0.012, 0.012, 0.008], [0.015, 0.013, 0.01, 0.007], m, c, n=10, resample=2))
                p.append(tk.blob('ears', (x, y + hy * 0.008, BZ + 0.055), (0.004, 0.004, 0.005), m, c, segs=6, rings=4))
            elif kind == 'k':
                p.append(W.bevbox('cross_v', x - 0.0018, y - 0.0018, BZ + 0.064, x + 0.0018, y + 0.0018, BZ + 0.078, m, bevel=0.0005, segs=1))
                p.append(W.bevbox('cross_h', x - 0.0055, y - 0.0018, BZ + 0.069, x + 0.0055, y + 0.0018, BZ + 0.073, m, bevel=0.0005, segs=1))
            elif kind == 'q':
                for t in range(8):
                    a = 2 * math.pi * t / 8
                    p.append(tk.blob('crown', (x + math.cos(a) * 0.006, y + math.sin(a) * 0.006, BZ + 0.062), (0.0018, 0.0018, 0.0025), m, c, segs=5, rings=3))
                p.append(tk.blob('crown_ball', (x, y, BZ + 0.067), (0.003, 0.003, 0.003), m, c, segs=6, rings=4))
            elif kind == 'r':
                for t in range(4):
                    a = 2 * math.pi * t / 4 + 0.4
                    p.append(W.bevbox('crenel', x + math.cos(a) * 0.008 - 0.002, y + math.sin(a) * 0.008 - 0.002, BZ + 0.042, x + math.cos(a) * 0.008 + 0.002, y + math.sin(a) * 0.008 + 0.002, BZ + 0.047, m, bevel=0.0004, segs=1))
            K.piece('%s_%s%d' % (side, 'abcdefgh'[i], j + 1), p)
# chess clock
ck = [W.bevbox('clock', 0.16, -0.27, H, 0.28, -0.2, H + 0.08, clock, bevel=0.005, segs=2)]
for k, x in enumerate((0.19, 0.25)):
    ck.append(W.flat('clock_face', (x, -0.2705, H + 0.045), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.022, 0.022, face), ('rect', 0, 0.008, 0.0015, 0.016, black_p), ('rect', 0.005, 0.0, 0.012, 0.0015, black_p), ('rect', 0.0, 0.016, 0.004, 0.004, red)], c))
    ck.append(tk.lathe('clock_button', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.012), (0.0, 0.014)], (x, -0.235, H + 0.08), black_p, c, segs=12, resample=0))
K.piece('chess_clock', ck)
K.mark('play_white', (0.0, -0.6, 0.0))
K.mark('play_black', (0.0, 0.6, 0.0))
tk.join(parts, 'chess_table_folding')
K.finish()
