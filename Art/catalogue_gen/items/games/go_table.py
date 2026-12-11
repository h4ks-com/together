import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('go_table')
M = tk.mat
c = tk.col('item')
random.seed(19)

# A goban: a solid block of kaya wood, golden with fine straight grain down its sides, standing on four carved
# gardenia-fruit feet, with the square 'blood pocket' hollowed in its underside; on top, the 19x19 grid of black
# lines with the nine star points; a game partly played, black and white stones on the board; two round lidded
# bowls of mulberry wood beside it, one of slate-black stones, one of shell-white, their lids upturned holding the
# captured stones.
kaya = M('wood_kaya', '#D9AE69', rough=0.45, paint=0.05, scale=4)
grain = M('wood_kaya_grain', '#C49554', rough=0.45, paint=0.03)
line = M('paint_ink_black', '#1B1A19', rough=0.6, paint=0.02)
black = M('ceramic_slate_black', '#1C1C1E', rough=0.3, paint=0.03, scale=5)
white = M('ceramic_shell_white', '#F2EFE6', rough=0.25, paint=0.03, scale=5)
mulb = M('wood_mulberry', '#8A5A2E', rough=0.4, paint=0.05, scale=4)

A = 0.225       # half the board
BZ0, BZ1 = 0.11, 0.25
parts = [W.bevbox('board', -A, -A * 1.07, BZ0, A, A * 1.07, BZ1, kaya, bevel=0.004, segs=2)]
for s in (-1, 1):
    sh = [('rect', 0, (k - 6) * 0.01, 2 * A - 0.01, 0.0015, grain) for k in range(13)]
    parts.append(W.flat('grain', (0, s * (A * 1.07 + 0.0003), (BZ0 + BZ1) / 2), (1, 0, 0) if s < 0 else (-1, 0, 0), (0, 0, 1), sh, c))
for sx in (-1, 1):
    for sy in (-1, 1):
        x, y = sx * (A - 0.06), sy * (A - 0.06)
        parts.append(tk.lathe('foot', [(0.0, 0.0), (0.02, 0.0), (0.03, 0.012), (0.035, 0.04), (0.028, 0.07), (0.02, 0.085), (0.024, 0.095), (0.018, BZ0 - 0.0), (0.0, BZ0)], (x, y, 0), kaya, c, segs=8, resample=3))
# grid
G = 0.42 / 18 * (2 * A - 0.03) / 0.42
L0 = -9 * G
sh = []
for i in range(19):
    sh.append(('rect', 0, L0 + i * G, 18 * G + 0.0012, 0.0012, line))
    sh.append(('rect', L0 + i * G, 0, 0.0012, 18 * G + 0.0012, line))
for i in (3, 9, 15):
    for j in (3, 9, 15):
        sh.append(('disc', L0 + i * G, L0 + j * G, 0.0025, 0.0025, line))
parts.append(W.flat('grid', (0, 0, BZ1), (1, 0, 0), (0, 1, 0), sh, c, step=0.0002))
# a game in progress
occ = set()
stones = []
for k in range(46):
    while True:
        i, j = random.randint(2, 16), random.randint(2, 16)
        if (i, j) not in occ:
            break
    occ.add((i, j))
    stones.append((i, j, k % 2))
def stone(p, m, name='stone'):
    return tk.lathe(name, [(0.0, 0.0), (0.009, 0.0015), (0.011, 0.0045), (0.008, 0.008), (0.0, 0.0095)], p, m, c, segs=14, resample=2)
for i, j, w in stones:
    parts.append(stone((L0 + i * G, L0 + j * G, BZ1 + 0.0004), white if w else black))
# bowls
bp = [(0.0, 0.0), (0.05, 0.0), (0.07, 0.02), (0.075, 0.05), (0.065, 0.075), (0.06, 0.08), (0.0, 0.08)]
for k, (x, m) in enumerate(((-0.33, black), (0.33, white))):
    parts.append(tk.lathe('bowl', bp, (x, 0.05, 0.0), mulb, c, segs=32, resample=3))
    parts.append(W.flat('opening', (x, 0.05, 0.0803), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.055, 0.055, M('wood_mulberry_inner', '#3E2716', rough=0.6))], c))
    for j in range(9):
        a = j * 2.4
        r = 0.012 * math.sqrt(j + 1)
        parts.append(stone((x + math.cos(a) * r, 0.05 + math.sin(a) * r, 0.0805 + 0.002 * (j % 2)), m))
    # the upturned lid with a few captured stones
    lx, ly = x, -0.13
    parts.append(tk.lathe('lid', [(0.0, 0.0), (0.035, 0.0), (0.06, 0.012), (0.075, 0.022), (0.07, 0.025), (0.055, 0.016), (0.0, 0.006)], (lx, ly, 0.0), mulb, c, segs=32, resample=2))
    for j in range(3):
        parts.append(stone((lx + (j - 1) * 0.02, ly + 0.005 * j, 0.007), white if m is black else black))
K.mark('play_n', (0.0, 0.55, 0.0))
K.mark('play_s', (0.0, -0.55, 0.0))
tk.join(parts, 'go_table')
K.finish()
