import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('birdcage_bamboo')
M = tk.mat
c = tk.col('item')

# A Chinese bamboo birdcage on a tall stand: round, with a domed top gathered to a brass hook; forty fine bamboo
# bars between a solid round base (with a sliding tray) and a top ring; two perch rods across inside, a blue-and-
# white porcelain water cup and seed cup clipped to the bars, a little door with a lift-up gate; and a white-eye
# (a small yellow-green songbird) on a perch. The stand is a turned rosewood pole with a curved arm.
bam = M('wood_bamboo_cage', '#C9A66B', rough=0.5, paint=0.05, scale=5)
bam_dk = M('wood_bamboo_band', '#9A7642', rough=0.5, paint=0.05, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05, scale=5)
por = M('ceramic_blue_white', '#F2F2EE', rough=0.2, paint=0.03, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
rose = M('wood_rosewood', '#4E2518', rough=0.45, paint=0.05, scale=4)
bird = M('paint_white_eye_green', '#A4B640', rough=0.5, paint=0.04)
bird_w = M('paint_white_eye_ring', '#F4F2EA', rough=0.5, paint=0.03)
bird_d = M('paint_bird_dark', '#3A3A30', rough=0.5, paint=0.03)
water = M('glass_water', '#B9CFCB', rough=0.05, paint=0.02)
seed = M('plant_millet', '#D8B860', rough=0.7, paint=0.04)

R = 0.15
CZ = 0.0        # the cage stands on the floor-height base of its own stand? No: it hangs from the arm
SZ = 0.42       # cage base height, hanging from the stand
H = 0.32
parts = []
# stand
parts.append(tk.lathe('stand_base', [(0.0, 0.0), (0.14, 0.0), (0.145, 0.015), (0.1, 0.03), (0.04, 0.045), (0.0, 0.045)], (0.22, 0.0, 0.0), rose, c, segs=28, resample=3))
parts.append(tk.lathe('stand_pole', [(0.0, 0.0), (0.018, 0.0), (0.014, 0.3), (0.018, 0.32), (0.014, 0.6), (0.016, 0.9), (0.0, 0.9)], (0.22, 0.0, 0.04), rose, c, segs=14, resample=3))
top = SZ + H + 0.17
parts.append(tk.tube_path('stand_arm', tk.densify([(0.22, 0.0, 0.94), (0.2, 0.0, top + 0.06), (0.1, 0.0, top + 0.08), (0.02, 0.0, top + 0.06)], 3), 0.011, rose, c, segs=8))
# cage base and drawer tray
parts.append(tk.lathe('base', [(0.0, SZ), (R + 0.006, SZ), (R + 0.008, SZ + 0.03), (R, SZ + 0.035), (0.0, SZ + 0.035)], (0, 0, 0), bam_dk, c, segs=48, resample=0))
parts.append(tk.arc('base_band', (0, 0, SZ + 0.017), R + 0.009, 0, 360, 0.0025, brass, c, plane='xy', steps=48, segs=4))
# bars, rings
for k in range(40):
    a = 2 * math.pi * k / 40
    parts.append(tk.rod('bar', (math.cos(a) * R, math.sin(a) * R, SZ + 0.03), (math.cos(a) * R, math.sin(a) * R, SZ + H), 0.0016, bam, c, segs=4))
    # dome ribs gathered to the top
    pts = [(math.cos(a) * R * math.cos(t), math.sin(a) * R * math.cos(t), SZ + H + 0.11 * math.sin(t)) for t in [i * math.pi / 2 / 8 for i in range(9)]]
    if k % 2 == 0:
        parts.append(tk.tube_path('dome_rib', pts, 0.0016, bam, c, segs=4))
for z in (SZ + 0.1, SZ + H - 0.04, SZ + H):
    parts.append(tk.arc('ring', (0, 0, z), R + 0.001, 0, 360, 0.003, bam_dk, c, plane='xy', steps=48, segs=5))
parts.append(tk.lathe('top_boss', [(0.0, 0.0), (0.02, 0.0), (0.018, 0.012), (0.0, 0.018)], (0, 0, SZ + H + 0.108), bam_dk, c, segs=16, resample=2))
parts.append(tk.arc('hook', (0, 0, SZ + H + 0.145), 0.016, -90, 200, 0.003, brass, c, plane='xz', steps=14, segs=5))
parts.append(tk.rod('hook_stem', (0, 0, SZ + H + 0.125), (0, 0, SZ + H + 0.13), 0.003, brass, c, segs=6))
# perches
for z, a in ((SZ + 0.09, 0.0), (SZ + 0.15, math.pi / 2)):
    parts.append(tk.rod('perch', (math.cos(a) * R, math.sin(a) * R, z), (-math.cos(a) * R, -math.sin(a) * R, z), 0.004, bam_dk, c, segs=6))
# water and seed cups clipped to the bars
for k, (a, fill) in enumerate(((math.radians(200), water), (math.radians(-20), seed))):
    x, y = math.cos(a) * (R - 0.022), math.sin(a) * (R - 0.022)
    parts.append(tk.lathe('cup', [(0.0, 0.0), (0.012, 0.0), (0.018, 0.015), (0.02, 0.028), (0.017, 0.028), (0.0, 0.01)], (x, y, SZ + 0.12), por, c, segs=18, resample=2))
    parts.append(W.on_turned('cup_flower', W.radius_fn([(0.012, 0.0), (0.018, 0.015), (0.02, 0.028)]), (x, y, SZ + 0.12), a + math.pi, 0.016, W.flower_flat(0, 0, 0.006, cobalt, cobalt, n=5)))
    parts.append(W.flat('cup_fill', (x, y, SZ + 0.12 + 0.024), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.017, 0.017, fill)], c))
