import bpy, sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.append(HERE)
import folds
with bpy.data.libraries.load(os.path.join(HERE, 'out', 'rail_hoodie.blend')) as (src, dst):
    dst.objects = list(src.objects)
obs = [o for o in dst.objects if o]
for o in obs:
    bpy.context.scene.collection.objects.link(o)
n = folds.bake(obs)
for o in obs:
    ca = o.data.color_attributes['Col']
    vals = [d.color[0] for d in ca.data]
    print('[bake] %s: %d corners, min %.2f mean %.2f max %.2f' % (o.name, len(vals), min(vals), sum(vals) / len(vals), max(vals)), flush=True)
