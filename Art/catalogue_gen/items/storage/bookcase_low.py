import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bookcase_low')
M = tk.mat
c = tk.col('item')
random.seed(11)

wood = M('wood_honey', '#DA9970', scale=2)
wood_c = M('wood_caramel', '#CC9367', scale=2)
wood_w = M('wood_walnut', '#A96E4E', scale=2)
ceramic = M('ceramic_mint', '#A6C5C3', rough=0.35, paint=0.03)
leaf = M('plant_leaf_green', '#7DB873', paint=0.05, scale=6)
soil = M('stone_soil', '#6B5141', paint=0.08)
books = [M('paper_book_rose', '#F2A7B8', paint=0.04), M('paper_book_mint', '#A8D8C8', paint=0.04),
         M('paper_book_lilac', '#C7B5E0', paint=0.04), M('paper_book_butter', '#F5E08E', paint=0.04),
         M('paper_book_sky', '#A8CDE8', paint=0.04), M('paper_book_cream', '#F3E9D2', paint=0.04)]

W, D, H = 1.2, 0.34, 0.9
# carcass, plinth, back and top
tk.box('side_L', -W / 2, -D / 2, 0.08, -W / 2 + 0.03, D / 2, H - 0.04, wood, c, bevel=0.01, segs=3)
tk.box('side_R', W / 2 - 0.03, -D / 2, 0.08, W / 2, D / 2, H - 0.04, wood, c, bevel=0.01, segs=3)
tk.box('back', -W / 2 + 0.03, D / 2 - 0.02, 0.08, W / 2 - 0.03, D / 2, H - 0.04, wood_w, c, bevel=0.004, segs=2)
tk.box('plinth', -W / 2 + 0.02, -D / 2 + 0.03, 0.0, W / 2 - 0.02, D / 2 - 0.03, 0.08, wood_c, c, bevel=0.012, segs=4)
tk.box('top', -W / 2 - 0.02, -D / 2 - 0.02, H - 0.04, W / 2 + 0.02, D / 2 + 0.02, H, wood_c, c, bevel=0.016, segs=5)

# three shelves dividing four open bays
zs = [0.08, 0.36, 0.63]
for z in zs[1:]:
    tk.box('shelf', -W / 2 + 0.03, -D / 2 + 0.01, z, W / 2 - 0.03, D / 2 - 0.02, z + 0.025, wood, c, bevel=0.006, segs=2)
tk.box('shelf_base', -W / 2 + 0.03, -D / 2 + 0.01, zs[0], W / 2 - 0.03, D / 2 - 0.02, zs[0] + 0.025, wood, c, bevel=0.006, segs=2)

# bays: books in the left and centre, a cute plant and a box on the right
tops = zs[1:] + [H - 0.04]
for i in range(len(zs)):
    zb = zs[i] + 0.025
    zt = tops[i]
    avail = zt - zb
    x = -W / 2 + 0.05
    limit = W / 2 - 0.05 if i != 2 else 0.0
    if i == 2:
        limit = 0.0
    while x < limit:
        w = random.uniform(0.024, 0.04)
        if x + w > limit:
            break
        h = avail * random.uniform(0.75, 0.95)
        tk.box('book', x, -0.14, zb, x + w, 0.1, zb + h, random.choice(books), c, bevel=0.003, segs=2)
        x += w + 0.002
        if random.random() < 0.05:
            x += 0.05

# a leaning fresh stack of books and a box in the right of the bottom bay
bx0 = 0.2
for k in range(4):
    tk.box('stack', bx0, -0.12, zs[0] + 0.025 + 0.034 * k, bx0 + 0.25, 0.1, zs[0] + 0.025 + 0.034 * (k + 1) - 0.004, books[k % len(books)], c, bevel=0.004, segs=2)

# plant pot on the middle bay, right side
px, py, pz = 0.36, -0.02, zs[1] + 0.025
tk.lathe('pot', [(0.0, 0.0), (0.05, 0.0), (0.06, 0.04), (0.065, 0.08), (0.058, 0.09), (0.0, 0.09)], (px, py, pz), ceramic, c, segs=28)
tk.lathe('soil', [(0.0, 0.0), (0.056, 0.0), (0.0, 0.0)], (px, py, pz + 0.085), soil, c, segs=24, resample=0)
for (dx, dy, dz, s, rx, ry) in [(0, 0, 0.17, (0.05, 0.05, 0.1), 0, 0), (0.05, 0.02, 0.15, (0.035, 0.035, 0.085), 20, 10),
                               (-0.045, 0.01, 0.155, (0.035, 0.035, 0.085), -15, 5), (0.01, -0.05, 0.14, (0.03, 0.03, 0.075), 10, -25)]:
    tk.blob('leaf', (px + dx, py + dy, pz + dz), s, leaf, c, rx=rx, ry=ry, segs=10, rings=6)

K.finish()
