import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('garmon')
M = tk.mat
c = tk.col('item')

# A garmon (Russian button accordion, the 'tulskaya' kind): two wooden end cases joined by bellows of red
# card with black-and-gold folds and metal corner guards; the right-hand case with two rows of 25 pearl
# buttons on the fingerboard, its grille decorated with chrome trim and painted flowers; the left case with a
# row of bass buttons and a leather strap; a leather shoulder strap; standing on end, bellows a little open.
wood = M('wood_garmon_case', '#6E2A1A', rough=0.3, paint=0.05, scale=4)
board = M('wood_garmon_board', '#1E1A18', rough=0.3, paint=0.04, scale=4)
bellows = M('fabric_bellows_red', '#B02028', rough=0.5, paint=0.05, scale=5)
fold = M('fabric_bellows_fold', '#1A1414', rough=0.5, paint=0.04)
gold = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
pearl = M('plastic_button_pearl', '#F1ECE0', rough=0.2, paint=0.03)
leather = M('fabric_leather_brown', '#5A3620', rough=0.6, paint=0.06)
red = M('paint_folk_red', '#C8202A', rough=0.4, paint=0.03)
green = M('paint_folk_green', '#2E8A3A', rough=0.4, paint=0.03)

H, D = 0.34, 0.16      # case height and depth
CW = 0.07              # each case's width (x)
BL = 0.2               # bellows length when stood (a bit open)
X0 = -(BL / 2 + CW)
parts = []
# left (bass) case and right (treble) case
for s in (-1, 1):
    xa = s * BL / 2
    xb = s * (BL / 2 + CW)
    parts.append(W.bevbox('case', min(xa, xb), -D / 2, 0.0, max(xa, xb), D / 2, H, wood, bevel=0.006, segs=2))
    # grille on the front (-y) with chrome trim and painted flowers
    cx = (xa + xb) / 2
    sh = [('rect', 0, H / 2, CW - 0.016, H - 0.04, board)] + W.flower_flat(0, H * 0.65, 0.016, red, gold, n=6) + W.flower_flat(0, H * 0.35, 0.012, red, gold, n=5)
    sh += [('disc', 0.012, H * 0.5, 0.012, 0.005, green), ('disc', -0.012, H * 0.5, 0.012, 0.005, green)]
    parts.append(W.flat('grille', (cx, -D / 2 - 0.0005, 0), (1, 0, 0), (0, 0, 1), sh, c))
    for z in (0.012, H - 0.012):
        parts.append(tk.rod('trim', (min(xa, xb) + 0.004, -D / 2 - 0.002, z), (max(xa, xb) - 0.004, -D / 2 - 0.002, z), 0.0025, chrome, c, segs=6))
# the treble fingerboard on the right case's outer side? on a garmon the buttons are on the right case's
# rear-facing edge (+y side) in two rows
xr0, xr1 = BL / 2, BL / 2 + CW
parts.append(W.bevbox('fingerboard', xr0 + 0.008, D / 2, 0.03, xr1 - 0.008, D / 2 + 0.012, H - 0.03, board, bevel=0.002, segs=1))
for row, xo in enumerate((0.022, 0.045)):
    n = 13 if row == 0 else 12
    for k in range(n):
        z = 0.05 + k * (H - 0.1) / 12 + (0.012 if row else 0)
        parts.append(tk.lathe('button', [(0.0, 0.0), (0.0055, 0.0), (0.0055, 0.006), (0.0, 0.0075)], (xr0 + xo, D / 2 + 0.012, z), pearl, c, segs=10, axis='y', resample=0))
# bass buttons on the left case's outer end
for k in range(6):
    for j in range(2):
        parts.append(tk.lathe('bass_button', [(0.0, 0.0), (0.006, 0.0), (0.006, 0.006), (0.0, 0.0075)], (-(BL / 2 + CW), -0.02 + j * 0.03, 0.1 + k * 0.03), pearl, c, segs=10, axis='x', resample=0))
        tk.rot(parts[-1], rz=180, pivot=(-(BL / 2 + CW), -0.02 + j * 0.03, 0.1 + k * 0.03))
parts.append(K.sweep('bass_strap', [(-(BL / 2 + CW) - 0.002, 0.05, 0.06), (-(BL / 2 + CW) - 0.03, 0.05, H / 2), (-(BL / 2 + CW) - 0.002, 0.05, H - 0.06)], [0.03] * 3, [0.003] * 3, leather, c, n=4, resample=3))
# bellows: zig-zag folds between the cases
NF = 12
for k in range(NF + 1):
    x = -BL / 2 + k * BL / NF
    inset = 0.0 if k % 2 == 0 else 0.008
    parts.append(W.bevbox('fold_frame', x - 0.0015, -D / 2 + inset, inset, x + 0.0015, D / 2 - inset, H - inset, fold, bevel=0.0, segs=1))
    if k < NF:
        xm = x + BL / NF / 2
        inset2 = 0.008 if k % 2 == 0 else 0.0
        parts.append(W.bevbox('fold', x, -D / 2 + 0.004, 0.004, x + BL / NF, D / 2 - 0.004, H - 0.004, bellows, bevel=0.0, segs=1))
    for (y, z) in ((-D / 2, 0.0), (D / 2, 0.0), (-D / 2, H), (D / 2, H)):
        if k % 2 == 0:
            parts.append(tk.blob('corner', (x, y - (0.002 if y < 0 else -0.002), z + (0.002 if z == 0 else -0.002)), (0.005, 0.005, 0.005), chrome, c, segs=6, rings=4))
# shoulder strap over the top
parts.append(K.sweep('strap', tk.densify([(xr0 + 0.03, D / 2 - 0.01, H), (0.1, D / 2 + 0.04, H + 0.12), (-0.05, D / 2 + 0.05, H + 0.14), (-BL / 2 - 0.03, D / 2 - 0.01, H)], 3), [0.035] * 10, [0.003] * 10, leather, c, n=4, resample=1))
tk.join(parts, 'garmon')
K.finish()
