import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('mirror_floor')
M = tk.mat
c = tk.col('item')

gold = M('metal_gold', '#E8C872', rough=0.3, paint=0.05)
gold_d = M('metal_gold_dark', '#C9A24E', rough=0.35, paint=0.05)
mirror = M('mirror', '#E8EEF2', rough=0.04, paint=0)

R = 0.3          # half width of the arch
ZA = 1.4         # where the arch springs from its centre
Y = -0.025       # frame plane, a little in front of the glass
# arched frame: a tube that runs up one side, over the arch, and down the other
pts = [(-R, Y, 0.06), (-R, Y, ZA)]
for k in range(1, 24):
    a = math.pi - math.pi * k / 24
    pts.append((R * math.cos(a), Y, ZA + R * math.sin(a)))
pts.append((R, Y, ZA))
pts.append((R, Y, 0.06))
tk.tube_path('arch_frame', pts, 0.026, gold, c, segs=12)
# a thinner inner bead just in from the frame
ipts = [(-R + 0.03, Y + 0.006, 0.09), (-R + 0.03, Y + 0.006, ZA)]
for k in range(1, 24):
    a = math.pi - math.pi * k / 24
    ipts.append(((R - 0.03) * math.cos(a), Y + 0.006, ZA + (R - 0.03) * math.sin(a)))
ipts += [(R - 0.03, Y + 0.006, ZA), (R - 0.03, Y + 0.006, 0.09)]
tk.tube_path('inner_bead', ipts, 0.007, gold_d, c, segs=8)
# the glass: a rectangle under a half disc, one flat mirror
tk.flat('glass', (0, -0.005, 0), (1, 0, 0), (0, 0, 1),
        [('rect', 0, 0.75, 2 * (R - 0.03), 1.3, mirror), ('disc', 0, ZA, R - 0.03, R - 0.03, mirror, 0, 180)], c)
# a turned foot at each end of the frame, and a plinth base
tk.box('base', -R - 0.04, -0.08, 0.0, R + 0.04, 0.04, 0.035, gold_d, c, bevel=0.008, segs=3)
for x in (-R, R):
    tk.lathe('foot', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.01), (0.02, 0.02), (0.0, 0.02)], (x, Y, 0.0), gold_d, c, segs=16)
# a hanging hook at the very top of the arch, as a decorative crest
tk.blob('crest', (0, Y, ZA + R + 0.04), (0.04, 0.02, 0.04), gold, c, segs=14, rings=8)

K.finish()
