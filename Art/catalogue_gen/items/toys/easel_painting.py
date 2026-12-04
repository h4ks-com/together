import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('easel_painting')
M = tk.mat
c = tk.col('item')

wood = M('wood_easel', '#C49A6C', rough=0.45, paint=0.05, scale=6)
dark = M('wood_easel_dark', '#8C6446', rough=0.5, paint=0.05, scale=6)
canvas = M('fabric_easel_canvas', '#F7EEDC', rough=1.0, paint=0.03, scale=12)
sky = M('paint_easel_sky', '#A9D4F2', rough=0.9, paint=0.04, scale=6)
sun = M('paint_easel_sun', '#FFD873', rough=0.9, paint=0.03, scale=6)
hill = M('paint_easel_hill', '#A8DBA0', rough=0.9, paint=0.04, scale=6)
tree = M('paint_easel_tree', '#E8A6B9', rough=0.9, paint=0.04, scale=6)
trunk = M('paint_easel_trunk', '#8C6446', rough=0.9, paint=0.03, scale=6)
paint_tub = M('paint_easel_tube', '#F2B4C8', rough=0.5, paint=0.03, scale=6)

TOP = 1.6
# the easel: two front legs spread, one back leg, meeting at the top
for x in (-0.22, 0.22):
    tk.tube_path('leg_front%d' % int(x * 100 + 50), [(x, -0.22, 0.0), (x * 0.5, -0.1, TOP * 0.5), (0.0, 0.0, TOP - 0.04)],
                 0.0175, wood, c, segs=10)
tk.tube_path('leg_back', [(0.0, 0.26, 0.0), (0.0, 0.12, TOP * 0.5), (0.0, 0.02, TOP - 0.04)], 0.0175, dark, c, segs=10)
# the rail the canvas rests on, and a ledge
tk.box('easel_rail', -0.2, -0.06, 0.8, 0.2, -0.02, 0.84, dark, c, bevel=0.006, segs=2)
tk.box('easel_tray', -0.28, -0.06, 0.74, 0.28, 0.0, 0.8, wood, c, bevel=0.01, segs=3)
# a joint at the top
tk.blob('easel_joint', (0, 0, TOP - 0.02), (0.03, 0.03, 0.03), dark, c, segs=14, rings=10)
# the canvas, a stretched frame with a painting on the front (the -y face)
CW, CH = 0.66, 0.8
z0 = 0.84
tk.box('canvas_frame', -CW / 2, -0.03, z0, CW / 2, -0.015, z0 + CH, wood, c, bevel=0.006, segs=2)
tk.box('canvas_back', -CW / 2 + 0.02, -0.015, z0 + 0.02, CW / 2 - 0.02, 0.0, z0 + CH - 0.02, canvas, c)
# the painting on the front of the canvas, back to front
tk.flat('easel_painting_art', (0, -0.0305, z0 + CH / 2), (1, 0, 0), (0, 0, 1), [
    ('rect', 0, 0, CW - 0.06, CH - 0.06, sky),
    ('disc', 0.16, 0.22, 0.09, 0.09, sun),
    ('rect', 0, -0.2, CW - 0.06, 0.2, hill),
    ('disc', -0.12, -0.04, 0.09, 0.14, tree),
    ('rect', -0.12, -0.2, 0.025, 0.14, trunk),
    ('disc', 0.14, -0.1, 0.07, 0.1, tree),
], c)
# paint tubes on the tray
for x, mat_ in ((-0.12, paint_tub), (0.02, sun), (0.14, sky)):
    tk.cyl('paint_tube', x, -0.02, 0.8, 0.82, 0.012, 0.012, mat_, c, segs=12)

K.finish()