# door (front, -y) with a lifting gate
dg = [W.bevbox('door_frame', -0.035, -R - 0.004, SZ + 0.04, 0.035, -R + 0.002, SZ + 0.12, bam_dk, bevel=0.001, segs=1)]
for k in range(5):
    x = -0.024 + k * 0.012
    dg.append(tk.rod('door_bar', (x, -R - 0.006, SZ + 0.045), (x, -R - 0.006, SZ + 0.115), 0.0016, bam, c, segs=4))
K.part('door', dg, kind='lid', hinge=(0, -R - 0.006, SZ + 0.12), angle=80)
# the bird on the upper perch
b = (0.02, 0.0, SZ + 0.15 + 0.004)
bd = [tk.blob('bird_body', (b[0], b[1], b[2] + 0.016), (0.012, 0.022, 0.014), bird, c, segs=12, rings=8)]
bd.append(tk.blob('bird_head', (b[0], b[1] - 0.019, b[2] + 0.03), (0.011, 0.011, 0.011), bird, c, segs=12, rings=8))
for sx in (-1, 1):
    bd.append(tk.arc('eye_ring', (b[0] + sx * 0.008, b[1] - 0.022, b[2] + 0.033), 0.0035, 0, 360, 0.0012, bird_w, c, plane='yz', steps=10, segs=4))
    bd.append(tk.blob('eye', (b[0] + sx * 0.0095, b[1] - 0.022, b[2] + 0.033), (0.0016, 0.002, 0.002), bird_d, c, segs=6, rings=4))
bd.append(tk.lathe('beak', [(0.0, 0.0), (0.003, 0.01), (0.0, 0.01)], (b[0], b[1] - 0.038, b[2] + 0.029), bird_d, c, segs=8, axis='y', resample=0))
bd.append(K.sweep('tail', [(b[0], b[1] + 0.018, b[2] + 0.014), (b[0], b[1] + 0.03, b[2] + 0.008), (b[0], b[1] + 0.04, b[2] + 0.002)], [0.008, 0.009, 0.007], [0.002, 0.002, 0.0015], bird_d, c, n=6, resample=2))
for sx in (-1, 1):
    bd.append(tk.rod('leg', (b[0] + sx * 0.005, b[1], b[2] + 0.006), (b[0] + sx * 0.005, b[1], b[2] - 0.002), 0.0012, bird_d, c, segs=4))
parts += bd
tk.join(parts, 'birdcage_bamboo')
K.finish()
