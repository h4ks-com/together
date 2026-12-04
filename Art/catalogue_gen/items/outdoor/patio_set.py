import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
from mathutils import Vector
tk = K.start('patio_set')
M = tk.mat
c = tk.col('item')
iron = M('metal_iron_mint', '#BFE8D8', rough=0.4, paint=0.03)
cushion = M('fabric_cushion_cream', '#FFF2DC', rough=0.9, paint=0.05, scale=6)
top_m = M('paint_bistro_top', '#FFFFFF', rough=0.5, paint=0.03)
stripe = M('wood_bistro_pine', '#E0BE92', rough=0.7, paint=0.05, scale=5)


def chair(px, rz):
    """Bistro chair modelled facing -y, then turned and set down at (px, 0)."""
    parts = []
    for sx in (-0.19, 0.19):
        for sy in (-0.19, 0.19):
            parts.append(tk.rod('leg', (sx, sy, 0.0), (sx, sy, 0.42), 0.014, iron, c, segs=6))
        parts.append(tk.rod('post', (sx, 0.19, 0.42), (sx, 0.19, 0.88), 0.013, iron, c, segs=6))
    parts.append(tk.tube_path('rail', [(-0.19, 0.19, 0.86), (0, 0.21, 0.93), (0.19, 0.19, 0.86)], 0.013, iron, c, segs=6))
    parts.append(tk.rod('slat', (-0.19, 0.19, 0.64), (0.19, 0.19, 0.64), 0.011, iron, c, segs=6))
    parts.append(tk.soft('seat', -0.2, -0.2, 0.42, 0.2, 0.2, 0.48, cushion, c, r=0.04, puff=0.02))
    ob = tk.join(parts, 'chair_%d' % int(px * 100))
    tk.rot(ob, rz=rz, pivot=(0, 0, 0))
    for v in ob.data.vertices:
        v.co += Vector((px, 0, 0))
    ob.data.update()
    return ob


# round bistro table: turned pedestal, foot and top
table = [
    tk.lathe('table_foot', [(0.0, 0.0), (0.2, 0.0), (0.21, 0.02), (0.2, 0.035), (0.05, 0.06), (0.04, 0.3), (0.05, 0.6),
                            (0.04, 0.68), (0.0, 0.7)], (0, 0, 0), iron, c, segs=36),
    tk.lathe('table_top', [(0.0, 0.7), (0.34, 0.7), (0.355, 0.72), (0.35, 0.745), (0.33, 0.755), (0.0, 0.755)], (0, 0, 0), top_m, c, segs=48),
]
a = chair(-0.56, 90)
b = chair(0.56, -90)
K.finish()
