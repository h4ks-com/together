import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('poltrona_couro')
M = tk.mat
c = tk.col('item')

# A Brazilian modernist lounge chair in the 1950s Rio manner: a low, wide frame of solid jacarandá, heavy
# curved side members that run as one sweep from the back foot up and over into the arm, joined by round
# stretchers; a sling of thick tan saddle leather hung from the front and back rails by straps and buckles; two
# loose leather cushions (seat and back) on it, plump and creased.
wood = M('wood_jacaranda', '#4A2418', rough=0.35, paint=0.06, scale=4)
leather = M('fabric_leather_tan', '#9C5A2E', rough=0.5, paint=0.06, scale=5)
leather_dk = M('fabric_leather_strap', '#6E3A1C', rough=0.5, paint=0.05, scale=5)
buckle = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
stitch = M('fabric_stitch', '#E6D4B0', rough=0.6, paint=0.03)

Wd = 0.84
SX = Wd / 2 - 0.04
parts = []
# the side frames: one bent sweep each (back foot -> up the back -> over -> down to the arm -> front foot)
for s in (-1, 1):
    x = s * SX
    sweep = [(x, 0.36, 0.0), (x, 0.32, 0.2), (x, 0.36, 0.55), (x, 0.38, 0.72), (x, 0.3, 0.7), (x, 0.1, 0.56), (x, -0.25, 0.56), (x, -0.36, 0.5), (x, -0.36, 0.0)]
    parts.append(tk.tube_path('side', tk.densify(sweep, 4), 0.028, wood, c, segs=12))
    parts.append(W.bevbox('arm_pad', x - 0.04, -0.32, 0.56, x + 0.04, 0.05, 0.585, wood, bevel=0.012, segs=3))
for y, z in ((-0.36, 0.12), (0.33, 0.12)):
    parts.append(tk.rod('stretcher', (-SX, y, z), (SX, y, z), 0.02, wood, c, segs=10))
FR = (-0.34, 0.34)    # front rail (y, z)
BR = (0.33, 0.62)     # back rail
parts.append(tk.rod('front_rail', (-SX, FR[0], FR[1]), (SX, FR[0], FR[1]), 0.022, wood, c, segs=10))
parts.append(tk.rod('back_rail', (-SX, BR[0], BR[1]), (SX, BR[0], BR[1]), 0.022, wood, c, segs=10))
# the sling: a curved band of leather from front rail, sagging down to the seat, up to the back rail
sw = SX - 0.04
path = [(0, FR[0] - 0.01, FR[1] + 0.02), (0, -0.2, 0.28), (0, 0.05, 0.25), (0, 0.2, 0.36), (0, 0.3, 0.55), (0, BR[0] + 0.01, BR[1] + 0.02)]
path = tk.densify(path, 4)
import bmesh
bm = bmesh.new()
rows = []
for (x, y, z) in path:
    rows.append([bm.verts.new((u * sw, y, z)) for u in (-1, -0.5, 0, 0.5, 1)])
for a, b in zip(rows[:-1], rows[1:]):
    for j in range(4):
        bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
sling = W._ob('sling', bm, leather)
mo = sling.modifiers.new('solid', 'SOLIDIFY')
mo.thickness = 0.008
parts.append(sling)
# straps and buckles wrapping the rails
for (ry, rz) in (FR, BR):
    for u in (-0.6, 0.0, 0.6):
        parts.append(tk.arc('strap', (u * sw, ry, rz), 0.03, 0, 360, 0.004, leather_dk, c, plane='yz', steps=12, segs=4))
        parts.append(W.bevbox('buckle', u * sw - 0.02, ry - 0.036, rz - 0.012, u * sw + 0.02, ry - 0.03, rz + 0.012, buckle, bevel=0.002, segs=1))
# loose cushions
def cushion(name, centre, w, d, h, tilt):
    ob = tk.blob(name, centre, (w / 2, d / 2, h / 2), leather, c, segs=24, rings=12)
    ob.scale = (1, 1, 1)
    out = [ob]
    out.append(tk.arc(name + '_seam', centre, w / 2 * 0.93, 0, 360, 0.0025, stitch, c, plane='xy', steps=40, segs=4))
    for o in out:
        tk.rot(o, rx=tilt, pivot=centre)
    return out
parts += cushion('seat_cushion', (0, -0.08, 0.33), 0.68, 0.48, 0.12, -4)
parts += cushion('back_cushion', (0, 0.25, 0.53), 0.66, 0.42, 0.11, -70)
K.mark('seat', (0, -0.08, 0.4))
tk.join(parts, 'poltrona_couro')
K.finish()
