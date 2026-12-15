import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rest_ticket_rail')
M = tk.mat
c = tk.col('item')

# A ticket rail for the kitchen wall: an aluminium channel with a row of steel balls inside that grip the order
# tickets slid under them, rounded end caps, screwed to the wall. (The game clips the tickets on.)
alu = M('metal_rail_alu', '#D3D7DC', rough=0.3, paint=0.03, scale=8)
alu_dark = M('metal_rail_alu_dark', '#A4AAB1', rough=0.35, paint=0.03, scale=8)
balls = M('metal_rail_balls', '#EEF1F4', rough=0.15, paint=0.02, scale=10)
cap = M('plastic_rail_cap', '#3C3640', rough=0.6, paint=0.02, scale=4)
screw = M('metal_rail_screw', '#B9A27A', rough=0.3, paint=0.03, scale=10)

L = 0.9
# the back plate (on the wall), its edges rounded over
tk.box('back', -L / 2, 0.0, 0.0, L / 2, 0.006, 0.07, alu, c, bevel=0.0025, segs=2)
# the channel: a floor, a front lip that curls up, a top hood
tk.box('floor', -L / 2, -0.03, 0.012, L / 2, 0.004, 0.017, alu, c, bevel=0.002, segs=1)
tk.rod('lip', (-L / 2 + 0.002, -0.032, 0.022), (L / 2 - 0.002, -0.032, 0.022), 0.0055, alu, c, segs=10)
tk.box('hood', -L / 2, -0.022, 0.05, L / 2, 0.004, 0.056, alu, c, bevel=0.002, segs=1)
tk.rod('hood_edge', (-L / 2 + 0.002, -0.022, 0.053), (L / 2 - 0.002, -0.022, 0.053), 0.0035, alu_dark, c, segs=8)
# the row of balls rolling in the channel
n = 30
for i in range(n):
    x = -L / 2 + 0.03 + i * (L - 0.06) / (n - 1)
    tk.blob('ball%d' % i, (x, -0.018, 0.027), (0.0085, 0.0085, 0.0085), balls, c, segs=10, rings=6)
# rounded end caps
for s in (-1, 1):
    tk.box('cap%d' % s, s * L / 2 - (0.014 if s > 0 else 0), -0.036, 0.004, s * L / 2 + (0.014 if s < 0 else 0), 0.008, 0.066, cap, c, bevel=0.009, segs=4)
# screws through the back plate
for x in (-L / 2 + 0.06, 0.0, L / 2 - 0.06):
    tk.lathe('screw', [(0.0, 0.0), (0.0035, 0.0003), (0.0048, 0.0018), (0.0048, 0.003)], (x, -0.003, 0.0625), screw, c, segs=12, resample=0, axis='y')
    tk.box('slot', x - 0.0035, -0.0034, 0.0619, x + 0.0035, -0.0026, 0.0631, alu_dark, c)

K.finish()
