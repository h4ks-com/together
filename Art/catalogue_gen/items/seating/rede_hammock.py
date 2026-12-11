import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
import bpy, bmesh
from mathutils import Vector
tk = K.start('rede_hammock')
M = tk.mat
c = tk.col('item')

# A Brazilian rede: a wide woven-cotton cloth in coloured stripes, hanging in a deep curve, its long sides finished
# with a crochet fringe (varanda) of scalloped loops and hanging threads; at each end the cloth is gathered into
# the punho, a fan of cords bound into a loop, which hangs from an iron hook on a wall plate.
STRIPES = [M('fabric_rede_red', '#C8372D', rough=1.0, paint=0.05, scale=10), M('fabric_rede_orange', '#E8892B', rough=1.0, paint=0.05, scale=10),
           M('fabric_rede_yellow', '#F1C232', rough=1.0, paint=0.05, scale=10), M('fabric_rede_green', '#3E8E4E', rough=1.0, paint=0.05, scale=10),
           M('fabric_rede_blue', '#2F6DB0', rough=1.0, paint=0.05, scale=10), M('fabric_rede_cream', '#F2E6CC', rough=1.0, paint=0.04, scale=10)]
cream = STRIPES[5]
cord = M('fabric_rede_cord', '#E9DCC0', rough=1.0, paint=0.04, scale=12)
iron = M('metal_iron_hook', '#2C2B2A', rough=0.6, paint=0.04, scale=5)
plate = M('metal_wall_plate', '#3A3836', rough=0.6, paint=0.04, scale=5)

HOOK = 1.7          # hooks' height
SPAN = 1.6          # half the distance between the hooks
L = 1.05            # half the cloth's length
SAG = 0.45          # its lowest point
WIDTH = 0.75        # half the cloth's width at its widest


def cloth_point(u, v):
    """u along the cloth (-1..1), v across (-1..1): a catenary-like sag along, a cupped curve across that opens out
    in the middle and gathers to nothing at the ends."""
    x = u * L
    spread = WIDTH * math.sin(math.acos(max(-1, min(1, u * 0.985)))) ** 0.8
    y = v * spread
    z = SAG + 0.38 * (math.cosh(u * 1.3) - 1) / (math.cosh(1.3) - 1) + 0.16 * (v * v) * (1 - u * u) ** 0.7
    return Vector((x, y, z))


# the cloth as stripes across its width (each a band of v), each its own mesh and colour
NU, NVB = 40, 4
bands = [cream, STRIPES[0], STRIPES[1], STRIPES[2], cream, STRIPES[3], STRIPES[4], cream, STRIPES[4], STRIPES[3], cream, STRIPES[2], STRIPES[1], STRIPES[0], cream]
parts = []
for b, mat in enumerate(bands):
    v0, v1 = -1 + 2 * b / len(bands), -1 + 2 * (b + 1) / len(bands)
    bm = bmesh.new()
    grid = []
    for i in range(NU + 1):
        u = -1 + 2 * i / NU
        row = []
        for j in range(NVB + 1):
            v = v0 + (v1 - v0) * j / NVB
            row.append(bm.verts.new(cloth_point(u, v)))
        grid.append(row)
    for i in range(NU):
        for j in range(NVB):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    me = bpy.data.meshes.new('band')
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('band', me)
    c.objects.link(ob)
    me.materials.append(mat)
    sol = ob.modifiers.new('thick', 'SOLIDIFY')
    sol.thickness = 0.006
    for p in me.polygons:
        p.use_smooth = True
    parts.append(ob)

# the varanda along each long side: scalloped loops and a hanging thread at each
for v in (-1, 1):
    pts = []
    for i in range(1, 36):
        u = -0.95 + 1.9 * i / 36
        pts.append(cloth_point(u, v))
    for k in range(len(pts) - 1):
        a, b = pts[k], pts[k + 1]
        mid = (a + b) / 2 + Vector((0, v * 0.035, -0.035))
        parts.append(tk.tube_path('scallop', [a, mid, b], 0.003, cord, c, segs=4))
        parts.append(tk.rod('fringe', tuple(mid), tuple(mid + Vector((0, v * 0.01, -0.07))), 0.0025, STRIPES[k % 5], c, segs=4))

# the punho at each end: cords fan from the cloth's gathered end to a bound loop, and the loop goes over a hook
for s in (-1, 1):
    end = cloth_point(s * 0.985, 0)
    knot = Vector((s * (SPAN - 0.1), 0, HOOK - 0.06))
    for k in range(13):
        v = -1 + 2 * k / 12
        a = cloth_point(s * 0.96, v)
        mid = a.lerp(knot, 0.5) + Vector((0, 0, -0.03))
        parts.append(tk.tube_path('punho', [a, mid, knot], 0.0035, cord, c, segs=5))
    parts.append(tk.lathe('binding', [(0.0, 0.0), (0.022, 0.0), (0.024, 0.04), (0.02, 0.06), (0.0, 0.06)], tuple(knot - Vector((s * 0.03, 0, 0))), cord, c, segs=14, axis='x', resample=0))
    # the loop over the hook
    hook_at = Vector((s * SPAN, 0, HOOK))
    parts.append(tk.arc('loop', (s * (SPAN - 0.06), 0, HOOK - 0.02), 0.045, 0, 360, 0.007, cord, c, plane='xz', steps=18, segs=6))
    # the wall plate and the iron hook standing out of it
    parts.append(W.bevbox('plate', s * SPAN + (0 if s > 0 else -0.012), -0.05, HOOK - 0.09, s * SPAN + (0.012 if s > 0 else 0), 0.05, HOOK + 0.09, plate, bevel=0.003, segs=1))
    for z in (HOOK - 0.06, HOOK + 0.06):
        parts.append(tk.lathe('screw', [(0.0, 0.0), (0.009, 0.0), (0.009, 0.003), (0.0, 0.005)], (s * SPAN - s * 0.0005, 0, z), iron, c, segs=10, axis='x', resample=0))
        if s > 0:
            tk.rot(parts[-1], rz=180, pivot=(s * SPAN, 0, z))
    parts.append(tk.tube_path('hook', [(s * SPAN, 0, HOOK + 0.02), (s * (SPAN - 0.06), 0, HOOK + 0.02), (s * (SPAN - 0.1), 0, HOOK - 0.0), (s * (SPAN - 0.1), 0, HOOK - 0.06),
                                         (s * (SPAN - 0.07), 0, HOOK - 0.08), (s * (SPAN - 0.04), 0, HOOK - 0.05)], 0.008, iron, c, segs=8))

# where someone lies: along the cloth's middle, and the line it swings about (between the hooks)
K.mark('lie_head', tuple(cloth_point(-0.55, 0) + Vector((0, 0, 0.02))))
K.mark('lie_foot', tuple(cloth_point(0.6, 0) + Vector((0, 0, 0.02))))
K.mark('swing', (0, 0, HOOK))

parts.append(W.floor_anchor('anchor', cord))
tk.join(parts, 'rede_hammock')
K.finish()
