"""Hall slice, fabric: a long coat and a cardigan on wooden hangers, a scarf over a peg, a canvas tote.
All draped by the cloth solver. Re-runnable."""
import bpy, math, tk, cloth

M = tk.mat
V = tk.Vector
tk.clear('Slice_Hall_Cloth')
c = tk.col('Slice_Hall_Cloth', tk.col('Furniture'))
for n in ('Coat', 'Coat_Short', 'Bag', 'Scarf', 'CoatRail'):
    o = bpy.data.objects.get(n)
    if o:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

wood = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
coatm = M('fabric_coat', '#C98B7A', paint=0.06, scale=5)
coatl = M('fabric_coat_lining', '#F2DCC4', paint=0.04, scale=5)
cardi = M('fabric_mustard', '#E8B64C', paint=0.06, scale=5)
cardil = M('fabric_mustard_dark', '#C9963A', paint=0.05, scale=5)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
cream = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
canvas = M('fabric_canvas', '#EFE3CC', paint=0.05, scale=7)
strap = M('fabric_strap', '#D98A62', paint=0.05, scale=7)
button = M('button_horn', '#7A5646', rough=0.4, paint=0.03)

WALL = 6.08
PEG_Z = 1.74

# temporary colliders: the wall, and each hanger's shoulders
tmp = [cloth.collider(tk.box('tmp_wall', WALL - 0.3, 1.5, 0, WALL + 0.012, 4.2, 2.8, None, c))]


def hanger(name, y, cx, top):
    """Wooden hanger: a curved shoulder bar and a brass hook up to the peg."""
    q = []
    pts = []
    for i in range(13):
        t = i / 12 * 2 - 1
        pts.append(V((cx, y + t * 0.2, top + 0.01 - 0.075 * t * t)))
    for a, b in zip(pts[:-1], pts[1:]):
        q.append(tk.rod('bar', a, b, 0.013, wood, c, segs=10))
    for p in (pts[0], pts[-1]):
        q.append(tk.blob('end', p, (0.016, 0.02, 0.016), wood, c, segs=10, rings=8))
    hook = [V((cx, y, top + 0.01)), V((cx, y, top + 0.07)), V((cx - 0.012, y, top + 0.11)), V((cx - 0.03, y, top + 0.13)),
            V((cx - 0.05, y, top + 0.12)), V((cx - 0.058, y, top + 0.1))]
    for a, b in zip(hook[:-1], hook[1:]):
        q.append(tk.rod('hook', a, b, 0.004, brass, c, segs=8))
    return tk.join(q, name)


def garment(name, y, material, lining, length, width, depth, flare, collar, gap_deg, sleeve_len, bend=0.4, thickness=0.008):
    cx, top = WALL + 0.115, PEG_Z - 0.16
    hem = top - length
    N = 36
    rings = []
    for i in range(N):
        t = i / (N - 1)
        z = hem + length * t
        f = (1 - t) ** 1.3
        rings.append(((cx, y, z), depth * (0.75 + 0.9 * f * flare + 0.25 * (1 - t)), width * (1.0 + flare * f), 0.075 * t ** 7))
    pinned = [N - 1, N, N + 1]
    rings += [((cx, y, top + 0.022), depth * 0.6, width * 0.62, 0.03), ((cx, y, top + 0.04), depth * 0.5, width * 0.36, 0.0)]
    if collar:   # collar starts already turned outward so it settles onto the shoulders
        rings += [((cx, y, top + 0.052), depth * 0.72, width * 0.5, -0.01), ((cx, y, top + 0.03), depth * 1.0, width * 0.66, -0.02),
                  ((cx, y, top - 0.02), depth * 1.2, width * 0.8, -0.03)]
    body = cloth.tube(name, rings, c, n=56, gap=(0, gap_deg), pin_rings=pinned, material=material)
    parts = [body]
    for sy in (-1, 1):
        # sewn in just under the shoulder point, held out a little, then left to fall
        s = cloth.sleeve(name + '_Sleeve', (cx, y + sy * (width - 0.075), top - 0.085), (0, sy * 0.75, -0.7), sleeve_len + 0.05, 0.058, 0.05, c, material)
        parts.append(s)
    return parts, (cx, top)


coat, (ccx, ctop) = garment('Coat', 2.42, coatm, coatl, 1.02, 0.2, 0.085, 0.42, True, 11, 0.6)
card, (kcx, ktop) = garment('Cardigan', 2.95, cardi, cardil, 0.66, 0.19, 0.075, 0.3, False, 26, 0.56, thickness=0.011)
for (y, cx, top) in ((2.42, ccx, ctop), (2.95, kcx, ktop)):   # shoulders to drape over
    sh = tk.loft('tmp_shoulder', [((cx, y, top - 0.12), 0.05, 0.17), ((cx, y, top - 0.04), 0.045, 0.185), ((cx, y, top + 0.0), 0.03, 0.14)], None, c, n=20, p=2.2)
    tmp.append(cloth.collider(sh, 0.004))

