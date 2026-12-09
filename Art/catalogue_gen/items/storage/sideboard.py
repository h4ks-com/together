import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('sideboard')
M = tk.mat
c = tk.col('item')

teak = M('wood_teak', '#C58A5B', scale=2)
teak_d = M('wood_teak_dark', '#A8704A', scale=2)
pale = M('paint_mint', '#BFE0D2', paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)

W, D, H = 1.6, 0.42, 0.8
LEG = 0.14
B = LEG
# top slab, carcass sides, and the bottom
tk.box('top', -W / 2 - 0.01, -D / 2 - 0.015, H - 0.035, W / 2 + 0.01, D / 2 + 0.01, H, teak, c, bevel=0.012, segs=4)
tk.box('side_L', -W / 2 + 0.01, -D / 2 + 0.01, B, -W / 2 + 0.03, D / 2 - 0.01, H - 0.035, teak, c, bevel=0.008, segs=3)
tk.box('side_R', W / 2 - 0.03, -D / 2 + 0.01, B, W / 2 - 0.01, D / 2 - 0.01, H - 0.035, teak, c, bevel=0.008, segs=3)
tk.box('bottom', -W / 2 + 0.03, -D / 2 + 0.01, B, W / 2 - 0.03, D / 2 - 0.01, B + 0.03, teak, c, bevel=0.008, segs=3)
tk.box('back', -W / 2 + 0.03, D / 2 - 0.03, B, W / 2 - 0.03, D / 2 - 0.01, H - 0.035, teak_d, c, bevel=0.004, segs=2)
tk.box('centre_board', -0.015, -D / 2 + 0.01, B, 0.015, D / 2 - 0.01, H - 0.035, teak, c, bevel=0.006, segs=2)

# left: two doors on the front. Right: a stack of three drawers.
fy = -D / 2 - 0.005
ht = H - 0.035 - B - 0.03
def front_pane(name, x0, x1, z0, z1):
    q = tk.box(name, x0, fy - 0.01, z0, x1, fy + 0.012, z1, pale, c, bevel=0.01, segs=3)
    return q

# two tall doors, each with a bevelled panel and a brass pull
gl, gr = -W / 2 + 0.035, -0.015
for i, (x0, x1) in enumerate(((gl, (gl + gr) / 2 - 0.004), ((gl + gr) / 2 + 0.004, gr))):
    z0, z1 = B + 0.03 + 0.008, H - 0.035 - 0.008
    q = [front_pane('door_%d' % (i + 1), x0, x1, z0, z1)]
    # a raised frame line on the face of each door
    q.append(tk.box('door_inset_%d' % (i + 1), x0 + 0.03, fy - 0.014, z0 + 0.03, x1 - 0.03, fy - 0.008, z1 - 0.03, pale, c, bevel=0.004, segs=2))
    kx = x1 - 0.05 if i == 0 else x0 + 0.05
    q += C.knob('pull', kx, fy - 0.014, H * 0.5, brass, c, r=0.012)
    K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(x0 if i == 0 else x1, fy, z0), angle=105)
# behind the doors: the floor of the cupboard and one shelf
C.board('cupboard_shelf', gl - 0.005, gr, -D / 2 + 0.03, D / 2 - 0.03, B + 0.03 + ht * 0.52, teak, c)
C.bay('cupboard_floor', gl, gr - 0.005, -D / 2 + 0.03, D / 2 - 0.035, B + 0.03, B + 0.03 + ht * 0.52 - 0.02)
C.bay('cupboard_shelf', gl, gr - 0.005, -D / 2 + 0.03, D / 2 - 0.035, B + 0.03 + ht * 0.52, H - 0.04)

# right: three drawers
dx0, dx1 = 0.015 + 0.01, W / 2 - 0.035
n = 3
dh = (H - 0.035 - B - 0.03 - 0.016) / n
for k in range(n):
    z0 = B + 0.03 + 0.008 + dh * k + 0.004
    z1 = B + 0.03 + 0.008 + dh * (k + 1) - 0.004
    C.drawer('drawer_%d' % (k + 1), dx0, dx1, z0, z1, fy + 0.012, D - 0.07, pale, teak_d, c, t=0.022, pull=brass, pull_kind='knob', bev=0.01)

# four splayed tapered legs, turned at the top
for x, y, sx in ((-W / 2 + 0.07, -D / 2 + 0.06, -1), (W / 2 - 0.07, -D / 2 + 0.06, 1), (-W / 2 + 0.07, D / 2 - 0.06, -1), (W / 2 - 0.07, D / 2 - 0.06, 1)):
    leg = tk.cyl('leg', x, y, 0, LEG, 0.011, 0.02, teak_d, c, segs=18)
    tk.rot(leg, rx=(-6 if y < 0 else 6), ry=(6 * sx), pivot=(x, y, LEG))

K.finish()
