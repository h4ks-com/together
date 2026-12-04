import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('bookcase_tall')
M = tk.mat
c = tk.col('item')
random.seed(7)

wood = M('wood_honey', '#DA9970', scale=2)
wood_c = M('wood_caramel', '#CC9367', scale=2)
wood_w = M('wood_walnut', '#A96E4E', scale=2)
ceramic = M('ceramic_pink', '#F2B5C4', rough=0.35, paint=0.03)
leaf = M('plant_leaf_green', '#7DB873', paint=0.05, scale=6)
soil = M('stone_soil', '#6B5141', paint=0.08)
books = [M('paper_book_rose', '#F2A7B8', paint=0.04), M('paper_book_mint', '#A8D8C8', paint=0.04),
         M('paper_book_lilac', '#C7B5E0', paint=0.04), M('paper_book_butter', '#F5E08E', paint=0.04),
         M('paper_book_sky', '#A8CDE8', paint=0.04), M('paper_book_cream', '#F3E9D2', paint=0.04),
         M('paper_book_terra', '#D98E73', paint=0.04)]

# carcass: sides, plinth, back, top with moulded cornice
tk.box('side_L', -0.45, -0.17, 0.08, -0.42, 0.17, 1.94, wood, c, bevel=0.01, segs=3)
tk.box('side_R', 0.42, -0.17, 0.08, 0.45, 0.17, 1.94, wood, c, bevel=0.01, segs=3)
tk.box('back', -0.42, 0.15, 0.08, 0.42, 0.165, 1.94, wood_w, c, bevel=0.004, segs=2)
tk.box('plinth', -0.42, -0.15, 0.0, 0.42, 0.15, 0.08, wood_c, c, bevel=0.012, segs=4)
tk.box('top', -0.46, -0.18, 1.94, 0.46, 0.18, 1.98, wood_c, c, bevel=0.016, segs=5)
tk.box('cornice', -0.48, -0.2, 1.98, 0.48, 0.2, 2.0, wood_c, c, bevel=0.009, segs=3)

# shelves
zs = [0.08, 0.5, 0.92, 1.34, 1.76]
for i, z in enumerate(zs):
    tk.box('shelf', -0.42, -0.16, z, 0.42, 0.16, z + 0.025, wood, c, bevel=0.006, segs=2)

# books in each bay, a spaced gap now and then, one bay holds a potted plant
tops = zs[1:] + [1.94]
for i in range(len(zs)):
    zb = zs[i] + 0.025
    zt = tops[i]
    avail = zt - zb
    x = -0.4
    while x < 0.4:
        if i == 3 and x > 0.1:
            break
        w = random.uniform(0.022, 0.038)
        if x + w > 0.4:
            break
        if random.random() < 0.07:
            x += 0.045
            continue
        h = avail * random.uniform(0.82, 0.96)
        tilt = random.random() < 0.06
        if tilt:
            h *= 0.8
        yb = -0.14
        yt = 0.1 + random.uniform(0.0, 0.02)
        tk.box('book', x, yb, zb, x + w, yt, zb + h, random.choice(books), c, bevel=0.003, segs=2)
        x += w + 0.002

# potted plant on the upper-right of the fourth bay
px, py, pz = 0.24, -0.03, zs[3] + 0.025
tk.lathe('pot', [(0.0, 0.0), (0.05, 0.0), (0.066, 0.04), (0.07, 0.09), (0.064, 0.105), (0.0, 0.105)], (px, py, pz), ceramic, c, segs=28)
tk.lathe('soil', [(0.0, 0.0), (0.062, 0.0), (0.0, 0.0)], (px, py, pz + 0.1), soil, c, segs=24, resample=0)
for (dx, dy, dz, s, rx, ry) in [(0, 0, 0.2, (0.05, 0.05, 0.11), 0, 0), (0.05, 0.02, 0.17, (0.035, 0.035, 0.09), 20, 10),
                               (-0.045, 0.01, 0.18, (0.035, 0.035, 0.09), -15, 5), (0.01, -0.05, 0.16, (0.03, 0.03, 0.08), 10, -25)]:
    tk.blob('leaf', (px + dx, py + dy, pz + dz), s, leaf, c, rx=rx, ry=ry, segs=10, rings=6)
tk.rod('stem', (px, py, pz + 0.1), (px + 0.005, py, pz + 0.2), 0.004, wood_w, c, segs=5)

K.finish()
