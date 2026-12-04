import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('books_stack')
M = tk.mat
c = tk.col('item')

pages = M('paper_book_pages', '#F5EDDC', rough=0.8, paint=0.02, scale=30)
covers = [
    ('paint_book_rose', '#E8A3B2', 0.030, 0.0),
    ('paint_book_mint', '#A8D8C0', 0.040, 0.025),
    ('paint_book_lilac', '#B9A6E0', 0.026, -0.02),
    ('paint_book_butter', '#F4DC8C', 0.034, 0.01),
]
z = 0.0
for i, (mname, hexc, th, dx) in enumerate(covers):
    cov = M(mname, hexc, rough=0.7, paint=0.04, scale=6)
    w, d = 0.16, 0.11
    x0, x1 = -w / 2 + dx, w / 2 + dx
    y0, y1 = -d / 2, d / 2
    # front and back covers, spine on the back edge
    tk.box('book%d_cover_lo' % i, x0, y0, z, x1, y1, z + 0.008, cov, c, bevel=0.003, segs=2)
    tk.box('book%d_cover_hi' % i, x0, y0, z + th - 0.008, x1, y1, z + th, cov, c, bevel=0.003, segs=2)
    tk.box('book%d_spine' % i, x0, y1 - 0.012, z, x1, y1, z + th, cov, c, bevel=0.003, segs=2)
    # visible page block on the open side
    tk.box('book%d_pages' % i, x0 + 0.004, y0 + 0.006, z + 0.008, x1 - 0.004, y1 - 0.012, z + th - 0.008, pages, c)
    z += th
    # a gold title band on the spine
    tk.box('book%d_band' % i, x0 + 0.02, y1 - 0.0005, z - th * 0.6, x1 - 0.02, y1 + 0.001, z - th * 0.4,
           M('metal_gilt', '#D9B75A', rough=0.3, paint=0.03, scale=10), c, bevel=0.0)

K.finish()
