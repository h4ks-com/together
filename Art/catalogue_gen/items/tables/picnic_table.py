import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('picnic_table')
import _furn as F
M = tk.mat
c = tk.col('item')

wood = M('wood_pine', '#D8AD7E', scale=3)
dark = M('wood_walnut', '#94643F', scale=3)

# table top: four planks, each bevelled, with gaps
for yc in (-0.21, -0.07, 0.07, 0.21):
    F.slab('table_plank', -0.9, yc - 0.065, 0.7, 0.9, yc + 0.065, 0.73, wood, c, bev=0.006)
# two benches, one plank each side, on upright posts
for ys in (-0.55, 0.55):
    F.slab('bench_seat', -0.9, ys - 0.085, 0.42, 0.9, ys + 0.085, 0.45, wood, c, bev=0.006)
    for xc in (-0.65, 0.65):
        F.beam('bench_post', (xc, ys, 0.0), (xc, ys, 0.43), 0.03, dark, c)
# A-frames: two per side, legs meeting under the top middle
for xc in (-0.65, 0.65):
    for ys in (-0.56, 0.56):
        F.beam('a_leg', (xc, ys, 0.0), (xc, 0.0, 0.67), 0.03, dark, c)
# cross stretchers under the top
for xc in (-0.65, 0.65):
    F.beam('stretcher', (xc, -0.1, 0.52), (xc, 0.1, 0.52), 0.02, dark, c)

K.finish()
