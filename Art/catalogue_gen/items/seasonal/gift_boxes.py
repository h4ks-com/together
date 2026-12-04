import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('gift_boxes')
M = tk.mat
c = tk.col('item')
pink = M('paper_gift_pink', '#F4A9C0', rough=0.6, paint=0.04, scale=5)
blue = M('paper_gift_blue', '#9CC8F0', rough=0.6, paint=0.04, scale=5)
mint = M('paper_gift_mint', '#A8E6CF', rough=0.6, paint=0.04, scale=5)
cream = M('paper_gift_cream', '#FFF1DC', rough=0.6, paint=0.04, scale=5)
ribbon = M('paper_ribbon_gold', '#F5C84C', rough=0.35, paint=0.03)
white = M('paper_ribbon_white', '#FFFFFF', rough=0.5, paint=0.03)
S = 0.5   # the whole pile is built at full size and halved to the 0.6 m item size


def bx(name, x0, y0, z0, x1, y1, z1, m, bev=0.008):
    return tk.box(name, x0 * S, y0 * S, z0 * S, x1 * S, y1 * S, z1 * S, m, c, bevel=bev * S, segs=2)


def ribbons(x0, y0, z0, x1, y1, z1, m):
    """A cross of ribbon over the top and round the front, on a box spanning these coords."""
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w = (x1 - x0) * 0.06
    out = [
        bx('rib_top_y', cx - w, y0 - 0.004, z1, cx + w, y1 + 0.004, z1 + 0.004, m, 0),
        bx('rib_top_x', x0 - 0.004, cy - w, z1, x1 + 0.004, cy + w, z1 + 0.004, m, 0),
        bx('rib_front', cx - w, y0 - 0.004, z0, cx + w, y0 + 0.004, z1, m, 0),
    ]
    return out


parts = []
# the big base box, pink, with a gold cross ribbon and a bow
parts.append(bx('box_a', -0.3, -0.2, 0.0, 0.3, 0.2, 0.3, pink))
parts += ribbons(-0.3, -0.2, 0.0, 0.3, 0.2, 0.3, ribbon)
parts.append(tk.arc('bow_l', (-0.07 * S, 0, 0.33 * S), 0.07 * S, 0, 360, 0.012 * S, ribbon, c, plane='xz', steps=20, segs=6))
parts.append(tk.arc('bow_r', (0.07 * S, 0, 0.33 * S), 0.07 * S, 0, 360, 0.012 * S, ribbon, c, plane='xz', steps=20, segs=6))
# a blue box, shorter, sitting beside it
parts.append(bx('box_b', 0.3, -0.15, 0.0, 0.62, 0.15, 0.22, blue))
parts += ribbons(0.3, -0.15, 0.0, 0.62, 0.15, 0.22, white)
# a mint box on top of the pink one, turned a little
parts.append(bx('box_c', -0.22, 0.02, 0.3, 0.1, 0.3, 0.52, mint))
parts += ribbons(-0.22, 0.02, 0.3, 0.1, 0.3, 0.52, ribbon)
# a small cream box in front, with a white ribbon
parts.append(bx('box_d', -0.62, -0.1, 0.0, -0.3, 0.1, 0.16, cream))
parts += ribbons(-0.62, -0.1, 0.0, -0.3, 0.1, 0.16, white)
K.finish()
