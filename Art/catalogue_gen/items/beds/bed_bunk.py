import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(HERE, '..', 'tables'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('bed_bunk')
import _furn as F
import _beds as B
M = tk.mat
c = tk.col('item')

pine = M('wood_pine', '#D4A373', scale=3)
mint = M('paint_mint', '#BFE8D6', rough=0.55, paint=0.04)
blue = M('fabric_duvet_blue', '#B9D8F0', paint=0.05, scale=5)
cream = M('fabric_cream', '#F7EBDD', paint=0.04, scale=5)
pink = M('fabric_duvet_pink', '#F4C2CC', paint=0.06, scale=5)

W, L = 1.0, 2.0
hw, hl = W / 2, L / 2
UP = 1.0           # height of the upper bed's base, the posts run up to it from the floor

# lower bed: its own low frame with headboard and footboard
low_top = B.frame(c, W, L, pine, base=0.12, top=0.3, head_h=0.95, foot_h=0.45)
B.mattress(c, W, -hl + 0.05, hl - 0.05, low_top, low_top + 0.14, cream)
B.duvet(c, W, -hl, 0.2, low_top + 0.1, low_top + 0.24, blue, puff=0.05)
B.pillow(c, -0.3, 0.3, 0.6, 0.9, low_top + 0.14, low_top + 0.25, cream)

# upper bed on the four posts (the posts are the frame's feet, raised to UP)
up_top = B.frame(c, W, L, pine, base=UP, top=UP + 0.3, head_h=UP + 0.6, foot_h=UP + 0.3)
B.mattress(c, W, -hl + 0.05, hl - 0.05, up_top, up_top + 0.14, cream)
B.duvet(c, W, -hl, 0.2, up_top + 0.1, up_top + 0.24, pink, puff=0.05)
B.pillow(c, -0.3, 0.3, 0.6, 0.9, up_top + 0.14, up_top + 0.25, cream)

# guard rail along the open side of the upper bed (the left), turned spindles and a top rail
gx = -hw + 0.03
F.beam('guard_top', (gx, -hl + 0.15, up_top + 0.32), (gx, hl - 0.15, up_top + 0.32), 0.02, pine, c)
for yy in [(-hl + 0.15) + i * (L - 0.3) / 6 for i in range(7)]:
    F.beam('guard_post', (gx, yy, up_top + 0.02), (gx, yy, up_top + 0.32), 0.012, pine, c)

# ladder on the right, rails running up to the upper bed, rungs every 0.2 m
lx = hw + 0.1
for yy in (-0.8, -0.6):
    F.beam('ladder_rail', (lx, yy, 0.0), (lx, yy, up_top + 0.1), 0.018, pine, c)
for i in range(1, 7):
    z = i * 0.2
    F.beam('rung', (lx, -0.8, z), (lx, -0.6, z), 0.012, pine, c)

K.finish()
