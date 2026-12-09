"""Furniture that really opens: hollow cases, doors on hinges, drawers that are boxes, lids.

Import after cat_kit. Everything is modelled shut, standing in place, front facing -y; each moving piece is handed to
K.part (so the game can move it) and each space to K.inside (so things can be put there).

    import cat_kit as K, casework as C
    C.case('body', x0, x1, y0, y1, z0, z1, wood, c)                 # five boards, open at the front (y0)
    C.door('door_left', x0, x1, z0, z1, fy, paint, c, hinge='L', pull=brass)
    C.drawer('drawer_1', x0, x1, z0, z1, fy, depth, paint, wood, c, pull=brass)
    C.bay('shelf_1', x0, x1, y0, y1, z0, z1)                        # a space behind a door or in the open

Part names must begin door / drawer / lid / flap / tray / crisper: the game reads the word to say what Use does.
"""
import cat_kit as K
import tk


def case(name, x0, x1, y0, y1, z0, z1, mat, coll, t=0.018, back=None, top=True, bottom=True, bev=0.004, backt=0.008):
    """A hollow carcass: two sides, a back (y1), a bottom and a top, open at the front (y0). Returns its boards."""
    q = [tk.box(name + '_side_l', x0, y0, z0, x0 + t, y1, z1, mat, coll, bevel=bev, segs=2),
         tk.box(name + '_side_r', x1 - t, y0, z0, x1, y1, z1, mat, coll, bevel=bev, segs=2),
         tk.box(name + '_back', x0 + t, y1 - backt, z0, x1 - t, y1, z1, back or mat, coll, bevel=min(bev, backt / 3), segs=1)]
    if bottom:
        q.append(tk.box(name + '_bottom', x0 + t, y0, z0, x1 - t, y1 - backt, z0 + t, mat, coll, bevel=bev, segs=2))
    if top:
        q.append(tk.box(name + '_top', x0 + t, y0, z1 - t, x1 - t, y1 - backt, z1, mat, coll, bevel=bev, segs=2))
    return q


def board(name, x0, x1, y0, y1, z, mat, coll, t=0.016, bev=0.004):
    """A shelf: its top face is at z."""
    return tk.box(name, x0, y0, z - t, x1, y1, z, mat, coll, bevel=bev, segs=2)


def upright(name, x, y0, y1, z0, z1, mat, coll, t=0.016, bev=0.004):
    """A dividing board standing at x (its middle)."""
    return tk.box(name, x - t / 2, y0, z0, x + t / 2, y1, z1, mat, coll, bevel=bev, segs=2)


def bar_pull(name, x, y, z, mat, coll, length=0.12, out=0.028, r=0.006, upright_=False):
    """A bar on two posts, standing out from a face at y."""
    h = length / 2
    a, b = ((x, y - out, z - h), (x, y - out, z + h)) if upright_ else ((x - h, y - out, z), (x + h, y - out, z))
    q = [tk.rod(name, a, b, r, mat, coll, segs=8)]
    for p in (a, b):
        q.append(tk.rod(name + '_post', (p[0], y, p[2]), p, r * 0.7, mat, coll, segs=6))
    return q


def knob(name, x, y, z, mat, coll, r=0.014):
    """A turned knob on a stem, standing out from a face at y."""
    return [tk.rod(name + '_stem', (x, y, z), (x, y - r * 1.2, z), r * 0.4, mat, coll, segs=8),
            tk.blob(name, (x, y - r * 1.7, z), (r, r * 0.8, r), mat, coll, segs=14, rings=8)]


