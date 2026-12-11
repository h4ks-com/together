import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('guardian_lions')
M = tk.mat
c = tk.col('item')

# A pair of small stone guardian lions (shishi) to flank a doorway or a mantel: each sits upright on a carved
# plinth with a brocade-cloth drape carved over it; curly-maned (rows of snail-shell curls), bulging eyes, open
# grinning mouth, a ribbon and bell round the neck; the male (on the right as you face them) has his paw on an
# embroidered ball, the female (left) on a cub lying on its back. Grey granite, the drape and the curls darker.
stone = M('ceramic_granite', '#9C9890', rough=0.8, paint=0.08, scale=6)
stone_dk = M('ceramic_granite_dark', '#6E6A64', rough=0.8, paint=0.08, scale=6)
stone_lt = M('ceramic_granite_light', '#B9B5AC', rough=0.75, paint=0.06, scale=6)
bell = M('ceramic_granite_bell', '#86827A', rough=0.7, paint=0.06)

def lion(cx, male):
    out = []
    # plinth with drape
    out.append(W.bevbox('plinth', cx - 0.09, -0.11, 0.0, cx + 0.09, 0.11, 0.07, stone, bevel=0.008, segs=2))
    out.append(W.bevbox('plinth_top', cx - 0.1, -0.12, 0.07, cx + 0.1, 0.12, 0.085, stone_dk, bevel=0.004, segs=1))
    for s in (-1, 1):
        out.append(W.bevbox('drape', cx - 0.07, s * 0.122 - 0.004, 0.025, cx + 0.07, s * 0.122 + 0.004, 0.085, stone_dk, bevel=0.003, segs=1))
        out.append(tk.blob('drape_tassel', (cx, s * 0.124, 0.02), (0.012, 0.006, 0.014), stone_dk, c, segs=8, rings=5))
    Z = 0.085
    # body sitting: haunches behind, chest upright, front legs straight down
    out.append(tk.blob('haunch', (cx, 0.035, Z + 0.06), (0.075, 0.07, 0.065), stone, c, segs=18, rings=12))
    out.append(tk.blob('chest', (cx, -0.02, Z + 0.13), (0.06, 0.055, 0.085), stone, c, segs=18, rings=12))
    for sx in (-1, 1):
        out.append(tk.tube_path('front_leg', [(cx + sx * 0.04, -0.045, Z + 0.12), (cx + sx * 0.042, -0.06, Z + 0.06), (cx + sx * 0.042, -0.065, Z + 0.015)], [0.024, 0.02, 0.02], stone, c, segs=10))
        out.append(tk.blob('paw', (cx + sx * 0.042, -0.075, Z + 0.012), (0.024, 0.03, 0.014), stone_lt, c, segs=10, rings=6))
        out.append(tk.blob('hind_paw', (cx + sx * 0.065, -0.02, Z + 0.012), (0.022, 0.032, 0.013), stone_lt, c, segs=10, rings=6))
    # head: big and square-ish, bulging eyes, open mouth with teeth
    HZ = Z + 0.26
    out.append(tk.blob('head', (cx, -0.035, HZ), (0.062, 0.055, 0.058), stone, c, segs=18, rings=12))
    out.append(tk.blob('muzzle', (cx, -0.085, HZ - 0.02), (0.04, 0.025, 0.025), stone_lt, c, segs=14, rings=8))
    out.append(tk.blob('mouth', (cx, -0.1, HZ - 0.035), (0.028, 0.012, 0.01), M('ceramic_granite_shadow', '#3E3B37', rough=0.9), c, segs=10, rings=6))
    for sx in (-1, 1):
        out.append(tk.blob('eye', (cx + sx * 0.025, -0.084, HZ + 0.015), (0.013, 0.01, 0.013), stone_lt, c, segs=10, rings=6))
        out.append(tk.blob('pupil', (cx + sx * 0.025, -0.094, HZ + 0.015), (0.005, 0.003, 0.005), stone_dk, c, segs=6, rings=4))
        out.append(tk.blob('brow', (cx + sx * 0.026, -0.08, HZ + 0.032), (0.018, 0.01, 0.008), stone_dk, c, segs=8, rings=5))
        out.append(tk.blob('ear', (cx + sx * 0.055, -0.02, HZ + 0.035), (0.015, 0.01, 0.02), stone, c, segs=8, rings=5))
        out.append(tk.blob('tooth', (cx + sx * 0.012, -0.108, HZ - 0.028), (0.005, 0.004, 0.006), stone_lt, c, segs=6, rings=4))
    out.append(tk.blob('nose', (cx, -0.112, HZ - 0.01), (0.014, 0.01, 0.009), stone_dk, c, segs=8, rings=5))
    # mane: rows of snail-shell curls over head and neck
    for row in range(4):
        n = 7 + row
        for k in range(n):
            a = math.pi * (0.1 + 0.8 * k / (n - 1))
            r = 0.06 + 0.006 * row
            x = cx + math.cos(a) * r * (1 if row < 3 else 1.1)
            y = -0.02 + 0.025 * row
            z = HZ - 0.06 + math.sin(a) * r + 0.03
            out.append(tk.blob('curl', (x, y, z), (0.012, 0.012, 0.012), stone_dk, c, segs=8, rings=5))
    for k in range(6):
        out.append(tk.blob('back_curl', (cx + (k % 2 - 0.5) * 0.04, 0.06 + 0.01 * (k // 2), Z + 0.2 - 0.04 * (k // 2)), (0.016, 0.012, 0.016), stone_dk, c, segs=8, rings=5))
    # ribbon and bell
    out.append(tk.arc('collar', (cx, -0.01, Z + 0.19), 0.05, 200, 340, 0.006, stone_dk, c, plane='xy', steps=12, segs=6))
    out.append(tk.blob('bell', (cx, -0.065, Z + 0.17), (0.013, 0.013, 0.015), bell, c, segs=10, rings=6))
    # tail: a fan of curls behind
    for k in range(3):
        out.append(tk.blob('tail', (cx + (k - 1) * 0.025, 0.1, Z + 0.1 + 0.02 * (k % 2)), (0.016, 0.014, 0.022), stone_dk, c, segs=8, rings=5))
    if male:
        bx = cx + 0.05
        out.append(tk.blob('ball', (bx, -0.085, Z + 0.035), (0.034, 0.034, 0.034), stone_lt, c, segs=16, rings=10))
        for k in range(4):
            out.append(tk.arc('ball_band', (bx, -0.085, Z + 0.035), 0.0345, 0, 360, 0.002, stone_dk, c, plane='xz' if k % 2 else 'yz', steps=20, segs=4))
    else:
        bx = cx - 0.05
        out.append(tk.blob('cub', (bx, -0.085, Z + 0.025), (0.032, 0.022, 0.02), stone_lt, c, segs=12, rings=8))
        out.append(tk.blob('cub_head', (bx - 0.03, -0.09, Z + 0.035), (0.018, 0.016, 0.016), stone_lt, c, segs=10, rings=6))
        for k in range(2):
            out.append(tk.blob('cub_paw', (bx + (k - 0.5) * 0.02, -0.095, Z + 0.05), (0.007, 0.007, 0.01), stone_lt, c, segs=6, rings=4))
    return out

parts = lion(-0.16, False) + lion(0.16, True)
tk.join(parts, 'guardian_lions')
K.finish()