# scarf: a long knitted strip dropped over a peg
peg = tk.rod('tmp_peg', (WALL, 2.02, PEG_Z), (WALL + 0.11, 2.02, PEG_Z + 0.03), 0.02, None, c, segs=12)
tmp.append(cloth.collider(peg, 0.004))
NU, NV = 12, 96
scarf = cloth.panel('Scarf', (WALL + 0.06, 2.02, PEG_Z + 0.045), (1, 0, 0), (0, 1, 0), 0.15, 1.5, NU, NV, c,
                    pin=lambda i, j: abs(j - 44) <= 1 and 3 <= i <= 9, material=sage,
                    stripe=lambda i, j: j in (3, 4, 7, 8, NV - 5, NV - 4, NV - 9, NV - 8), stripe_material=cream)

# tote: a canvas sack held by four points on its rim, straps pulled straight by its weight
ty, tz = 3.42, 1.34
tcx = WALL + 0.085
trings = [((tcx, ty, tz - 0.36), 0.004, 0.14, 0), ((tcx, ty, tz - 0.355), 0.05, 0.165, 0)]
for i in range(1, 17):
    trings.append(((tcx, ty, tz - 0.355 + 0.355 * i / 16), 0.055, 0.17, 0))
tote = cloth.tube('Bag', trings, c, n=44, pin_rings=(), material=canvas)
vg = tote.vertex_groups['pin']
rim_z = max(v.co.z for v in tote.data.vertices)
anchors = []
for v in tote.data.vertices:
    if abs(v.co.z - rim_z) < 1e-4 and abs(abs(v.co.y - ty) - 0.085) < 0.012:
        vg.add([v.index], 1.0, 'REPLACE')
        anchors.append(v.co.copy())

cloth.simulate(coat + card, frames=70, bending=0.5, mass=0.3)
cloth.simulate([scarf], frames=80, bending=0.12, mass=0.2, stiffness=3.0)
cloth.simulate([tote], frames=50, bending=1.2, mass=0.35, stiffness=6.0)
for o in coat:
    cloth.finish(o, 0.008, coatl)
for o in card:
    cloth.finish(o, 0.011, cardil)
cloth.finish(scarf, 0.009)
cloth.finish(tote, 0.006)

# sew the sleeves and body into one garment, then add buttons where the cloth actually ended up
coat_ob = tk.join(coat, 'Coat')
card_ob = tk.join(card, 'Cardigan')
btn = []
for i in range(4):
    p, n = cloth.nearest(coat_ob, (ccx + 0.12, 2.42 + 0.035, ctop - 0.3 - 0.17 * i))
    btn.append(tk.blob('button', p + n * 0.004, (0.006, 0.017, 0.017), button, c, segs=14, rings=6))
for i in range(3):
    p, n = cloth.nearest(card_ob, (kcx + 0.1, 2.95 + 0.07, ktop - 0.28 - 0.13 * i))
    btn.append(tk.blob('button', p + n * 0.004, (0.006, 0.014, 0.014), button, c, segs=14, rings=6))
tk.join(btn, 'Garment_Buttons')
hanger('Hanger_Coat', 2.42, ccx, ctop)
hanger('Hanger_Cardigan', 2.95, kcx, ktop)

# straps from the tote's rim up to its peg
q = []
peg_pt = V((WALL + 0.09, ty, PEG_Z + 0.02))
for a in anchors:
    q.append(tk.rod('strap', a, peg_pt + V((0, (a.y - ty) * 0.15, 0)), 0.006, strap, c, segs=6))
tk.join(q, 'Bag_Straps')

# the rail itself: a board with a rounded edge and five turned pegs
p = [tk.box('board', WALL, 1.9, PEG_Z - 0.065, WALL + 0.028, 3.55, PEG_Z + 0.065, wood, c, bevel=0.012, segs=3)]
for i in range(5):
    y = 2.02 + (0.24 if i else 0) + (0.48 * (i - 1) if i > 1 else 0)
    y = (2.02, 2.42, 2.95, 3.42, 3.2)[i]
    for (a, b, r) in (((WALL + 0.028, y, PEG_Z), (WALL + 0.05, y, PEG_Z + 0.006), 0.017), ((WALL + 0.05, y, PEG_Z + 0.006), (WALL + 0.1, y, PEG_Z + 0.028), 0.012)):
        p.append(tk.rod('peg', a, b, r, wood, c, segs=14))
    p.append(tk.blob('knob', (WALL + 0.108, y, PEG_Z + 0.032), (0.022, 0.022, 0.022), wood, c, segs=14, rings=10))
tk.join(p, 'CoatRail')

for o in tmp:
    me = o.data
    bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.meshes.remove(me)
print('hall cloth done', len(coat_ob.data.polygons), len(card_ob.data.polygons))
