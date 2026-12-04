import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('dining_table_long')
import _furn as F
M = tk.mat
c = tk.col('item')

pine = M('wood_pine', '#D4A373', scale=3)
dark = M('wood_walnut', '#8C5E3C', scale=3)

# five planks make the top, with a slight gap between each
for i, yc in enumerate((-0.36, -0.18, 0.0, 0.18, 0.36)):
    F.slab('plank', -1.0, yc - 0.082, 0.72, 1.0, yc + 0.082, 0.755, pine, c, bev=0.005)

# two trestle ends, each with two board legs, a cross bar under the top and a stretcher
for xc in (-0.78, 0.78):
    for yc in (-0.36, 0.36):
        F.slab('trestle_leg', xc - 0.035, yc - 0.025, 0.0, xc + 0.035, yc + 0.025, 0.72, dark, c, bev=0.006)
    F.slab('trestle_cross', xc - 0.04, -0.44, 0.66, xc + 0.04, 0.44, 0.72, dark, c, bev=0.008)
    F.slab('trestle_stretch', xc - 0.03, -0.36, 0.15, xc + 0.03, 0.36, 0.19, dark, c, bev=0.006)

K.finish()
