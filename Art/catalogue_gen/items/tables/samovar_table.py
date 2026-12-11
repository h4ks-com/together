import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('samovar_table')
M = tk.mat
c = tk.col('item')

# A small round Russian tea table: a birch top on three curved cabriole legs with a turned centre column, covered
# by a white crocheted lace cloth that hangs in deep scallops with an open pattern round its edge.
wood = M('wood_birch_karelian', '#B9864E', rough=0.45, paint=0.07, scale=4)
wood_dk = M('wood_birch_dark', '#8E6236', rough=0.45, paint=0.07, scale=4)
lace = M('fabric_lace_white', '#F7F3EA', rough=0.9, paint=0.03, scale=12)

R, H = 0.34, 0.72
parts = []
parts.append(tk.lathe('top', [(0.0, H - 0.03), (R, H - 0.03), (R + 0.006, H - 0.018), (R, H), (0.0, H)], (0, 0, 0), wood, c, segs=48, resample=0))
parts.append(tk.lathe('column', [(0.0, 0.12), (0.05, 0.12), (0.045, 0.16), (0.03, 0.2), (0.025, 0.35), (0.035, 0.45), (0.03, 0.52), (0.04, 0.6), (0.05, H - 0.03), (0.0, H - 0.03)], (0, 0, 0), wood_dk, c, segs=24, resample=4))
for k in range(3):
    a = 2 * math.pi * k / 3 - math.pi / 2
    ca, sa = math.cos(a), math.sin(a)
    path = [(ca * 0.03, sa * 0.03, 0.2), (ca * 0.12, sa * 0.12, 0.17), (ca * 0.2, sa * 0.2, 0.09), (ca * 0.25, sa * 0.25, 0.03), (ca * 0.27, sa * 0.27, 0.0)]
    parts.append(tk.tube_path('leg', tk.densify(path, 3), [0.022] * 2 + [0.02] * 3 + [0.017] * 4 + [0.015] * 4, wood, c, segs=10))
    parts.append(tk.blob('foot', (ca * 0.275, sa * 0.275, 0.01), (0.022, 0.022, 0.012), wood_dk, c, segs=10, rings=6))

# the lace cloth: lying flat on the top, then hanging over the edge in scallops
parts.append(tk.lathe('cloth_top', [(0.0, H + 0.002), (R + 0.01, H + 0.002), (R + 0.012, H - 0.004), (R + 0.004, H - 0.004), (0.0, H - 0.002)], (0, 0, 0), lace, c, segs=64, resample=0))
N = 18
for k in range(N):
    a0 = 2 * math.pi * k / N
    a1 = 2 * math.pi * (k + 1) / N
    # each scallop: a drape panel from the edge down to a curved hem
    pts = []
    for i in range(7):
        t = i / 6
        a = a0 + (a1 - a0) * t
        drop = 0.13 + 0.05 * math.sin(math.pi * t)
        pts.append((math.cos(a) * (R + 0.016), math.sin(a) * (R + 0.016), H - drop))
    edge = [(math.cos(a0 + (a1 - a0) * i / 6) * (R + 0.012), math.sin(a0 + (a1 - a0) * i / 6) * (R + 0.012), H - 0.004) for i in range(7)]
    import bmesh, bpy
    bm = bmesh.new()
    top = [bm.verts.new(p) for p in edge]
    bot = [bm.verts.new(p) for p in pts]
    for i in range(6):
        bm.faces.new((top[i], top[i + 1], bot[i + 1], bot[i]))
    me = bpy.data.meshes.new('drape')
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new('drape', me)
    c.objects.link(ob)
    me.materials.append(lace)
    ob.modifiers.new('thick', 'SOLIDIFY').thickness = 0.002
    parts.append(ob)
    # the crocheted hem: a picot edge of little loops, and an open-work ring of rosettes above it
    for i in range(6):
        p, q2 = pts[i], pts[i + 1]
        mid = ((p[0] + q2[0]) / 2 * 1.02, (p[1] + q2[1]) / 2 * 1.02, (p[2] + q2[2]) / 2 - 0.008)
        parts.append(tk.tube_path('picot', [p, mid, q2], 0.0022, lace, c, segs=4))
    am = (a0 + a1) / 2
    parts.append(tk.arc('rosette', (math.cos(am) * (R + 0.019), math.sin(am) * (R + 0.019), H - 0.08), 0.016, 0, 360, 0.0022, lace, c, plane='xy', steps=10, segs=4))

K.inside('top', (-R * 0.7, -R * 0.7, H + 0.003), (R * 0.7, R * 0.7, H + 0.7))
tk.join(parts, 'samovar_table')
K.finish()
