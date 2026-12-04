"""Living room, soft goods: swaps the placeholder cushions, pillows, blanket and curtains for the ones stuffed, dropped
and hung by job_soft_living.py. Re-runnable."""
import bpy, os, re, runpy, tk

HERE = os.path.dirname(os.path.abspath(__file__))
M = tk.mat
tk.clear('Slice_Living_Soft')
tk.REAL_SOFT = True
runpy.run_path(os.path.join(HERE, 'b10_sofa.py'))          # rebuild the sofa as its frame only
c = tk.col('Slice_Living_Soft', tk.col('Furniture'))
for n in list(bpy.data.objects.keys()):
    if n.startswith('Pillow_') or n in ('Curtain_L', 'Curtain_R', 'Blanket'):
        o = bpy.data.objects[n]
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

with bpy.data.libraries.load(os.path.join(HERE, 'out', 'soft_living.blend'), link=False) as (src, dst):
    dst.objects = list(src.objects)
count = 0
for o in dst.objects:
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

# curtain rings on the rod, at the points each curtain is actually hung from
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
rings = []
for n in ('Curtain_L', 'Curtain_R'):
    o = bpy.data.objects.get(n)
    if not o:
        continue
    for p in o.get('ring_points', []):
        rings.append(tk.arc('ring', (p[0], p[1], p[2] + 0.014), 0.017, 0, 360, 0.0025, brass, c, plane='yz', steps=18, segs=6))
if rings:
    tk.join(rings, 'Curtain_Rings')
print('living soft goods:', count)
