import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('desk_gaming')
import _furn as F
M = tk.mat
c = tk.col('item')

lilac = M('paint_lilac', '#C9B6F0', rough=0.5, paint=0.04)
charcoal = M('metal_charcoal', '#3A3840', rough=0.4, paint=0.03)
led = M('fairy_light', '#FFD0E8', emit='#FF8FC8', emit_strength=4.0)

# desk top with a slightly rolled edge
F.slab('top', -0.7, -0.35, 0.72, 0.7, 0.35, 0.745, lilac, c, bev=0.012)
# two solid side frames, each a flat bevelled panel on the floor
F.slab('frame_left', -0.69, -0.33, 0.0, -0.66, 0.33, 0.72, charcoal, c, bev=0.008)
F.slab('frame_right', 0.66, -0.33, 0.0, 0.69, 0.33, 0.72, charcoal, c, bev=0.008)
# stretcher bar across the back, low under the top
F.slab('stretcher_back', -0.66, 0.28, 0.6, 0.66, 0.33, 0.7, charcoal, c, bev=0.006)
# LED strip under the front edge of the top
tk.box('led_strip', -0.6, -0.345, 0.69, 0.6, -0.33, 0.72, led, c)
# cable tray under the top
F.slab('cable_tray', -0.3, 0.0, 0.6, 0.3, 0.15, 0.62, charcoal, c, bev=0.005)

K.finish()
