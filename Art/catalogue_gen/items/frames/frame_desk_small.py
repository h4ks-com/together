import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_desk_small')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#A96E4E', scale=2)
pink = M('paint_pastel_pink', '#F2B5C4', paint=0.03)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

W, H, bw = 0.15, 0.2, 0.02
zb = 0.03     # the frame rests on a small stand
y0, y1 = -0.03, 0.01
# the frame
tk.box('top', -W / 2, y0, zb + H - bw, W / 2, y1, zb + H, wood, c, bevel=0.005, segs=2)
tk.box('bot', -W / 2, y0, zb, W / 2, y1, zb + bw, wood, c, bevel=0.005, segs=2)
tk.box('L', -W / 2, y0, zb, -W / 2 + bw, y1, zb + H, wood, c, bevel=0.005, segs=2)
tk.box('R', W / 2 - bw, y0, zb, W / 2, y1, zb + H, wood, c, bevel=0.005, segs=2)
ix, iz0, iz1 = W / 2 - bw, zb + bw, zb + H - bw
tk.box('lip_t', -ix, -0.036, iz1 - 0.008, ix, -0.029, iz1, pink, c, bevel=0.002, segs=2)
tk.box('lip_b', -ix, -0.036, iz0, ix, -0.029, iz0 + 0.008, pink, c, bevel=0.002, segs=2)
tk.box('lip_L', -ix, -0.036, iz0, -ix + 0.008, -0.029, iz1, pink, c, bevel=0.002, segs=2)
tk.box('lip_R', ix - 0.008, -0.036, iz0, ix, -0.029, iz1, pink, c, bevel=0.002, segs=2)
# the picture area
tk.flat('photo', (0, -0.005, zb + H / 2), (1, 0, 0), (0, 0, 1),
        [('rect', 0, 0, 2 * ix - 0.016 - 0.004, H - 2 * bw - 0.016 - 0.004, photo)], c)
# the stand: a rounded foot and a back strut
tk.box('foot', -0.07, -0.03, 0.0, 0.07, 0.06, zb, wood, c, bevel=0.005, segs=2)
tk.rod('strut', (0, 0.04, zb), (0, 0.008, zb + 0.08), 0.007, wood, c, segs=8)

K.finish()
