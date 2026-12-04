import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('flowers_vase_roses')
M = tk.mat
c = tk.col('item')
glass = M('glass_clear', '#E4F4F2', rough=0.05, paint=0.0)
rose_o = M('paint_rose_pink', '#F0799B', rough=0.55, paint=0.07, scale=5)
rose_i = M('paint_rose_deep', '#D9557C', rough=0.55, paint=0.07, scale=5)
leafm = M('plant_rose_leaf', '#5BA56A', rough=0.5, paint=0.06, scale=4)
stemm = M('plant_rose_stem', '#4C8A56', rough=0.5, paint=0.04)
rnd = P.rnd(21)

parts = []
# glass vase, open top: a closed solid with the water-line cap at the top
parts.append(tk.lathe('vase', [(0.0, 0.0), (0.06, 0.0), (0.1, 0.05), (0.12, 0.14), (0.1, 0.2), (0.075, 0.24), (0.072, 0.245), (0.0, 0.245)],
                      (0, 0, 0), glass, c, segs=40))
parts.append(tk.lathe('water', [(0.0, 0.01), (0.1, 0.01), (0.115, 0.1), (0.1, 0.17), (0.0, 0.17)], (0, 0, 0), glass, c, segs=40, resample=0))
for k in range(9):
    a = k * 2 * math.pi / 9 + rnd.uniform(-0.25, 0.25)
    r = rnd.uniform(0.0, 0.035)
    cx, cy = math.cos(a), math.sin(a)
    bx, by = cx * r, cy * r
    head_z = rnd.uniform(0.35, 0.44)
    lean = rnd.uniform(0.02, 0.06)
    top = (bx + cx * lean, by + cy * lean, head_z)
    parts.append(P.stem(c, [(bx * 0.5, by * 0.5, 0.03), (bx + cx * 0.01, by + cy * 0.01, 0.22), top], 0.0045, 0.0035, stemm, 'rstem', segs=5))
    # rose: two rings of petals, the outer one bigger, cupped and pleated
    rr = rnd.uniform(0.042, 0.05)
    parts.append(tk.lathe('rose_out', [(0.0, 0.0), (rr * 0.55, 0.0), (rr, 0.02), (rr * 1.02, 0.045), (rr * 0.9, 0.07), (0.0, 0.06)],
                          (top[0], top[1], top[2] - 0.03), rose_o, c, segs=30, pleats=(7, 0.08), resample=3))
    parts.append(tk.lathe('rose_in', [(0.0, 0.03), (rr * 0.45, 0.03), (rr * 0.55, 0.05), (rr * 0.4, 0.075), (0.0, 0.07)],
                          (top[0], top[1], top[2] - 0.03), rose_i, c, segs=20, pleats=(5, 0.1), resample=3))
    # two leaves on the stem, sitting just under the head
    for j, sgn in enumerate((1, -1)):
        bs = (bx + cx * 0.01, by + cy * 0.01, 0.2 + 0.03 * j)
        parts.append(P.leaf(c, bs, (cx * 0.8 - cy * 0.4 * sgn, cy * 0.8 + cx * 0.4 * sgn, 0.25), 0.07, 0.04, leafm,
                            droop=0.15, fold=0.2, cols=4, rows=3, name='rleaf'))
M_obj = P.gather('flowers_vase_roses')
K.finish()
