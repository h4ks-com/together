import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rest_open_sign')
M = tk.mat
c = tk.col('item')

# A restaurant's Open sign: a painted board hung on little chains from a turned wooden frame, with two small plaques
# (Rush, Relaxed) hanging under it. The game writes the words on it (and the clock of a rush).
oak = M('wood_sign_oak', '#B98552', rough=0.6, paint=0.05, scale=5)
oak_dark = M('wood_sign_oak_dark', '#8E5F38', rough=0.6, paint=0.05, scale=5)
board = M('paint_sign_board', '#34584F', rough=0.75, paint=0.06, scale=4)
plaque = M('paint_sign_plaque', '#F4E4C6', rough=0.6, paint=0.04, scale=4)
gold = M('metal_sign_brass', '#D6AE62', rough=0.3, paint=0.03, scale=10)
rubber = M('rubber_sign_foot', '#4A3F45', rough=0.85, paint=0.02, scale=4)

X = 0.37            # the uprights, either side
TOP = 1.40          # the crossbar

# ---- the frame: turned uprights with ball finials, on splayed feet
for s in (-1, 1):
    tk.lathe('upright%d' % s, [(0.0, 0.0), (0.024, 0.0), (0.026, 0.03), (0.019, 0.07), (0.017, 0.5), (0.02, 0.56), (0.016, 0.62),
                              (0.017, 1.22), (0.021, 1.28), (0.018, 1.33), (0.02, 1.42), (0.012, 1.45), (0.028, 1.49), (0.027, 1.515), (0.0, 1.53)],
             (s * X, 0, 0.035), oak, c, segs=20, resample=3)
    # the foot: a long rounded runner under each upright, a little higher in the middle
    tk.box('foot%d' % s, s * X - 0.028, -0.2, 0.0, s * X + 0.028, 0.2, 0.045, oak_dark, c, bevel=0.012, segs=3)
    tk.box('foot_top%d' % s, s * X - 0.022, -0.07, 0.04, s * X + 0.022, 0.07, 0.06, oak_dark, c, bevel=0.008, segs=2)
    for y in (-0.185, 0.185):
        tk.cyl('pad', s * X, y, -0.004, 0.006, 0.016, 0.016, rubber, c, segs=12)
    # a gently bent brace from the foot up the upright, front and back
    for y in (-1, 1):
        tk.tube_path('brace%d%d' % (s, y), [(s * X, y * 0.15, 0.045), (s * X, y * 0.1, 0.09), (s * X, y * 0.05, 0.15), (s * X, y * 0.018, 0.22)], 0.0075, oak_dark, c, segs=8)
# the crossbar, turned, with collars where it meets the uprights
tk.lathe('crossbar', [(0.0, -X), (0.016, -X), (0.019, -X + 0.03), (0.014, -X + 0.06), (0.013, 0.0), (0.014, X - 0.06), (0.019, X - 0.03), (0.016, X), (0.0, X)],
         (0, 0, TOP), oak, c, segs=16, resample=0, axis='x')
# a scroll of brass under the crossbar's middle
tk.arc('scroll_l', (-0.05, 0, TOP - 0.04), 0.035, 0, 300, 0.004, gold, c, plane='xz', steps=18, segs=6)
tk.arc('scroll_r', (0.05, 0, TOP - 0.04), 0.035, 240, 540, 0.004, gold, c, plane='xz', steps=18, segs=6)

