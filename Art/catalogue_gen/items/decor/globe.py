import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('globe')
M = tk.mat
c = tk.col('item')
from mathutils import Vector

wood = M('wood_walnut_globe', '#8A5A3C', rough=0.55, paint=0.05, scale=6)
brass = M('metal_brass_globe', '#D8A95B', rough=0.3, paint=0.03, scale=10)
ocean = M('paint_globe_ocean', '#A9D6E5', rough=0.35, paint=0.03, scale=4)
land = M('paint_globe_land', '#B9DDA0', rough=0.6, paint=0.04, scale=6)

# turned walnut base with a stepped foot
tk.lathe('globe_base', [(0.0, 0.0), (0.085, 0.0), (0.09, 0.008), (0.08, 0.018), (0.05, 0.03),
                        (0.02, 0.04), (0.018, 0.045), (0.0, 0.045)],
         (0, 0, 0), wood, c, segs=40, resample=3)
# the column, a turned spindle
tk.lathe('globe_column', [(0.0, 0.04), (0.02, 0.045), (0.012, 0.09), (0.01, 0.15), (0.014, 0.2),
                          (0.02, 0.24), (0.0, 0.25)],
         (0, 0, 0), wood, c, segs=24, resample=3)
# the cradle that holds the sphere
tk.arc('globe_cradle', (0, 0, 0.28), 0.14, 180, 360, 0.006, brass, c, plane='yz', steps=24, segs=8)
tk.rod('globe_cradle_arm_l', (0, -0.14, 0.27), (0, -0.14, 0.25), 0.007, brass, c)
tk.rod('globe_cradle_arm_r', (0, 0.14, 0.27), (0, 0.14, 0.25), 0.007, brass, c)
tk.cyl('globe_mount', 0, 0, 0.245, 0.265, 0.012, 0.012, brass, c, segs=16)

# the sphere, tilted on its axis
sphere_centre = Vector((0, 0, 0.28))
tk.blob('globe_sphere', sphere_centre, (0.13, 0.13, 0.13), ocean, c, segs=32, rings=20)
# a few continents, pressed onto the surface
for k, (ax, az, ay) in enumerate([(0.4, 0.3, 0.5), (0.1, 0.7, -0.3), (-0.6, 0.2, 0.2), (0.7, -0.2, -0.4),
                                  (-0.2, -0.5, 0.8), (-0.3, 0.6, -0.6)]):
    d = Vector((ax, ay, az)).normalized()
    p = sphere_centre + d * 0.128
    tk.blob('globe_land%d' % k, p, (0.035, 0.02, 0.03), land, c, segs=10, rings=6,
            rx=0, ry=0, rz=0)
# axis rod through the poles
tk.rod('globe_axis', (0, 0, 0.14), (0, 0, 0.42), 0.005, brass, c, segs=8)

K.finish()
