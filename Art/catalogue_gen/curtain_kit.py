"""Real curtains for the catalogue: wide cloth gathered onto a rod and left to hang by Blender's cloth solver (the same
way the house's own window curtains were made), with the rod, its rings, finials and wall brackets.

    import curtain_kit; curtain_kit.make('curtains_cloth_open', rod=2.2, drop=2.3, closed=False)
"""
import os, sys, math
import cat_kit as K


def make(item_id, rod, drop, closed):
    tk = K.start(item_id)
    import soft, cloth
    M = tk.mat
    c = tk.col('item')
    fab = M('fabric_curtain_lilac', '#D7C6F0', rough=1.0, paint=0.05, scale=5)
    brass = M('metal_curtain_brass', '#D8A95B', rough=0.3, paint=0.03, scale=10)

    RY, RZ = 0.0, drop + 0.06                  # the rod: the cloth hangs straight under it; the wall is 9 cm behind
    half = rod / 2
    if closed:
        spans = [(-half + 0.04, -0.01), (0.01, half - 0.04)]
        cloth_width = (half - 0.05) * 1.7
    else:
        gathered = rod * 0.2                   # each drawn-back curtain bunches into a fifth of the rod
        spans = [(-half + 0.04, -half + 0.04 + gathered), (half - 0.04 - gathered, half - 0.04)]
        cloth_width = (half - 0.05) * 1.25
    panels = []
    for k, (x0, x1) in enumerate(spans):
        rings = 9 if closed else 8
        panels.append(soft.gathered_curtain('Curtain_%d' % k, (x0, RY, RZ - 0.045), (x1, RY, RZ - 0.045), drop - 0.02, c, fab,
                                            fullness=cloth_width / (x1 - x0), rings=rings, cell=0.05))
    cloth.simulate(panels, frames=110, bending=0.6, mass=0.22, stiffness=6.0, self_collide=True)
    ring_points = []
    for ob in panels:
        ring_points += [tuple(p) for p in ob['ring_points']]
        cloth.finish(ob, 0.006)

    tk.rod('Rod', (-half - 0.06, RY, RZ), (half + 0.06, RY, RZ), 0.014, brass, c, segs=14)
    for sx in (-1, 1):
        tk.blob('Finial', (sx * (half + 0.085), RY, RZ), (0.034, 0.034, 0.034), brass, c, segs=16, rings=10)
        tk.blob('FinialNeck', (sx * (half + 0.055), RY, RZ), (0.012, 0.02, 0.02), brass, c, segs=12, rings=8)
    # a ring on the rod above every point the cloth hangs from, with its little clip
    for (x, y, z) in ring_points:
        tk.lathe('Ring', [(0.02, 0.0), (0.026, 0.0), (0.026, 0.007), (0.02, 0.007)], (x, RY - 0.0035, RZ), brass, c,
                 segs=16, axis='y', resample=0, closed=True)
        tk.rod('Clip', (x, RY, RZ - 0.024), (x, RY, RZ - 0.05), 0.003, brass, c, segs=6)
    # brackets to the wall: one near each end, one in the middle on long rods
    xs = [-half + 0.02, half - 0.02] + ([0.0] if rod > 2.5 and not closed else [])
    for x in xs:
        tk.rod('BracketArm', (x, RY, RZ), (x, RY + 0.09, RZ), 0.009, brass, c, segs=10)
        tk.lathe('BracketRose', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.004), (0.03, 0.008), (0.0, 0.008)], (x, RY + 0.082, RZ), brass, c,
                 segs=20, axis='y', resample=0)
    K.finish()
