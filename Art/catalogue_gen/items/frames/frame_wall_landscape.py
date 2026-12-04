import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_wall_landscape')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#A96E4E', scale=2)
wood_l = M('wood_honey', '#DA9970', scale=2)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)


def frame_rect(name, z0, W, H, bw, m, lm):
    """Rectangular picture frame, bottom at z0, centred on x=0, front at y=-0.035, back at y=0.012."""
    y0, y1 = -0.035, 0.012
    tk.box(name + '_top', -W / 2, y0, z0 + H - bw, W / 2, y1, z0 + H, m, c, bevel=0.006, segs=2)
    tk.box(name + '_bot', -W / 2, y0, z0, W / 2, y1, z0 + bw, m, c, bevel=0.006, segs=2)
    tk.box(name + '_L', -W / 2, y0, z0, -W / 2 + bw, y1, z0 + H, m, c, bevel=0.006, segs=2)
    tk.box(name + '_R', W / 2 - bw, y0, z0, W / 2, y1, z0 + H, m, c, bevel=0.006, segs=2)
    # a slim inner lip (the rebate) and an outer bead
    ix, iz0, iz1, lw = W / 2 - bw, z0 + bw, z0 + H - bw, 0.014
    tk.box(name + '_lip_t', -ix, -0.042, iz1 - lw, ix, -0.034, iz1, lm, c, bevel=0.003, segs=2)
    tk.box(name + '_lip_b', -ix, -0.042, iz0, ix, -0.034, iz0 + lw, lm, c, bevel=0.003, segs=2)
    tk.box(name + '_lip_L', -ix, -0.042, iz0, -ix + lw, -0.034, iz1, lm, c, bevel=0.003, segs=2)
    tk.box(name + '_lip_R', ix - lw, -0.042, iz0, ix, -0.034, iz1, lm, c, bevel=0.003, segs=2)
    tk.box(name + '_bead', -W / 2 - 0.004, -0.04, z0 - 0.004, W / 2 + 0.004, -0.035, z0 + H + 0.004, lm, c, bevel=0.002, segs=1)
    # the picture area: one flat quad, facing the front
    tk.flat(name + '_photo', (0, -0.005, z0 + H / 2), (1, 0, 0), (0, 0, 1),
            [('rect', 0, 0, 2 * ix - 2 * lw - 0.004, H - 2 * bw - 2 * lw - 0.004, photo)], c)


frame_rect('frame', 0.0, 0.7, 0.5, 0.05, wood, wood_l)

K.finish()
