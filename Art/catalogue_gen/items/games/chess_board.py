"""Giant chess board for the floor: 8 x 8 squares of 1.1 m (the game's ChessBoard.Square), each square its own inlaid
panel of maple or walnut with a hairline groove round it, set in a walnut frame with a rounded, sloping edge you can
walk up, and the files (a-h) and ranks (1-8) inlaid in brass along the frame. Low (5 cm) so it can be stepped on and
pieces pushed across it. The squares' top is the highest point: the game stands the pieces on it.
White's side (rank 1) at -y (the front, toward whoever builds it)."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy
import cat_kit as K
tk = K.start('chess_board')
M = tk.mat
c = tk.col('item')

light = M('wood_maple', '#E9D9BA', paint=0.07, scale=1.2, rough=0.55)
dark = M('wood_walnut', '#6E4630', paint=0.08, scale=1.2, rough=0.55)
frame_m = M('wood_walnut_dark', '#4E2F1F', paint=0.08, scale=1.5, rough=0.6)
groove = M('wood_shadow', '#2E1C13', paint=0.02, rough=0.9)
brass = M('metal_brass', '#D9B36A', rough=0.3)

S = 1.1                      # a square
H = 0.05                     # the squares' top
B = 0.24                     # the frame's width round the squares
half = 4 * S
# the base slab under everything (the grooves show it)
tk.box('base', -half, -half, 0.0, half, half, H - 0.004, groove, c)
# the squares: each a panel with softened edges, 3 mm apart
gap = 0.0035
for f in range(8):
    for r in range(8):
        x0, y0 = -half + f * S + gap, -half + r * S + gap
        m = dark if (f + r) % 2 == 0 else light      # a1 (bottom left from white's side) is dark
        tk.box('sq', x0, y0, H - 0.012, x0 + S - 2 * gap, y0 + S - 2 * gap, H, m, c, bevel=0.003, segs=2)
# the frame: four rails with a sloping, rounded outer edge, mitred at the corners
o = half + B
for k in range(4):
    # one side's profile swept along it: flat top at H - 0.004, then rounding down to the floor at the outside
    prof = [(half - 0.002, 0.0), (half - 0.002, H - 0.004), (half + B * 0.55, H - 0.004), (half + B * 0.8, H - 0.012),
            (half + B * 0.95, 0.022), (o, 0.006), (o, 0.0)]
    import bmesh
    from mathutils import Vector
    me = bpy.data.meshes.new('rail')
    bm = bmesh.new()
    rings = []
    for t in (-1, 1):
        ring = []
        for (d, z) in prof:
            # along the side, out to the mitre (the outer corner reaches further)
            along = t * d
            ring.append(bm.verts.new((along, -d, z)))
        rings.append(ring)
    for i in range(len(prof) - 1):
        bm.faces.new((rings[0][i], rings[0][i + 1], rings[1][i + 1], rings[1][i]))
    bm.faces.new((rings[0][-1], rings[0][0], rings[1][0], rings[1][-1]))
    bm.faces.new(list(rings[0]))
    bm.faces.new(list(reversed(rings[1])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('rail', me)
    c.objects.link(ob)
    me.materials.append(frame_m)
    tk.autosmooth(ob, 35)
    tk.rot(ob, rz=90 * k, pivot=(0, 0, 0))
# a brass stringing line between the squares and the frame
for k in range(4):
    st = tk.box('string', -half - 0.012, -half - 0.012, H - 0.006, half + 0.012, -half - 0.004, H - 0.0035, brass, c)
    tk.rot(st, rz=90 * k, pivot=(0, 0, 0))

# files and ranks inlaid in brass on the frame, both sides, upright for the player on that side
def letter(text, x, y, angle):
    cu = bpy.data.curves.new('t', 'FONT')
    cu.body = text
    cu.size = 0.13
    cu.extrude = 0.0006
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    ob = bpy.data.objects.new('t', cu)
    c.objects.link(ob)
    ob.location = (x, y, H - 0.0038)
    ob.rotation_euler = (0, 0, math.radians(angle))
    cu.materials.append(brass)
    return ob

mid = half + B * 0.3
for f in range(8):
    x = -half + (f + 0.5) * S
    letter('abcdefgh'[f], x, -mid, 0)
    letter('abcdefgh'[f], x, mid, 180)
for r in range(8):
    y = -half + (r + 0.5) * S
    letter(str(r + 1), -mid, y, 0)
    letter(str(r + 1), mid, y, 180)

K.finish()
