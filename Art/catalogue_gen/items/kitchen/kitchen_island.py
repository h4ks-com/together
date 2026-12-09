import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('kitchen_island')
M = tk.mat
c = tk.col('item')

sage = M('paint_sage', '#C9DDC0', rough=0.5, paint=0.04)
wood = M('wood_caramel', '#CC9367', rough=0.45, paint=0.05, scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
honey = M('wood_honey', '#DA9970', rough=0.45, paint=0.05, scale=2)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)

parts = []
# cabinet body with a recessed plinth
parts += C.case('cabinet', -0.84, 0.84, -0.34, 0.34, 0.07, 0.9, sage, c, t=0.02, bev=0.006)
for ux in (-0.27, 0.27):
    parts.append(C.upright('cabinet_div', ux, -0.34, 0.33, 0.09, 0.88, sage, c, t=0.02))
for n_, (bx0, bx1) in enumerate(((-0.82, -0.28), (-0.26, 0.26), (0.28, 0.82))):
    parts.append(C.board('cabinet_shelf', bx0, bx1, -0.3, 0.332, 0.5, sage, c))
    K.inside('cupboard_%d_floor' % (n_ + 1), (bx0 + 0.01, -0.32, 0.09), (bx1 - 0.01, 0.32, 0.48))
    K.inside('cupboard_%d_shelf' % (n_ + 1), (bx0 + 0.01, -0.29, 0.5), (bx1 - 0.01, 0.32, 0.87))
parts.append(tk.box('plinth', -0.82, -0.3, 0.0, 0.82, 0.3, 0.07, dark, c, bevel=0.006, segs=2))
# three shaker-style doors on the front (-y), each with a brass bar pull
for i, x0 in enumerate((-0.8, -0.26, 0.28)):
    q = [tk.box('door', x0, -0.36, 0.1, x0 + 0.52, -0.34, 0.88, sage, c, bevel=0.01, segs=3)]
    q.append(tk.box('door_inset', x0 + 0.04, -0.365, 0.14, x0 + 0.48, -0.36, 0.84, sage, c, bevel=0.006, segs=2))
    hx0, hx1 = x0 + 0.14, x0 + 0.38
    q.append(tk.rod('pull', (hx0, -0.4, 0.76), (hx1, -0.4, 0.76), 0.009, brass, c, segs=8))
    for hx in (hx0, hx1):
        q.append(tk.rod('stand', (hx, -0.36, 0.76), (hx, -0.4, 0.76), 0.006, brass, c, segs=6))
    K.part('door_%d' % (i + 1), q, kind='door', hinge=(x0 + 0.52 if i == 2 else x0, -0.35, 0.1), angle=105)
# oak worktop slab with rounded edges
parts.append(tk.box('top', -0.92, -0.42, 0.9, 0.92, 0.42, 0.94, wood, c, bevel=0.014, segs=3))

tk_join = tk.join(parts, 'kitchen_island')

# two bar stools in front, turned from the same rule as the other turned seating
def stool(name, x, y):
    seat = tk.lathe('seat', [(0.0, 0.72), (0.16, 0.72), (0.175, 0.73), (0.18, 0.745), (0.17, 0.755), (0.0, 0.756)],
                    (x, y, 0), honey, c, segs=40)
    post = tk.lathe('post', [(0.0, 0.0), (0.016, 0.0), (0.02, 0.02), (0.016, 0.12), (0.02, 0.3), (0.018, 0.55), (0.02, 0.71), (0.0, 0.71)],
                    (x, y, 0), brass, c, segs=18)
    ring = tk.lathe('ring', [(0.12, 0.25), (0.135, 0.25), (0.14, 0.26), (0.135, 0.27), (0.12, 0.27)], (x, y, 0), brass, c, segs=36, resample=0, closed=True)
    foot = tk.lathe('foot', [(0.0, 0.0), (0.16, 0.0), (0.17, 0.008), (0.16, 0.018), (0.0, 0.018)], (x, y, 0), dark, c, segs=36)
    return tk.join([seat, post, ring, foot], name)

stool('stool_1', -0.35, -0.7)
stool('stool_2', 0.35, -0.7)

K.finish()