# ---- the board, hung on two short chains
BW, BH, BT = 0.62, 0.40, 0.024
BZ = 0.92           # its bottom
tk.box('board', -BW / 2, -BT / 2, BZ, BW / 2, BT / 2, BZ + BH, board, c, bevel=0.006, segs=2)
# a moulded wooden frame round it, both faces
for y in (-1, 1):
    fy = y * (BT / 2 + 0.004)
    for (x0, z0, x1, z1) in ((-BW / 2 - 0.02, BZ - 0.02, BW / 2 + 0.02, BZ + 0.012), (-BW / 2 - 0.02, BZ + BH - 0.012, BW / 2 + 0.02, BZ + BH + 0.02),
                             (-BW / 2 - 0.02, BZ, -BW / 2 + 0.012, BZ + BH), (BW / 2 - 0.012, BZ, BW / 2 + 0.02, BZ + BH)):
        tk.box('frame', x0, min(fy, fy - y * 0.012), z0, x1, max(fy, fy - y * 0.012), z1, oak, c, bevel=0.005, segs=2)
    # a gilt line inset from the frame
    inset = 0.045
    for (x0, z0, x1, z1) in ((-BW / 2 + inset, BZ + inset, BW / 2 - inset, BZ + inset + 0.004), (-BW / 2 + inset, BZ + BH - inset - 0.004, BW / 2 - inset, BZ + BH - inset),
                             (-BW / 2 + inset, BZ + inset, -BW / 2 + inset + 0.004, BZ + BH - inset), (BW / 2 - inset - 0.004, BZ + inset, BW / 2 - inset, BZ + BH - inset)):
        tk.box('pinstripe', x0, min(fy, fy - y * 0.0015) - y * 0.0005, z0, x1, max(fy, fy - y * 0.0015) - y * 0.0005, z1, gold, c)
    # little corner rosettes
    for cx in (-BW / 2 + inset, BW / 2 - inset):
        for cz in (BZ + inset, BZ + BH - inset):
            tk.blob('rosette', (cx, y * (BT / 2 + 0.002), cz), (0.008, 0.003, 0.008), gold, c, segs=10, rings=6)
# chains: eye screws in the crossbar and the board, a few links between
for s in (-1, 1):
    x = s * (BW / 2 - 0.07)
    tk.arc('eye_top%d' % s, (x, 0, TOP - 0.03), 0.01, 0, 360, 0.0025, gold, c, plane='xz', steps=12, segs=6)
    tk.arc('eye_board%d' % s, (x, 0, BZ + BH + 0.03), 0.01, 0, 360, 0.0025, gold, c, plane='xz', steps=12, segs=6)
    z = TOP - 0.045
    k = 0
    while z > BZ + BH + 0.045:
        tk.arc('link%d%d' % (s, k), (x, 0, z), 0.009, 0, 360, 0.002, gold, c, plane='xz' if k % 2 == 0 else 'yz', steps=10, segs=5)
        z -= 0.015
        k += 1

# ---- the two plaques, hung from the board on rings: Rush (left as you face it), Relaxed (right)
PW, PH, PT = 0.27, 0.105, 0.018
PZ = 0.80           # their middles
for name, x in (('rush', -0.16), ('relaxed', 0.16)):
    tk.box('plaque_' + name, x - PW / 2, -PT / 2, PZ - PH / 2, x + PW / 2, PT / 2, PZ + PH / 2, plaque, c, bevel=0.03, segs=5)
    for y in (-1, 1):
        # a thin wooden border on each face
        tk.box('plaque_rim', x - PW / 2 + 0.01, y * PT / 2 - 0.002, PZ - PH / 2 + 0.008, x + PW / 2 - 0.01, y * PT / 2 + 0.002, PZ - PH / 2 + 0.014, oak_dark, c, bevel=0.002, segs=1)
        tk.box('plaque_rim', x - PW / 2 + 0.01, y * PT / 2 - 0.002, PZ + PH / 2 - 0.014, x + PW / 2 - 0.01, y * PT / 2 + 0.002, PZ + PH / 2 - 0.008, oak_dark, c, bevel=0.002, segs=1)
        for px in (x - PW / 2 + 0.022, x + PW / 2 - 0.022):
            tk.blob('pin', (px, y * (PT / 2 + 0.001), PZ), (0.005, 0.002, 0.005), gold, c, segs=8, rings=5)
    for s in (-1, 1):
        rx = x + s * (PW / 2 - 0.05)
        tk.arc('ring', (rx, 0, PZ + PH / 2 + 0.012), 0.009, 0, 360, 0.002, gold, c, plane='yz', steps=10, segs=5)
        tk.arc('ring2', (rx, 0, BZ - 0.006), 0.009, 0, 360, 0.002, gold, c, plane='xz', steps=10, segs=5)
        tk.rod('hanger', (rx, 0, BZ - 0.014), (rx, 0, PZ + PH / 2 + 0.02), 0.0018, gold, c, segs=5)

# where the game writes: the board's front face, and each plaque's
K.mark('board', (0, -BT / 2 - 0.003, BZ + BH / 2))
K.mark('rush', (-0.16, -PT / 2 - 0.002, PZ))
K.mark('relaxed', (0.16, -PT / 2 - 0.002, PZ))
K.finish()
