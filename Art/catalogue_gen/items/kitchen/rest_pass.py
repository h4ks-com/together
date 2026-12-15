import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rest_pass')
M = tk.mat
c = tk.col('item')

# The pass: a brushed-steel counter where finished plates wait to go out, with a shelf underneath and a gantry of warm
# heat lamps over it, and a little brass bell to call "service".
steel = M('metal_pass_steel', '#C9CED3', rough=0.35, paint=0.03, scale=8)
steel_dark = M('metal_pass_steel_dark', '#9AA1A8', rough=0.4, paint=0.03, scale=8)
lampglow = M('lamp_bulb', '#FFC877', rough=0.4, paint=0.0, emit='#FFB45A', emit_strength=3.0)
brass = M('metal_pass_brass', '#D6AE62', rough=0.3, paint=0.03, scale=10)
rubber = M('rubber_pass_foot', '#3E3A40', rough=0.85, paint=0.02, scale=4)
wood = M('wood_pass_base', '#7A5A44', rough=0.6, paint=0.04, scale=5)

W, D, H = 1.8, 0.5, 0.95
# the top: a thick slab with a rolled front edge and a little lip at each end
tk.box('top', -W / 2, -D / 2, H - 0.04, W / 2, D / 2, H, steel, c, bevel=0.012, segs=3)
tk.rod('front_roll', (-W / 2 + 0.01, -D / 2 - 0.004, H - 0.03), (W / 2 - 0.01, -D / 2 - 0.004, H - 0.03), 0.012, steel, c, segs=10)
tk.rod('back_roll', (-W / 2 + 0.01, D / 2 + 0.004, H - 0.03), (W / 2 - 0.01, D / 2 + 0.004, H - 0.03), 0.012, steel, c, segs=10)
for s in (-1, 1):
    tk.box('end_lip%d' % s, s * W / 2 - (0.012 if s > 0 else 0), -D / 2, H, s * W / 2 + (0.012 if s < 0 else 0), D / 2, H + 0.018, steel, c, bevel=0.004, segs=2)
# the apron under the top, front and back
for y in (-1, 1):
    tk.box('apron%d' % y, -W / 2 + 0.03, y * D / 2 - 0.01, H - 0.12, W / 2 - 0.03, y * D / 2 + 0.01, H - 0.04, steel_dark, c, bevel=0.004, segs=2)
# legs: round tubes with bullet feet that screw up and down
for x in (-W / 2 + 0.05, W / 2 - 0.05):
    for y in (-D / 2 + 0.05, D / 2 - 0.05):
        tk.cyl('leg', x, y, 0.06, H - 0.04, 0.019, 0.019, steel, c, segs=16)
        tk.lathe('foot', [(0.0, 0.0), (0.012, 0.0), (0.022, 0.03), (0.022, 0.05), (0.019, 0.06), (0.0, 0.062)], (x, y, 0.0), steel_dark, c, segs=16, resample=0)
        tk.cyl('pad', x, y, -0.003, 0.004, 0.014, 0.014, rubber, c, segs=12)
# the undershelf, with a turned-down edge, resting on the legs
tk.box('shelf', -W / 2 + 0.03, -D / 2 + 0.03, 0.22, W / 2 - 0.03, D / 2 - 0.03, 0.24, steel, c, bevel=0.006, segs=2)
for y in (-1, 1):
    tk.box('shelf_edge', -W / 2 + 0.03, y * (D / 2 - 0.035) - 0.004, 0.2, W / 2 - 0.03, y * (D / 2 - 0.035) + 0.004, 0.24, steel_dark, c, bevel=0.002, segs=1)
# a stack of clean plates waits on the shelf's end (a warm-white glaze)
plate = M('ceramic_pass_plate', '#FBF6EC', rough=0.3, paint=0.02, scale=6)
for i in range(5):
    tk.lathe('plate%d' % i, [(0.0, 0.0), (0.08, 0.0), (0.11, 0.008), (0.125, 0.016), (0.12, 0.018), (0.0, 0.006)], (W / 2 - 0.2, 0.0, 0.24 + i * 0.016), plate, c, segs=28, resample=0)

