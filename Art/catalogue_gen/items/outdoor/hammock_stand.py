import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('hammock_stand')
M = tk.mat
c = tk.col('item')
wood = M('wood_hammock_stand', '#C99A6E', rough=0.7, paint=0.05, scale=5)
hm_a = M('fabric_hammock_stripe', '#F4B6C9', rough=0.95, paint=0.05, scale=10)
hm_b = M('fabric_hammock_cream', '#FFF3E0', rough=0.95, paint=0.05, scale=10)
rope = M('fabric_rope_natural', '#E9D9B8', rough=0.95, paint=0.04, scale=12)
parts = []
# two A-frame ends with a crossbar at the top, each with a foot bar
for sx in (-1.3, 1.3):
    parts.append(tk.rod('leg_a', (sx, -0.55, 0.0), (sx, 0.0, 0.95), 0.03, wood, c, segs=10))
    parts.append(tk.rod('leg_b', (sx, 0.55, 0.0), (sx, 0.0, 0.95), 0.03, wood, c, segs=10))
    parts.append(tk.box('foot', sx - 0.04, -0.66, 0.0, sx + 0.04, 0.66, 0.05, wood, c, bevel=0.01, segs=2))
    parts.append(tk.box('crossbar', sx - 0.05, -0.06, 0.92, sx + 0.05, 0.06, 0.99, wood, c, bevel=0.012, segs=2))
parts.append(tk.box('spreader', -1.3, -0.3, 0.3, 1.3, -0.26, 0.34, wood, c, bevel=0.008, segs=2))
parts.append(tk.box('spreader2', -1.3, 0.26, 0.3, 1.3, 0.3, 0.34, wood, c, bevel=0.008, segs=2))
# the hammock: a soft netted bed in alternating stripes, sagging in the middle
for i in range(8):
    x0 = -1.1 + i * 0.275
    parts.append(tk.soft('bed_strip', x0 + 0.01, -0.42, 0.42, x0 + 0.265, 0.42, 0.56, hm_a if i % 2 else hm_b, c, r=0.04, puff=0.05))
# ropes from the crossbars down to the hammock corners
for sx in (-1, 1):
    for sy in (-0.36, 0.36):
        parts.append(tk.rod('rope', (sx * 1.25, sy * 0.3, 0.96), (sx * 1.02, sy, 0.5), 0.008, rope, c, segs=5))
# a striped pillow at one end
parts.append(tk.soft('pillow', -1.0, -0.2, 0.55, -0.7, 0.2, 0.7, hm_b, c, r=0.07, puff=0.04))
K.finish()