def door(name, x0, x1, z0, z1, fy, mat, coll, hinge='L', t=0.02, pull=None, pull_kind='knob', pull_z=None, inset=None,
         extra=None, angle=105, bev=0.006, frame=0.0, back=None):
    """A door whose outer face is at fy - t .. fy (fy = the front edge of the case). hinge 'L' or 'R': the edge it
    hangs on. inset = a second material for a sunk panel in a frame `frame` wide (a shaker door). extra = more
    objects that belong to the door (a mirror, mouldings). back = a different colour for its inner face."""
    q = [tk.box(name, x0, fy - t, z0, x1, fy, z1, mat, coll, bevel=bev, segs=2)]
    if frame > 0:
        f = frame
        q.append(tk.box(name + '_panel', x0 + f, fy - t - 0.004, z0 + f, x1 - f, fy - t + 0.004, z1 - f, inset or mat, coll, bevel=0.004, segs=2))
        for k, (a, b, c_, d) in enumerate(((x0, x0 + f, z0, z1), (x1 - f, x1, z0, z1), (x0 + f, x1 - f, z0, z0 + f), (x0 + f, x1 - f, z1 - f, z1))):
            q.append(tk.box('%s_frame_%d' % (name, k), a, fy - t - 0.01, c_, b, fy - t + 0.002, d, mat, coll, bevel=0.004, segs=2))
    if back is not None:
        q.append(tk.box(name + '_inner', x0 + 0.012, fy - 0.001, z0 + 0.012, x1 - 0.012, fy + 0.003, z1 - 0.012, back, coll))
    if pull is not None:
        face = fy - t - (0.01 if frame > 0 else 0.0)
        px = (x1 - max(0.035, frame / 2 if frame else 0.035)) if hinge == 'L' else (x0 + max(0.035, frame / 2 if frame else 0.035))
        pz = pull_z if pull_z is not None else (z0 + z1) / 2
        q += knob(name + '_pull', px, face, pz, pull, coll) if pull_kind == 'knob' else \
            bar_pull(name + '_pull', px, face, pz, pull, coll, length=min(0.16, (z1 - z0) * 0.4), upright_=True)
    if extra:
        q += [e for e in extra if e]
    hx = x0 if hinge == 'L' else x1
    K.part(name, q, kind='door', hinge=(hx, fy - t / 2, z0), angle=angle)
    return q


def drawer(name, x0, x1, z0, z1, fy, depth, mat, box_mat, coll, t=0.02, pull=None, pull_kind='bar', extra=None, out=0.72,
           gap=0.012, wall=0.01, bev=0.006, sides=None, inside=True):
    """A drawer: a front (fy - t .. fy) on an open-topped box `depth` deep that slides out by `out` of its depth. The
    box is `gap` narrower than the front each side and its walls are `sides` high (default: most of the front)."""
    q = [tk.box(name, x0, fy - t, z0, x1, fy, z1, mat, coll, bevel=bev, segs=2)]
    bx0, bx1 = x0 + gap, x1 - gap
    bz0 = z0 + 0.008
    bz1 = bz0 + (sides if sides is not None else max(0.03, (z1 - z0) * 0.78))
    by1 = fy + depth
    q.append(tk.box(name + '_floor', bx0, fy, bz0, bx1, by1, bz0 + wall, box_mat, coll))
    q.append(tk.box(name + '_wall_l', bx0, fy, bz0, bx0 + wall, by1, bz1, box_mat, coll, bevel=0.002, segs=1))
    q.append(tk.box(name + '_wall_r', bx1 - wall, fy, bz0, bx1, by1, bz1, box_mat, coll, bevel=0.002, segs=1))
    q.append(tk.box(name + '_wall_b', bx0 + wall, by1 - wall, bz0, bx1 - wall, by1, bz1, box_mat, coll, bevel=0.002, segs=1))
    if pull is not None:
        px, pz = (x0 + x1) / 2, (z0 + z1) / 2
        q += knob(name + '_pull', px, fy - t, pz, pull, coll) if pull_kind == 'knob' else \
            bar_pull(name + '_pull', px, fy - t, pz, pull, coll, length=min(0.16, (x1 - x0) * 0.4))
    if extra:
        q += [e for e in extra if e]
    K.part(name, q, kind='drawer', slide=(0, -depth * out, 0))
    if inside:
        K.inside(name, (bx0 + wall, fy + 0.005, bz0 + wall), (bx1 - wall, by1 - wall, z1 - 0.004), part=name)
    return q


def lid(name, obs, hinge_y, hinge_z, x=0.0, angle=95):
    """Objects that lift together about a level line along the back edge at (hinge_y, hinge_z)."""
    K.part(name, obs, kind='lid', hinge=(x, hinge_y, hinge_z), angle=angle)


def flap(name, obs, hinge_y, hinge_z, x=0.0, angle=88):
    """Objects that drop forward together about a level line along their bottom edge (an oven door)."""
    K.part(name, obs, kind='flap', hinge=(x, hinge_y, hinge_z), angle=angle)


def bay(name, x0, x1, y0, y1, z0, z1, part=None):
    """A space things go in (floor at z0)."""
    K.inside(name, (x0, y0, z0), (x1, y1, z1), part=part)
