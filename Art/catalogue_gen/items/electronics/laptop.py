import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('laptop')
M = tk.mat
c = tk.col('item')

silver = M('plastic_silver', '#C9CED6', rough=0.3, paint=0.02)
dark_s = M('plastic_charcoal', '#3A3642', rough=0.45, paint=0.02)
key = M('plastic_white', '#F7F5F0', rough=0.4, paint=0.02)
screen = M('pc_screen', '#2F3B55', rough=0.12, paint=0.03, emit='#5A7DB8', emit_strength=0.5)
st_pink = M('paint_sticker_pink', '#F08FAE', rough=0.6, paint=0.02)
st_mint = M('paint_sticker_mint', '#A6E0CF', rough=0.6, paint=0.02)
st_yel = M('paint_sticker_yellow', '#F7D978', rough=0.6, paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

HY, HZ = 0.12, 0.012     # hinge line: back edge of the base

# base: a slab with rounded edges, a keyboard deck of keys and a trackpad
tk.box('Base', -0.17, -0.12, 0.0, 0.17, HY, HZ, silver, c, bevel=0.004, segs=2)
p = []
for row in range(4):
    for col in range(12):
        x = -0.155 + col * 0.0275
        y = -0.1 + row * 0.042
        p.append(tk.box('key', x, y, HZ, x + 0.02, y + 0.03, HZ + 0.003, key, c))
tk.join(p, 'Keys')
tk.box('Trackpad', -0.07, -0.085, HZ, 0.07, -0.035, HZ + 0.0015, dark_s, c, bevel=0.001, segs=1)
tk.box('Feet', -0.14, -0.1, -0.003, 0.14, -0.095, 0.0, rubber, c)

# lid: a thin screen panel hinged at the back edge, opened to about 110 degrees
lid = []
lid.append(tk.box('LidBack', -0.17, HY - 0.012, HZ, 0.17, HY, HZ + 0.22, silver, c, bevel=0.006, segs=2))
lid.append(tk.box('LidScreen', -0.155, HY - 0.0135, HZ + 0.012, 0.155, HY - 0.0115, HZ + 0.205, screen, c))
lid.append(tk.box('StickerA', -0.11, HY - 0.0005, HZ + 0.12, -0.04, HY + 0.0015, HZ + 0.17, st_pink, c, bevel=0.001, segs=1))
lid.append(tk.box('StickerB', 0.02, HY - 0.0005, HZ + 0.03, 0.1, HY + 0.0015, HZ + 0.08, st_mint, c, bevel=0.001, segs=1))
lid.append(tk.box('StickerC', 0.06, HY - 0.0005, HZ + 0.14, 0.13, HY + 0.0015, HZ + 0.18, st_yel, c, bevel=0.001, segs=1))
lid_ob = tk.join(lid, 'Lid')
tk.rot(lid_ob, rx=-20, pivot=(0, HY, HZ))
K.finish()
