"""Shared bed pieces. Beds lie along y: headboard at +y (back), footboard at -y (front, facing the viewer)."""
import tk
import _furn as F


def frame(c, w, L, wood, base=0.12, top=0.3, head_h=0.95, foot_h=0.45, rail=0.08, leg_r=0.03):
    """Wooden frame on four turned feet: side rails, a flat platform inside, headboard and footboard.
    w = width (x), L = length (y). Returns the top of the platform."""
    hw, hl = w / 2, L / 2
    for xs in (-1, 1):
        for ys in (-1, 1):
            F.leg('foot', xs * (hw - 0.05), ys * (hl - 0.05), base, wood, c, r=leg_r)
    # side rails
    F.slab('rail_left', -hw, -hl + 0.04, base, -hw + rail, hl - 0.04, top, wood, c, bev=0.012)
    F.slab('rail_right', hw - rail, -hl + 0.04, base, hw, hl - 0.04, top, wood, c, bev=0.012)
    # platform the mattress sits on
    F.slab('platform', -hw + rail, -hl + 0.05, top - 0.05, hw - rail, hl - 0.05, top, wood, c, bev=0.004)
    # headboard and footboard
    F.slab('headboard', -hw, hl - 0.05, base, hw, hl, head_h, wood, c, bev=0.02)
    F.slab('footboard', -hw, -hl, base, hw, -hl + 0.05, foot_h, wood, c, bev=0.02)
    return top


def mattress(c, w, y0, y1, z0, z1, mat, inset=0.03):
    """Soft puffy mattress block."""
    return tk.soft('mattress', -w / 2 + inset, y0, z0, w / 2 - inset, y1, z1, mat, c, r=0.05, puff=0.015)


def duvet(c, w, y0, y1, z0, z1, mat, puff=0.06):
    """Fluffy duvet that drapes over the mattress and past its sides."""
    return tk.soft('duvet', -w / 2, y0, z0, w / 2, y1, z1, mat, c, r=0.07, puff=puff, cuts=11)


def pillow(c, x0, x1, y0, y1, z0, z1, mat):
    """Soft pillow at the head end."""
    return tk.soft('pillow', x0, y0, z0, x1, y1, z1, mat, c, r=0.07, puff=0.05)
