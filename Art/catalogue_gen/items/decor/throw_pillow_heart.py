import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import bpy, bmesh
from mathutils import Vector
tk = K.start('throw_pillow_heart')
M = tk.mat
c = tk.col('item')

fab = M('fabric_pillow_rose', '#F5B7C5', rough=1.0, paint=0.05, scale=8)
seam = M('fabric_pillow_seam', '#E58FA5', rough=1.0, paint=0.03, scale=8)
tassel = M('fabric_pillow_cream', '#FBF4EA', rough=1.0, paint=0.02, scale=30)

# the heart outline, in the x-z plane (width along x, height along z)
S = 0.0125
pts = []
N = 48
for i in range(N):
    t = 2 * math.pi * i / N
    x = 16 * math.sin(t) ** 3
    z = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
    pts.append((x * S, z * S))
cx = 0.0
cz = sum(p[1] for p in pts) / N

# puffy pillow: several rings from front to back, each a heart shrunk toward the centre
layers = [(-0.045, 0.80), (-0.058, 0.97), (-0.060, 1.0), (-0.058, 1.0), (0.058, 1.0), (0.060, 1.0),
          (0.058, 0.97), (0.045, 0.80)]
me = bpy.data.meshes.new('heart_pillow')
bm = bmesh.new()
rings = []
for (y, k) in layers:
    ring = [bm.verts.new((cx + (x) * k, y, (cz + (z - cz) * k))) for (x, z) in pts]
    rings.append(ring)
for r0, r1 in zip(rings[:-1], rings[1:]):
    for i in range(N):
        bm.faces.new((r0[i], r0[(i + 1) % N], r1[(i + 1) % N], r1[i]))
bm.faces.new(list(reversed(rings[0])))
bm.faces.new(rings[-1])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
bm.to_mesh(me)
bm.free()
for f in me.polygons:
    f.use_smooth = True
ob = bpy.data.objects.new('heart_pillow', me)
c.objects.link(ob)
me.materials.append(fab)
tk.autosmooth(ob, 50)

# stitched seam around the edge, on both faces
seam_pts = [(cx + x * 1.0, -0.0585, cz + (z - cz) * 1.0) for (x, z) in pts]
tk.tube_path('seam_front', [(p[0], p[1], p[2]) for p in seam_pts], 0.0045, seam, c, segs=6, closed=True)
seam_back = [(cx + x * 1.0, 0.0585, cz + (z - cz) * 1.0) for (x, z) in pts]
tk.tube_path('seam_back', seam_back, 0.0045, seam, c, segs=6, closed=True)

# a little tassel at the top dip
tk.blob('tassel_ball', (0, 0, 0.0625 + 0.025), (0.016, 0.016, 0.016), tassel, c, segs=12, rings=8)

K.finish()
