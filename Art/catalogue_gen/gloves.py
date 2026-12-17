"""Gloves to wear:  KIT_NOSCALE=1 blender -b --factory-startup -P gloves.py -- gloves_comet

A pair lying as they were taken off: side by side, palms down, thumbs inwards. Each hand is grown as one skin (fingers as chains
of balls, melted together), then dressed on that same skin: caps, piping, ribs, a star with its tail, a strap, a deep cuff."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K, flykit as F, bpy, bmesh
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
V = Vector; tk = K.start('gloves_comet'); c = tk.col('item'); M = tk.mat
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(min(1, max(0, (x - a) / (b - a))))
CANVAS = M('fabric_comet_canvas', '#6C5BB8', rough=.85, paint=.06, scale=9); PANEL = M('leather_comet_panel', '#F6E7D4', rough=.55, paint=.04, scale=9); PIPE = M('fabric_comet_piping', '#F2A23C', rough=.8, paint=.03)
LINING = M('fabric_comet_lining', '#F7C6D2', rough=.9, paint=.05); THREAD = M('fabric_comet_thread', '#FFDE8F', rough=.8, paint=.02); METAL = M('metal_shoe_eyelet', '#D9B777', rough=.3, paint=.02)
TAIL = [M('fabric_comet_rose', '#F08A9B', rough=.8, paint=.04), M('fabric_comet_gold', '#FFC94D', rough=.6, paint=.04), M('fabric_comet_sky', '#8CCFE4', rough=.8, paint=.04)]

# base (x, y), lengths of the three bones, splay, how curled (degrees at each joint), radii from knuckle to tip
FING = {'index': ((.0300, -.052), (.043, .026, .021), -5, (10, 16, 10), (.0112, .0088)), 'middle': ((.0098, -.058), (.047, .029, .022), -1, (8, 14, 10), (.0116, .0090)),
        'ring': ((-.0108, -.054), (.043, .027, .021), 4, (13, 20, 12), (.0110, .0086)), 'little': ((-.0300, -.044), (.034, .020, .018), 11, (18, 24, 14), (.0098, .0076))}
Z0 = .0235


def chain(name, curl):
    (x, y), L, sp, bend, (r0, r1) = FING[name]; p = V((x, y, Z0 + .003 - abs(x) * .06)); a = 0; pts = [p.copy()]; d0 = math.radians(sp)
    for l, b in zip(L, bend):
        n = 10; per = b * curl / n
        for q in range(n): a += per; r = math.radians(a); p = p + V((-math.sin(d0) * math.cos(r), -math.cos(d0) * math.cos(r), -math.sin(r))) * (l / n); pts.append(p.copy())
    return pts, r0, r1


def thumb(curl):
    p = V((.030, .012, Z0 - .004)); pts = [p.copy()]; a, up = 52, -4
    for l, b in ((.030, 7), (.032, 13), (.025, 12)):
        for q in range(10): a -= b * curl / 10; p = p + V((math.sin(math.radians(a)), -math.cos(math.radians(a)), math.sin(math.radians(up)))) * (l / 10); pts.append(p.copy())
    return pts, .0142, .0098


def glove(side, curl, seed):
    """side 1: a right hand palm down with its thumb towards +x. Fingers towards -y, the back of the hand up."""
    lines = {n: chain(n, curl) for n in FING}; lines['thumb'] = thumb(curl); bm = bmesh.new()
    def ball(p, r, sq=1.0): bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1, matrix=Matrix.Translation(p) @ Matrix.Diagonal((r, r, r * sq, 1)))
    def run(A, B, ra, rb, n, sq=1.0):
        for q in range(n + 1): f = q / n; ball(A.lerp(B, f), ra + (rb - ra) * f, sq)
    for n, (pts, r0, r1) in lines.items():
        for i, p in enumerate(pts):
            f = i / (len(pts) - 1); bump = .0007 * (math.exp(-((f - .46) / .05) ** 2) + math.exp(-((f - .76) / .04) ** 2)); ball(p, r0 + (r1 - r0) * f + bump)
    wrist = [V((x, .062, Z0 - .001)) for x in (.0185, .006, -.006, -.0185)]
    for (n, w) in zip(FING, wrist):      # the palm: four bones' worth of padding and the heel of the hand
        b = lines[n][0][0]; run(w, b, .0165, .0128, 16, 1.0)
        if n != 'little': k = list(FING); nx = lines[k[k.index(n) + 1]][0][0]; run((w + wrist[k.index(n) + 1]) / 2, (b + nx) / 2 + V((0, .006, 0)), .0160, .0118, 16, 1.0)
    run(V((.016, .046, Z0 - .004)), lines['thumb'][0][0], .0165, .0150, 12); run(V((.024, -.030, Z0 - .003)), lines['thumb'][0][12], .0090, .0095, 10)
    run(V((-.022, .045, Z0 - .004)), V((-.027, -.01, Z0 - .004)), .0155, .0140, 12)
    for x in (-.019, -.0065, .0065, .019): run(V((x, .062, Z0)), V((x * .98, .088, Z0)), .0168, .0165, 8)
    me = bpy.data.meshes.new('hand'); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('hand', me); c.objects.link(ob)
    m = ob.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .00135; s = ob.modifiers.new('s', 'SMOOTH'); s.factor = .5; s.iterations = 9
    dg = bpy.context.evaluated_depsgraph_get(); dg.update(); me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg)); bpy.data.objects.remove(ob)
    # cloth, not skin: soft folds where fingers bend and across the wrist; then cut off where the cuff begins
    bm = bmesh.new(); bm.from_mesh(me2); bm.normal_update()
    for v in bm.verts:
        p = v.co; w = .0007 * math.sin(p.y * 520 + p.x * 130 + seed) * sm(.030, .058, p.y) + .0004 * math.sin(p.y * 900 + p.x * 260 + seed * 2) * (1 - sm(-.09, -.06, p.y)); v.co = p + v.normal * w
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, .078, 0), plane_no=(0, 1, 0), clear_outer=True)
    # the fingertip caps are cream: cut clean round each finger, so their edge is a line
    cuts = []
    for n, (pts, r0, r1) in lines.items():
        i = int(len(pts) * (.80 if n != 'thumb' else .74)); cuts.append((pts[i], (pts[i + 1] - pts[i - 1]).normalized(), pts[-1], r0))
    for o, d, tip, r in cuts:
        g = [f for f in bm.faces if (f.calc_center_median() - o).length < .022 and abs((f.calc_center_median() - o).dot(d)) < .004]; e = {x for f in g for x in f.edges}; vv = {x for f in g for x in f.verts}
        bmesh.ops.bisect_plane(bm, geom=list(g) + list(e) + list(vv), plane_co=o, plane_no=d)
    bm.normal_update(); BV = BVHTree.FromBMesh(bm)
    for f in bm.faces:
        p = f.calc_center_median(); f.smooth = True; f.material_index = 1 if any((p - o).dot(d) > 0 and (p - tip).length < (tip - o).length + .0105 for o, d, tip, r in cuts) else 0
    obs = [F.mesh('skin', bm, [CANVAS, PANEL], c, angle=60)]
    def on(p, off=0.0):                                     # the skin under a spot seen from above
        h = BV.ray_cast(V((p[0], p[1], .2)), V((0, 0, -1))); return (h[0] + h[1] * off, h[1]) if h[0] else (V((p[0], p[1], Z0)), V((0, 0, 1)))
    def round_(o, d, r, off, k=40):                             # the skin all round a line
        u = d.cross(V((0, 0, 1))).normalized(); w = u.cross(d).normalized(); out = []
        for q in range(k):
            t = 2 * math.pi * q / k; n = u * math.cos(t) + w * math.sin(t); h = BV.ray_cast(o + n * (r * 2.1), -n, r * 2.1); out.append((h[0] if h[0] else o + n * r) + n * off)
        return out
    for o, d, tip, r in cuts: obs.append(tk.tube_path('pipe', round_(o, d, r, .0002), .00115, PIPE, c, segs=8, closed=True)); obs.append(tk.tube_path('pipe2', round_(o - d * .0042, d, r, .0001), .00045, THREAD, c, segs=6, closed=True))
    # three ribs on the back, from between the knuckles towards the wrist
    for x0, y0, x1, y1 in ((.0198, -.040, .0150, .030), (-.0004, -.046, .0005, .034), (-.0205, -.038, -.0140, .030)):
        if abs(x0) < .01: continue
        pts = [on((x0 + (x1 - x0) * q / 22, y0 + (y1 - y0) * q / 22), .0003)[0] for q in range(23)]; obs.append(tk.tube_path('rib', [tuple(p) for p in pts], .0013, CANVAS, c, segs=8))
        for e in (-.0026, .0026):
            for q in range(0, 22, 2): a, b = on((x0 + (x1 - x0) * q / 22 + e, y0 + (y1 - y0) * q / 22), .0003)[0], on((x0 + (x1 - x0) * (q + 1.1) / 22 + e, y0 + (y1 - y0) * (q + 1.1) / 22), .0003)[0]; obs.append(tk.tube_path('st', [tuple(a), tuple((a + b) / 2 + V((0, 0, .0003))), tuple(b)], .00042, THREAD, c, segs=5))
    # the star, and its tail streaming back to the cuff
    def patch(name, edge, mat, lift, deep=.0016):
        mx = sum(p[0] for p in edge) / len(edge); my = sum(p[1] for p in edge) / len(edge); rows = []
        for g, o in ((1, lift - deep), (1, lift), (.93, lift + .0007), (.6, lift + .0011), (.25, lift + .0012), (.02, lift + .0012)): rows.append([on((mx + (x - mx) * g, my + (y - my) * g), o)[0] for x, y in edge])
        obs.append(F.sheet(name, rows, mat, c, loop=True, flip=False, angle=45)); b = bmesh.new(); b.from_mesh(obs[-1].data)
        if sum(f.normal.z * f.calc_area() for f in b.faces) < 0: bmesh.ops.reverse_faces(b, faces=b.faces[:])
        b.to_mesh(obs[-1].data); b.free()
    sx, sy = .001, -.017
    for j, (dx, l) in enumerate(((.0062, .046), (0, .054), (-.0062, .046))):
        e = []
        for q in range(17): f = q / 16; e.append((sx + dx * (1 - .15 * f) + .004 * f * f + .0029 * (1 - f) ** .7 + .0002, sy + .004 + l * f))
        for q in range(16, -1, -1): f = q / 16; e.append((sx + dx * (1 - .15 * f) + .004 * f * f - .0029 * (1 - f) ** .7 - .0002, sy + .004 + l * f))
        up = [on((x, y), .0011)[0] for x, y in e]; mid = [(e[q][0] + e[33 - q][0]) / 2 for q in range(17)]
        rows = [[on((e[q][0], e[q][1]), .0001)[0] for q in range(17)], [on((e[q][0] * .9 + mid[q] * .1, e[q][1]), .0015)[0] for q in range(17)], [on((mid[q], e[q][1]), .0019)[0] for q in range(17)], [on((e[33 - q][0] * .9 + mid[q] * .1, e[33 - q][1]), .0015)[0] for q in range(17)], [on((e[33 - q][0], e[33 - q][1]), .0001)[0] for q in range(17)]]
        obs.append(F.sheet('tail', rows, TAIL[j], c, flip=True, angle=50)); b = bmesh.new(); b.from_mesh(obs[-1].data)
        if sum(f.normal.z * f.calc_area() for f in b.faces) < 0: bmesh.ops.reverse_faces(b, faces=b.faces[:])
        b.to_mesh(obs[-1].data); b.free()
    star = []
    for i in range(10):
        for q in range(4):
            t0, t1 = -math.pi / 2 + i * math.pi / 5, -math.pi / 2 + (i + 1) * math.pi / 5; r0, r1 = (.0158, .0082) if i % 2 == 0 else (.0082, .0158); f = q / 4
            star.append((sx + math.cos(t0) * r0 * (1 - f) + math.cos(t1) * r1 * f, sy + math.sin(t0) * r0 * (1 - f) + math.sin(t1) * r1 * f))
    patch('star', star, TAIL[1], .0030)
    # the cuff: a deep soft gauntlet of cream leather, flared, rolled over at its edge, pink inside and open
    N = 88
    def ring(y, a, b, zc, off=0.0, wav=0.0):
        out = []
        for j in range(N):
            t = 2 * math.pi * j / N; k = 1 + wav * (math.sin(3 * t + seed) * .6 + math.sin(5 * t + seed * 2) * .4); ct, st = math.cos(t), math.sin(t)
            x = math.copysign(abs(ct) ** .86, ct) * (a + off) * k; z = zc + math.copysign(abs(st) ** .92, st) * (b + off) * k; out.append(V((x, y + .004 * wav * 10 * math.sin(2 * t + seed), max(z, .0012 + max(0, off) * .0))))
        return out
    prof = [(.060, .0362, .0180, Z0, 0, 0), (.0605, .0382, .0200, Z0, 0, 0), (.066, .0386, .0204, Z0, 0, 0), (.074, .0375, .0196, Z0, 0, .005), (.086, .0385, .0205, Z0, 0, .010), (.102, .0420, .0228, Z0 + .001, 0, .016), (.120, .0465, .0248, Z0 + .0025, 0, .022), (.134, .0500, .0262, Z0 + .004, 0, .026),
            (.1385, .0522, .0282, Z0 + .0045, 0, .026), (.1425, .0522, .0282, Z0 + .0045, 0, .026), (.1450, .0500, .0262, Z0 + .0045, 0, .026), (.1435, .0476, .0238, Z0 + .0045, 0, .026), (.134, .0476, .0238, Z0 + .004, 0, .026), (.118, .0440, .0226, Z0 + .0025, 0, .020), (.100, .0395, .0204, Z0 + .001, 0, .012), (.080, .0350, .0172, Z0, 0, .004), (.068, .0300, .0140, Z0, 0, 0), (.066, .0040, .0020, Z0, 0, 0)]
    rows = [ring(*p) for p in prof]; MATS = [PANEL, PIPE, LINING]; obs.append(F.sheet('cuff', rows, MATS, c, mat_of=lambda i, j: 1 if i in (7, 8, 9, 10) else 2 if i > 10 else 0, loop=True, flip=True, angle=55)); b = bmesh.new(); b.from_mesh(obs[-1].data)
    if sum(f.normal.dot(f.calc_center_median() - V((0, f.calc_center_median().y, Z0))) * f.calc_area() for f in b.faces if f.material_index == 0) < 0: bmesh.ops.reverse_faces(b, faces=b.faces[:])
    b.to_mesh(obs[-1].data); b.free()
    obs.append(tk.tube_path('join', [tuple(p) for p in ring(.0600, .0378, .0196, Z0)], .0014, PIPE, c, segs=8, closed=True))
    for y, a, b_, k in ((.0665, .0388, .0206, .0), (.130, .0492, .0259, .024)):        # two rows of stitching round it
        r = ring(y, a, b_, Z0 + (.0036 if y > .1 else 0), .0003, k)
        for q in range(0, N, 2): obs.append(tk.tube_path('st', [tuple(r[q]), tuple(r[(q + 1) % N])], .00045, THREAD, c, segs=5))
    # a strap over the back of the wrist with a round gold stud
    rows = []
    for q in range(25):
        f = q / 24; t = math.radians(12 + 156 * f); w = .0058 * (1 - .35 * sm(.86, 1, f)); p = V((math.cos(t) * .0392, .080, Z0 + math.sin(t) * .0212)); n = V((math.cos(t) * .6, 0, math.sin(t))).normalized()
        rows.append([p + V((0, dy, 0)) + n * o for dy, o in ((-w, .0000), (-w, .0016), (-w * .8, .0023), (w * .8, .0023), (w, .0016), (w, .0000))])
    obs.append(F.sheet('strap', rows, CANVAS, c, loop=True, flip=False, angle=50, caps='both')); b = bmesh.new(); b.from_mesh(obs[-1].data); bmesh.ops.recalc_face_normals(b, faces=b.faces[:]); b.to_mesh(obs[-1].data); b.free()
    t = math.radians(128); p = V((math.cos(t) * .0392, .080, Z0 + math.sin(t) * .0212)); n = V((math.cos(t) * .6, 0, math.sin(t))).normalized(); obs.append(tk.blob('stud', tuple(p + n * .0026), (.0040, .0040, .0022), METAL, c, segs=18, rings=10)); obs.append(tk.tube_path('studring', [tuple(q) for q in round_ring(p + n * .0024, n, .0043)], .0006, METAL, c, segs=6, closed=True))
    ob = tk.join(obs, 'glove')
    if side < 0:
        for v in ob.data.vertices: v.co.x = -v.co.x
        b = bmesh.new(); b.from_mesh(ob.data); bmesh.ops.reverse_faces(b, faces=b.faces[:]); b.to_mesh(ob.data); b.free()
    ob.data.update(); return ob


def round_ring(o, n, r, k=20):
    u = n.cross(V((0, 1, 0))).normalized(); w = n.cross(u); return [o + (u * math.cos(2 * math.pi * q / k) + w * math.sin(2 * math.pi * q / k)) * r for q in range(k)]


def lay(ob, m):
    for v in ob.data.vertices: v.co = m @ v.co
    ob.data.update()
def settle(ob):
    z = min(v.co.z for v in ob.data.vertices)
    for v in ob.data.vertices: v.co.z -= z


a = glove(1, 1.0, 1.3); lay(a, Matrix.Translation((-.086, .010, 0)) @ Matrix.Rotation(math.radians(-9), 4, 'Z')); settle(a)
b = glove(-1, 1.35, 4.1); lay(b, Matrix.Translation((.088, -.004, 0)) @ Matrix.Rotation(math.radians(15), 4, 'Z')); settle(b)
for o in (a, b): print('[glove]', o.name, len(o.data.polygons), [round(x, 3) for x in o.dimensions])
K.finish()
