import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('jacaranda_side_table')
M = tk.mat
c = tk.col('item')

# A Brazilian side table in jacaranda (Brazilian rosewood): dark chocolate wood with near-black streaks of figure,
# a top with a thumbnail-moulded edge, a drawer with a turned wooden knob, turned legs with a ring at the knee and a
# bun at the foot, and a shelf low down between them.
wood = M('wood_jacaranda', '#4B2618', rough=0.35, paint=0.08, scale=4)
streak = M('wood_jacaranda_figure', '#2A130B', rough=0.35, paint=0.06, scale=6)
wood_lt = M('wood_jacaranda_turned', '#5E3020', rough=0.35, paint=0.07, scale=5)
inside = M('wood_drawer_inside', '#A9754E', rough=0.7, paint=0.04, scale=4)

A, B, H = 0.26, 0.22, 0.62      # half width, half depth, height
parts = []
# the top, with figure running along the grain as long flat streaks
parts.append(W.bevbox('top', -A, -B, H - 0.025, A, B, H, wood, bevel=0.008, segs=3))
import random
random.seed(4)
for k in range(9):
    y = -B + 0.03 + k * (2 * B - 0.06) / 8 + random.uniform(-0.01, 0.01)
    w = random.uniform(0.004, 0.012)
    parts.append(W.flat('figure', (random.uniform(-0.03, 0.03), y, H + 0.0004), (1, 0, 0), (0, 1, 0),
                         [('disc', 0, 0, random.uniform(0.16, 0.24), w, streak)], c))
edge = [(-A, -B, H - 0.012), (A, -B, H - 0.012), (A, B, H - 0.012), (-A, B, H - 0.012)]
parts.append(tk.tube_path('thumbnail', edge, 0.007, wood_lt, c, segs=8, closed=True))

# turned legs
LEG = [(0.0, 0.0), (0.02, 0.0), (0.024, 0.02), (0.02, 0.04), (0.013, 0.06), (0.012, 0.2), (0.016, 0.28), (0.02, 0.3),
       (0.016, 0.32), (0.014, 0.4), (0.018, 0.44), (0.019, 0.5), (0.0, 0.5)]
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(tk.lathe('leg', LEG, (sx * (A - 0.035), sy * (B - 0.035), 0.0), wood_lt, c, segs=16, resample=3))
        parts.append(W.bevbox('leg_block', sx * (A - 0.035) - 0.02, sy * (B - 0.035) - 0.02, 0.48, sx * (A - 0.035) + 0.02, sy * (B - 0.035) + 0.02, H - 0.025, wood, bevel=0.003, segs=1))

# the frame under the top: back and side rails, and the drawer's opening at the front
for sx in (-1, 1):
    parts.append(W.bevbox('side_rail', sx * (A - 0.035) - 0.009, -B + 0.035, 0.49, sx * (A - 0.035) + 0.009, B - 0.035, H - 0.025, wood, bevel=0.002, segs=1))
parts.append(W.bevbox('back_rail', -A + 0.035, B - 0.044, 0.49, A - 0.035, B - 0.026, H - 0.025, wood, bevel=0.002, segs=1))
parts.append(W.bevbox('front_low', -A + 0.035, -B + 0.026, 0.49, A - 0.035, -B + 0.044, 0.5, wood, bevel=0.002, segs=1))
# a low shelf between the legs
parts.append(W.bevbox('shelf', -A + 0.03, -B + 0.03, 0.12, A - 0.03, B - 0.03, 0.14, wood, bevel=0.004, segs=2))
K.inside('shelf', (-A + 0.06, -B + 0.06, 0.141), (A - 0.06, B - 0.06, 0.47))
K.inside('top', (-A + 0.02, -B + 0.02, H + 0.001), (A - 0.02, B - 0.02, H + 0.3))

# the drawer
fy = -B + 0.024
DX = A - 0.06
q = [W.bevbox('drawer_front', -DX, fy, 0.502, DX, fy + 0.02, H - 0.03, wood, bevel=0.003, segs=2)]
q.append(W.flat('drawer_figure', (0, fy - 0.0005, (0.502 + H - 0.03) / 2), (1, 0, 0), (0, 0, 1), [('disc', -0.03, 0.006, 0.14, 0.005, streak), ('disc', 0.05, -0.012, 0.1, 0.004, streak)], c))
q.append(W.bevbox('drawer_floor', -DX + 0.01, fy + 0.02, 0.506, DX - 0.01, B - 0.05, 0.512, inside, bevel=0.0, segs=1))
for sx in (-1, 1):
    q.append(W.bevbox('drawer_side', sx * (DX - 0.01) - 0.005, fy + 0.02, 0.506, sx * (DX - 0.01) + 0.005, B - 0.05, 0.57, inside, bevel=0.0, segs=1))
q.append(W.bevbox('drawer_back', -DX + 0.01, B - 0.06, 0.506, DX - 0.01, B - 0.05, 0.57, inside, bevel=0.0, segs=1))
q.append(tk.lathe('knob', [(0.0, 0.0), (0.008, 0.0), (0.007, 0.01), (0.014, 0.018), (0.012, 0.026), (0.0, 0.028)], (0, fy, (0.502 + H - 0.03) / 2), wood_lt, c, segs=16, axis='y', resample=3))
tk.rot(q[-1], rz=180, pivot=(0, fy, (0.502 + H - 0.03) / 2))
K.part('drawer', q, kind='drawer', slide=(0, -0.26, 0))
K.inside('drawer', (-DX + 0.02, fy + 0.025, 0.512), (DX - 0.02, B - 0.065, 0.57), part='drawer')

tk.join(parts, 'jacaranda_side_table')
K.finish()