# the heat-lamp gantry: two square posts, a long housing, lamps glowing underneath
GZ = 1.44
for s in (-1, 1):
    x = s * (W / 2 - 0.04)
    tk.box('post%d' % s, x - 0.02, -0.02, H, x + 0.02, 0.02, GZ, steel, c, bevel=0.006, segs=2)
    tk.box('post_base%d' % s, x - 0.04, -0.045, H, x + 0.04, 0.045, H + 0.012, steel_dark, c, bevel=0.004, segs=2)
tk.box('housing', -W / 2 + 0.01, -0.075, GZ, W / 2 - 0.01, 0.075, GZ + 0.06, steel, c, bevel=0.018, segs=4)
tk.box('housing_band', -W / 2 + 0.03, -0.078, GZ + 0.018, W / 2 - 0.03, 0.078, GZ + 0.03, steel_dark, c, bevel=0.003, segs=1)
# reflectors and glowing elements
n = 4
for i in range(n):
    x = -W / 2 + 0.2 + i * (W - 0.4) / (n - 1)
    tk.lathe('reflector%d' % i, [(0.0, 0.0), (0.06, 0.0), (0.065, -0.012), (0.058, -0.03), (0.05, -0.034)], (x, 0, GZ), steel_dark, c, segs=24, resample=0)
    tk.blob('bulb%d' % i, (x, 0, GZ - 0.03), (0.035, 0.035, 0.012), lampglow, c, segs=16, rings=8)
# the cable up the back of one post and a switch
tk.tube_path('cable', [(W / 2 - 0.02, 0.03, H + 0.02), (W / 2 - 0.02, 0.03, GZ - 0.05), (W / 2 - 0.05, 0.03, GZ)], 0.005, rubber, c, segs=6)
tk.box('switch', W / 2 - 0.035, 0.02, H + 0.15, W / 2 - 0.005, 0.045, H + 0.21, steel_dark, c, bevel=0.004, segs=2)
tk.cyl('switch_toggle', W / 2 - 0.02, 0.05, H + 0.175, H + 0.185, 0.004, 0.004, brass, c, segs=8)

# a service bell on the counter, at the end, and a spike for the done tickets
tk.lathe('bell_base', [(0.0, 0.0), (0.045, 0.0), (0.047, 0.006), (0.04, 0.012), (0.0, 0.012)], (-W / 2 + 0.14, -0.12, H), wood, c, segs=28, resample=0)
tk.lathe('bell_dome', [(0.0, 0.0), (0.036, 0.0), (0.035, 0.012), (0.026, 0.03), (0.012, 0.038), (0.0, 0.04)], (-W / 2 + 0.14, -0.12, H + 0.012), brass, c, segs=28, resample=3)
tk.cyl('bell_button', -W / 2 + 0.14, -0.12, H + 0.05, H + 0.058, 0.006, 0.007, brass, c, segs=10)
tk.rod('bell_stem', (-W / 2 + 0.14, -0.12, H + 0.04), (-W / 2 + 0.14, -0.12, H + 0.052), 0.002, brass, c, segs=6)
tk.lathe('spike_base', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.008), (0.0, 0.01)], (W / 2 - 0.12, 0.16, H), steel_dark, c, segs=20, resample=0)
tk.cyl('spike', W / 2 - 0.12, 0.16, H + 0.008, H + 0.13, 0.002, 0.0005, steel, c, segs=8)
ticket = M('paper_pass_ticket', '#F7F1E2', rough=0.8, paint=0.02, scale=4)
for i, h in enumerate((0.03, 0.045, 0.058)):
    t = tk.box('spiked_ticket%d' % i, W / 2 - 0.155, 0.125, H + h, W / 2 - 0.085, 0.205, H + h + 0.0015, ticket, c)
    tk.rot(t, rz=17 * (i - 1), pivot=(W / 2 - 0.12, 0.16, H + h))

K.finish()
