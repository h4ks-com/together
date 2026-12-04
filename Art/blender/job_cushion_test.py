import bpy, sys, os
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.append(HERE)
import tk, cloth, soft
c = tk.col('T')
cloth.collider(tk.box('floor', -2, -2, -0.1, 12, 2, 0.335, None, c))
for i, (p, sp) in enumerate(((1.3, 2), (1.6, 2), (1.3, 4), (1.6, 4), (2.0, 3), (1.0, 6))):
    ob, t, b = soft.cushion_shell('s%d' % i, i * 1.5, 0, 0.35, i * 1.5 + 0.7, 0.65, 0.45, c, None)
    soft.stuff([ob], frames=70, pressure=p, mass=0.4, bending=8.0, spring=sp)
    zs = [v.co.z for v in ob.data.vertices]; xs = [v.co.x for v in ob.data.vertices]
    print('[test] pressure %.1f spring %d -> thick %.3f wide %.3f bottom %.3f' % (p, sp, max(zs) - min(zs), max(xs) - min(xs), min(zs)), flush=True)
