import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('swing_seat')
M = tk.mat
c = tk.col('item')
wood = M('wood_porch_swing', '#E3C29A', rough=0.7, paint=0.05, scale=5)
cush = M('fabric_swing_cushion', '#BFE3F2', rough=0.9, paint=0.05, scale=6)
chain = M('metal_chain_brass', '#C9B17A', rough=0.4, paint=0.03)
frame = M('wood_porch_beam', '#B98C5E', rough=0.7, paint=0.05, scale=5)
parts = []
# overhead beam the swing hangs from
parts.append(tk.box('beam', -1.0, -0.12, 1.66, 1.0, 0.12, 1.8, frame, c, bevel=0.015, segs=2))
# seat: slatted bench with a cushion on top
for i in range(4):
    y0 = -0.24 + i * 0.13
    parts.append(tk.box('seat_slat', -0.9, y0, 0.42, 0.9, y0 + 0.1, 0.47, wood, c, bevel=0.01, segs=2))
parts.append(tk.soft('cushion', -0.84, -0.22, 0.47, 0.84, 0.2, 0.54, cush, c, r=0.05, puff=0.03))
# back: three upright slats and a rail
for i in range(3):
    x0 = -0.85 + i * 0.58
    parts.append(tk.box('back_slat', x0, 0.22, 0.46, x0 + 0.48, 0.28, 0.88, wood, c, bevel=0.01, segs=2))
parts.append(tk.box('back_rail', -0.9, 0.22, 0.84, 0.9, 0.28, 0.92, wood, c, bevel=0.01, segs=2))
# arm-ends and chains going up to the beam
for sx in (-0.84, 0.84):
    for sy in (-0.2, 0.2):
        parts.append(tk.rod('chain', (sx, sy, 0.54), (sx, sy * 0.4 - 0.0, 1.66), 0.008, chain, c, segs=5))
parts.append(tk.box('hanger', -0.9, -0.3, 0.26, 0.9, -0.24, 0.42, frame, c, bevel=0.0, segs=1))
K.finish()
