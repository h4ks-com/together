"""Bedroom, bathroom and kitchen fabric: swaps the placeholder bedding, curtains, towels and robe for the ones draped
by job_soft_rest.py, and adds rings where the curtains hang. Re-runnable."""
import bpy, os, re, tk

HERE = os.path.dirname(os.path.abspath(__file__))
M = tk.mat
tk.clear('Slice_Rest_Soft')
c = tk.col('Slice_Rest_Soft', tk.col('Furniture'))
OLD = ('Bedroom_Curtain_E1', 'Bedroom_Curtain_E2', 'BedNook_Sheer_L', 'BedNook_Sheer_R', 'Kitchen_Curtain_W1', 'Kitchen_Curtain_W2',
       'Kitchen_Curtain_S1', 'Kitchen_Curtain_S2', 'ShowerCurtain', 'Towel_1', 'Towel_2', 'Bathrobe', 'Bed_Duvet', 'Bed_Pillow_1',
       'Bed_Pillow_2', 'Bed_Cushion_Heart', 'Bed_Cushion_Round', 'Hoodie', 'Cardigan')
for n in OLD:
    o = bpy.data.objects.get(n)
    if o:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

loaded, seen = [], set()
for name in ('soft_rest_a.blend', 'soft_rest.blend'):      # the newer partial run wins over the full one
    lib = os.path.join(HERE, 'out', name)
    if not os.path.exists(lib):
        continue
    with bpy.data.libraries.load(lib, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n not in seen]
    for o in dst.objects:
        if o is not None:
            seen.add(re.sub(r'\.\d{3}$', '', o.name))
            loaded.append(o)
count = 0
for o in loaded:
    if o is None:
        continue
    c.objects.link(o)
    for slot in o.material_slots:
        base = re.sub(r'\.\d{3}$', '', slot.material.name)
        keep = bpy.data.materials.get(base)
        if keep and keep != slot.material:
            dup = slot.material
            slot.material = keep
            if dup.users == 0:
                bpy.data.materials.remove(dup)
    count += 1

brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
rings = []
for o in list(c.objects):
    pts = o.get('ring_points')
    if not pts:
        continue
    along_x = abs(pts[0][0] - pts[-1][0]) > abs(pts[0][1] - pts[-1][1])
    for p in pts:
        rings.append(tk.arc('ring', (p[0], p[1], p[2] + 0.013), 0.016, 0, 360, 0.0022, steel if o.name == 'ShowerCurtain' else brass, c,
                            plane='yz' if along_x else 'xz', steps=18, segs=6))
if rings:
    tk.join(rings, 'Curtain_Rings_Rest')
print('rest soft goods:', count)
