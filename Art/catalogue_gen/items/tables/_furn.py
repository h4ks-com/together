"""Shared furniture pieces for the tables and beds scripts. Import after cat_kit (it sets up sys.path for tk)."""
import tk


def leg(name, x, y, h, mat, coll, r=0.03, z0=0.0):
    """Turned leg standing at (x, y): foot bead, neck, swelling, flat top at z0 + h."""
    prof = [(0.0, z0), (r * 1.3, z0), (r * 1.3, z0 + 0.012), (r * 0.8, z0 + 0.03), (r * 0.6, z0 + 0.05),
            (r * 0.62, z0 + h * 0.2), (r * 1.15, z0 + h * 0.4), (r * 0.8, z0 + h * 0.55),
            (r * 0.85, z0 + h * 0.7), (r * 0.6, z0 + h * 0.85), (r * 0.7, z0 + h * 0.95),
            (r * 0.7, z0 + h), (0.0, z0 + h)]
    return tk.lathe(name, prof, (x, y, 0), mat, coll, segs=20)


def slab(name, x0, y0, z0, x1, y1, z1, mat, coll, bev=0.012):
    """Bevelled box: every hard piece has rounded edges."""
    return tk.box(name, x0, y0, z0, x1, y1, z1, mat, coll, bevel=bev, segs=3)


def drawer(name, x0, z0, x1, z1, y, mat, coll, depth=0.02):
    """Drawer front on a face at y (the front faces -y): proud of it by `depth`."""
    return tk.box(name, x0, y - depth, z0, x1, y, z1, mat, coll, bevel=0.006, segs=2)


def knob(name, x, y, z, mat, coll, r=0.015):
    """Round knob (y is the front face it sits in front of)."""
    return tk.blob(name, (x, y - r * 0.6, z), (r, r, r), mat, coll, segs=12, rings=8)


def beam(name, a, b, r, mat, coll):
    """Round rod between two points (A-frame legs, stays, ladder rungs)."""
    return tk.rod(name, a, b, r, mat, coll, segs=10)
