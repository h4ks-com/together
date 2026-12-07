"""Standing gun rack for the paint and confetti guns. A pegboard back in a painted frame with side posts and a canopy,
a sign across the top, a plinth with feet and a drip tray, and a pair of hooked pegs under each gun's place, with a
little brass label plate. Paint splats decorate the board. The game hangs each gun on its own pegs (Rack.GunSlots in
Tools.cs; the same table is below, in the game's own coordinates): centred on its slot, muzzle to the game's +x (here
-x), its side to the front. Back against the wall at +y, front -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy
import cat_kit as K
tk = K.start('gun_rack')
M = tk.mat
c = tk.col('item')

board = M('paint_pegboard_cream', '#F3E9D6', paint=0.05, scale=6, rough=0.8)
frame = M('paint_lilac', '#B9A6E8', paint=0.05, scale=4, rough=0.6)
trim = M('paint_mint', '#A7E3CF', paint=0.05, scale=4, rough=0.6)
hole = M('paint_hole_shadow', '#B8AC98', paint=0.02, rough=0.9)
wood = M('wood_birch', '#D8B98C', paint=0.07, scale=6, rough=0.6)
brass = M('metal_brass', '#D9B36A', rough=0.3)
rubber = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
splats = [M('paint_splat_%d' % i, h, paint=0.03, rough=0.5) for i, h in enumerate(('#FF6FAE', '#FFD84A', '#4CB7F5', '#9BE15D', '#9B6CF2'))]

# the slots, as the game has them: (id, game x, height, the gun's length and height in metres)
SLOTS = [
    ('paint_rifle', -0.38, 1.47, 1.034, 0.257), ('paint_smg', 0.5, 1.47, 0.569, 0.298),
    ('paint_shotgun', -0.4, 1.1, 0.88, 0.151), ('confetti_blaster', 0.5, 1.1, 0.62, 0.381),
    ('paint_pistol', -0.7, 0.76, 0.313, 0.193), ('paint_revolver', -0.3, 0.76, 0.34, 0.174),
    ('party_popper', 0.1, 0.76, 0.32, 0.167), ('paint_grenades', 0.55, 0.76, 0.2, 0.113),
    ('paint_hose', -0.42, 0.38, 0.743, 0.331), ('confetti_cannon', 0.45, 0.38, 0.772, 0.256),
]
W, H = 1.9, 1.74             # outside width and height
YF = -0.025                  # the board's front face (back at y = 0)
DEPTH = 0.215                # the frame comes this far forward (the game hangs guns 0.07 behind this)
# the pegboard, with rows of holes
tk.box('board', -W / 2 + 0.05, YF, 0.12, W / 2 - 0.05, 0.0, H - 0.1, board, c)
P = 0.0635                   # holes an inch apart, as real pegboard
for i in range(int((W - 0.16) / P) + 1):
    for j in range(int((H - 0.28) / P) + 1):
        x, z = -W / 2 + 0.08 + i * P, 0.15 + j * P
        tk.blob('hole', (x, YF - 0.0003, z), (0.0045, 0.0008, 0.0045), hole, c, segs=6, rings=2)
# the frame: posts, canopy, plinth
tk.box('post', -W / 2, -DEPTH, 0.04, -W / 2 + 0.06, 0.0, H, frame, c, bevel=0.012, segs=3)
tk.box('post', W / 2 - 0.06, -DEPTH, 0.04, W / 2, 0.0, H, frame, c, bevel=0.012, segs=3)
tk.box('canopy', -W / 2 - 0.02, -DEPTH - 0.02, H - 0.1, W / 2 + 0.02, 0.0, H - 0.03, frame, c, bevel=0.015, segs=3)
tk.box('canopy_trim', -W / 2 - 0.025, -DEPTH - 0.028, H - 0.11, W / 2 + 0.025, -DEPTH - 0.012, H - 0.095, trim, c, bevel=0.005, segs=2)
tk.box('crown', -W / 2 + 0.1, -0.04, H - 0.03, W / 2 - 0.1, 0.0, H, trim, c, bevel=0.01, segs=3)
tk.box('plinth', -W / 2 - 0.01, -DEPTH - 0.01, 0.04, W / 2 + 0.01, 0.0, 0.12, frame, c, bevel=0.012, segs=3)
tray = tk.box('tray', -W / 2 + 0.08, -DEPTH + 0.01, 0.12, W / 2 - 0.08, YF, 0.16, wood, c, bevel=0.006, segs=2)
tk.cut(tray, tk.box('tray_in', -W / 2 + 0.1, -DEPTH + 0.025, 0.135, W / 2 - 0.1, YF - 0.012, 0.2))
for sx in (-1, 1):
    for y in (-DEPTH + 0.04, -0.03):
        tk.lathe('foot', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.012), (0.026, 0.04), (0.0, 0.04)], (sx * (W / 2 - 0.05), y, 0), rubber, c, segs=20)
# the sign across the canopy
cu = bpy.data.curves.new('sign', 'FONT')
cu.body = 'PAINT  &  PARTY'
cu.size = 0.075
cu.extrude = 0.004
cu.align_x = 'CENTER'
cu.align_y = 'CENTER'
sign = bpy.data.objects.new('sign', cu)
c.objects.link(sign)
sign.location = (0, -DEPTH - 0.028, H - 0.065)
sign.rotation_euler = (math.radians(90), 0, 0)
cu.materials.append(brass)
# paint splats on the board (between the guns' places)
rnd = random.Random(9)
for k, (x, z) in enumerate(((-0.86, 1.25), (0.0, 1.28), (0.84, 0.95), (-0.86, 0.95), (0.02, 0.58), (-0.88, 0.55), (0.86, 0.58), (0.3, 1.68 - 0.1 - 0.05))):
    m = splats[k % len(splats)]
    tk.blob('splat', (x, YF - 0.001, z), (0.05, 0.0012, 0.045), m, c, segs=20, rings=6)
    for i in range(6):
        a = rnd.uniform(0, 2 * math.pi)
        d = rnd.uniform(0.05, 0.085)
        s = rnd.uniform(0.008, 0.016)
        tk.blob('drop', (x + math.cos(a) * d, YF - 0.001, z + math.sin(a) * d), (s, 0.001, s), m, c, segs=10, rings=4)
    tk.blob('drip', (x + rnd.uniform(-0.02, 0.02), YF - 0.001, z - 0.07), (0.008, 0.0012, 0.03), m, c, segs=10, rings=5)
# a pair of hooked pegs under each gun, and its label
for gid, gx, gy, length, height in SLOTS:
    x = -gx                  # the game's x runs the other way
    zb = gy - height / 2     # the gun's underside
    for f in ((-0.28, 0.28) if length > 0.25 else (0.0,)):
        px = x + f * length
        tk.tube_path('peg', [(px, YF + 0.005, zb - 0.014), (px, -0.16, zb - 0.014), (px, -0.19, zb - 0.006), (px, -0.195, zb + 0.012)], 0.0065, wood, c, segs=12)
        tk.lathe('peg_base', [(0.0, YF + 0.002), (0.014, YF + 0.002), (0.012, YF - 0.012), (0.0, YF - 0.014)], (px, 0, zb - 0.014), brass, c, segs=16, axis='y', resample=0)
    tk.box('label', x - 0.04, YF - 0.003, zb - 0.06, x + 0.04, YF, zb - 0.035, brass, c, bevel=0.002, segs=2)

K.finish()
