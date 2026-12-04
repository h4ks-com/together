"""Case furniture built the way a joiner builds it: a carcass with eased edges, frame-and-panel doors, drawer fronts
with turned pulls, a moulded top, and turned feet. Pieces are modelled at the origin facing -y (the front is the plane
y = 0, the body runs back along +y), then set in place and turned to face the room."""
import math
import tk
from mathutils import Vector

KNOB = [(0.0, 0.0), (0.009, 0.0), (0.007, 0.008), (0.009, 0.016), (0.017, 0.022), (0.019, 0.03), (0.014, 0.038), (0.0, 0.041)]
FOOT = [(0.0, 0.0), (0.02, 0.0), (0.024, 0.01), (0.019, 0.028), (0.026, 0.07), (0.034, 0.1), (0.03, 0.112), (0.037, 0.125), (0.0, 0.125)]


def place(obs, x, y, z=0.0, rz=0.0):
    for ob in obs:
        if rz:
            tk.rot(ob, rz=rz, pivot=(0, 0, 0))
        for v in ob.data.vertices:
            v.co += Vector((x, y, z))
        ob.data.update()
    return obs


def knob(x, z, material, coll, s=1.0):
    return tk.lathe('knob', [(r * s, h * s) for (r, h) in KNOB], (x, 0, z), material, coll, segs=20, axis='y', resample=4) if False else _knob(x, z, material, coll, s)


def _knob(x, z, material, coll, s):
    k = tk.lathe('knob', [(r * s, h * s) for (r, h) in KNOB], (0, 0, 0), material, coll, segs=20)
    tk.rot(k, rx=90, pivot=(0, 0, 0))      # turn its axis to point out of the front (-y)
    for v in k.data.vertices:
        v.co += Vector((x, 0, z))
    k.data.update()
    return k


def door(x0, x1, z0, z1, frame, panel, pull, coll, hinge='L', stile=0.058, proud=0.022):
    """Frame-and-panel door standing proud of the carcass front."""
    out = []
    for (a, b, c0, c1) in ((x0, x1, z0, z0 + stile), (x0, x1, z1 - stile, z1), (x0, x0 + stile, z0, z1), (x1 - stile, x1, z0, z1)):
        out.append(tk.box('frame', a, -proud, c0, b, 0, c1, frame, coll, bevel=0.005, segs=3))
    out.append(tk.box('panel', x0 + stile - 0.004, -proud * 0.45, z0 + stile - 0.004, x1 - stile + 0.004, 0, z1 - stile + 0.004, panel, coll))
    out.append(tk.box('field', x0 + stile + 0.03, -proud * 0.7, z0 + stile + 0.03, x1 - stile - 0.03, -proud * 0.45, z1 - stile - 0.03, panel, coll, bevel=0.008, segs=3))
    kx = x1 - stile / 2 if hinge == 'L' else x0 + stile / 2
    out.append(_knob(kx, min(z1 - 0.2, (z0 + z1) / 2 + 0.25) if (z1 - z0) > 1.2 else (z0 + z1) / 2, pull, coll, 1.0))
    return out


def drawer(x0, x1, z0, z1, front, pull, coll, proud=0.02, pulls=2):
    out = [tk.box('drawer', x0, -proud, z0, x1, 0, z1, front, coll, bevel=0.006, segs=3),
           tk.box('bead', x0 + 0.025, -proud - 0.003, z0 + 0.025, x1 - 0.025, -proud, z1 - 0.025, front, coll, bevel=0.003, segs=2)]
    xs = [(x0 + x1) / 2] if pulls == 1 else [x0 + (x1 - x0) * 0.25, x0 + (x1 - x0) * 0.75]
    for kx in xs:
        k = _knob(kx, (z0 + z1) / 2, pull, coll, 0.9)
        for v in k.data.vertices:
            v.co.y -= proud + 0.003
        out.append(k)
    return out


def carcass(w, d, h, body, top_mat, coll, base=0.12, feet=None, top_over=0.025, plinth=None):
    """Body from z=base to z=h, a moulded top above it, and either turned feet or a recessed plinth below."""
    out = [tk.box('carcass', 0, 0, base, w, d, h, body, coll, bevel=0.014, segs=4)]
    out.append(tk.box('top', -top_over, -top_over, h, w + top_over, d, h + 0.022, top_mat, coll, bevel=0.01, segs=4))
    out.append(tk.box('top_mould', -top_over * 0.5, -top_over * 0.5, h - 0.014, w + top_over * 0.5, d, h, top_mat, coll, bevel=0.006, segs=2))
    if plinth:
        out.append(tk.box('plinth', 0.02, 0.03, 0, w - 0.02, d, base, plinth, coll, bevel=0.006, segs=2))
    elif feet:
        s = base / 0.125
        for (fx, fy) in ((0.06, 0.06), (w - 0.06, 0.06), (0.06, d - 0.06), (w - 0.06, d - 0.06)):
            out.append(tk.lathe('foot', [(r * min(1.0, s * 1.1), hh * s) for (r, hh) in FOOT], (fx, fy, 0), feet, coll, segs=18))
    return out
