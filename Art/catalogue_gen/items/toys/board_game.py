import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('board_game')
M = tk.mat
c = tk.col('item')

card = M('paper_boardgame_box', '#F8F1E4', rough=0.6, paint=0.02, scale=8)
mint = M('paint_boardgame_mint', '#A9DCC6', rough=0.6, paint=0.04, scale=6)
rose = M('paint_boardgame_rose', '#F2A7B8', rough=0.6, paint=0.04, scale=6)
gold = M('paint_boardgame_gold', '#F2D27A', rough=0.6, paint=0.04, scale=6)
navy = M('paint_boardgame_navy', '#4E5A86', rough=0.6, paint=0.04, scale=6)
piece = M('plastic_boardgame_piece', '#FFFFFF', rough=0.3, paint=0.02, scale=6)

W, D, Hb = 0.45, 0.3, 0.07
# the base of the box, a thin lid on top that sits a touch proud
tk.box('box_base', -W / 2, -D / 2, 0.0, W / 2, D / 2, Hb, card, c, bevel=0.004, segs=2)
tk.box('box_lid', -W / 2 - 0.004, -D / 2 - 0.004, Hb, W / 2 + 0.004, D / 2 + 0.004, Hb + 0.012, mint, c, bevel=0.005, segs=3)
# the art: panels on the lid top and a band round the front
tk.flat('box_art', (0, 0, Hb + 0.0125), (1, 0, 0), (0, 1, 0), [
    ('rect', 0, 0, W - 0.06, D - 0.06, mint),
    ('rect', 0, 0, W - 0.14, D - 0.14, card),
    ('disc', -0.09, 0.03, 0.07, 0.07, rose),
    ('disc', 0.09, -0.03, 0.06, 0.06, gold),
    ('rect', 0.0, -0.09, 0.2, 0.03, navy),
], c)
# a gold label on the front
tk.flat('box_label', (0, -D / 2 - 0.0045, Hb * 0.5 + 0.005), (1, 0, 0), (0, 0, 1), [
    ('rect', 0, 0, W - 0.2, Hb - 0.02, gold),
    ('rect', 0, 0, W - 0.24, Hb - 0.04, card),
], c)
# the game pieces, standing on the lid as the box is set out
for i, (x, y, m) in enumerate([(-0.14, 0.0, rose), (-0.07, 0.04, gold), (0.02, -0.02, navy),
                               (0.12, 0.05, mint)]):
    tk.lathe('piece%d' % i, [(0.0, 0.0), (0.02, 0.0), (0.02, 0.004), (0.012, 0.008), (0.012, 0.02), (0.0, 0.022)],
             (x, y, Hb + 0.012), m, c, segs=20, resample=0)
# dice, two, with dots
for i, (x, y) in enumerate([(0.0, 0.2), (0.05, 0.22)]):
    z = Hb + 0.012
    tk.box('die%d' % i, x - 0.012, y - 0.012, z, x + 0.012, y + 0.012, z + 0.024, piece, c, bevel=0.003, segs=2)
    # pips on the top face
    for px, py in ((-0.006, -0.006), (0.006, 0.006)):
        tk.blob('pip%d_%d' % (i, px > 0), (x + px, y + py, z + 0.0245), (0.0025, 0.0025, 0.0012), navy, c, segs=8, rings=4)

K.finish()
