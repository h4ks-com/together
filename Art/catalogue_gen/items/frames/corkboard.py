import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('corkboard')
M = tk.mat
c = tk.col('item')
random.seed(8)

wood = M('wood_honey', '#DA9970', scale=2)
cork = M('wood_cork', '#D4A373', paint=0.1, scale=12)
note_y = M('paper_note_butter', '#FFF1A8', paint=0.02)
note_m = M('paper_note_mint', '#D3F0E0', paint=0.02)
note_r = M('paper_note_rose', '#FFD1DC', paint=0.02)
pin = M('plastic_pin_red', '#EE5577', rough=0.4, paint=0.02)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

W, H, bw = 0.8, 0.6, 0.04
y0, y1 = -0.03, 0.012
z0 = 0.0
# wooden frame around the board
tk.box('top', -W / 2, y0, z0 + H - bw, W / 2, y1, z0 + H, wood, c, bevel=0.008, segs=3)
tk.box('bot', -W / 2, y0, z0, W / 2, y1, z0 + bw, wood, c, bevel=0.008, segs=3)
tk.box('L', -W / 2, y0, z0, -W / 2 + bw, y1, z0 + H, wood, c, bevel=0.008, segs=3)
tk.box('R', W / 2 - bw, y0, z0, W / 2, y1, z0 + H, wood, c, bevel=0.008, segs=3)
# the cork surface, just inside the frame
ix, iz0, iz1 = W / 2 - bw, z0 + bw, z0 + H - bw
tk.box('cork', -ix, -0.02, iz0, ix, 0.0, iz1, cork, c, bevel=0.003, segs=2)

# a pinned photo slot at the top left, then notes and pins across the rest of the board
tk.flat('photo', (-0.14, -0.026, 0.42), (1, 0, 0), (0, 0, 1),
        [('rect', 0, 0, 0.2, 0.15, photo)], c)
notes = [(-0.22, 0.2, 0.15, 0.13, note_y), (0.02, 0.3, 0.14, 0.12, note_m), (0.24, 0.42, 0.12, 0.14, note_r),
         (-0.25, 0.04, 0.14, 0.12, note_m), (-0.05, 0.1, 0.16, 0.14, note_y), (0.22, 0.12, 0.12, 0.1, note_y)]
for k, (x, z, w, h, m) in enumerate(notes):
    # notes sit just in front of the cork face, square to it
    tk.box('note_%d' % k, x - w / 2, -0.026, z, x + w / 2, -0.023, z + h, m, c, bevel=0.001, segs=1)
    tk.blob('pin_%d' % k, (x, -0.027, z + h - 0.02), (0.008, 0.005, 0.008), pin, c, segs=8, rings=6)

K.finish()
