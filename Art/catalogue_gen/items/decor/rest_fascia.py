import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rest_fascia')
M = tk.mat
c = tk.col('item')

# The name board over a restaurant's door: a painted panel in a moulded frame, a little cornice with dentils along the
# top, gilt beading round the field, and two swan-neck lamps leaning over it. The game paints the name on.
field = M('paint_fascia_plum', '#5A3550', rough=0.7, paint=0.06, scale=4)
frame = M('paint_fascia_cream', '#F2E5CF', rough=0.6, paint=0.05, scale=4)
gilt = M('metal_fascia_gilt', '#D8B15F', rough=0.3, paint=0.03, scale=10)
iron = M('metal_fascia_iron', '#3D3A42', rough=0.5, paint=0.03, scale=6)
glow = M('lamp_bulb', '#FFE2A8', rough=0.4, paint=0.0, emit='#FFD08A', emit_strength=2.5)

W, H, T = 2.2, 0.42, 0.06
# the back board, against the wall (y from 0 at the wall to -T at the front)
tk.box('back', -W / 2, -T, 0.0, W / 2, 0.0, H, frame, c, bevel=0.008, segs=2)
# the sunk field
tk.box('field', -W / 2 + 0.07, -T - 0.004, 0.07, W / 2 - 0.07, -T + 0.01, H - 0.09, field, c, bevel=0.004, segs=2)
# beading round the field
b = 0.006
for (x0, z0, x1, z1) in ((-W / 2 + 0.07, 0.07, W / 2 - 0.07, 0.07), (-W / 2 + 0.07, H - 0.09, W / 2 - 0.07, H - 0.09)):
    tk.rod('bead_h', (x0, -T - 0.006, z0), (x1, -T - 0.006, z1), b, gilt, c, segs=8)
for x in (-W / 2 + 0.07, W / 2 - 0.07):
    tk.rod('bead_v', (x, -T - 0.006, 0.07), (x, -T - 0.006, H - 0.09), b, gilt, c, segs=8)
for x in (-W / 2 + 0.07, W / 2 - 0.07):
    for z in (0.07, H - 0.09):
        tk.blob('bead_corner', (x, -T - 0.006, z), (0.01, 0.008, 0.01), gilt, c, segs=10, rings=6)
# a moulded bottom rail and the cornice on top, stepping out, with a row of dentils under it
tk.box('bottom_rail', -W / 2 - 0.01, -T - 0.018, -0.01, W / 2 + 0.01, 0.0, 0.035, frame, c, bevel=0.01, segs=3)
tk.box('cornice_1', -W / 2 - 0.02, -T - 0.02, H - 0.045, W / 2 + 0.02, 0.0, H - 0.02, frame, c, bevel=0.006, segs=2)
tk.box('cornice_2', -W / 2 - 0.04, -T - 0.045, H - 0.02, W / 2 + 0.04, 0.0, H + 0.012, frame, c, bevel=0.01, segs=3)
tk.box('cornice_cap', -W / 2 - 0.05, -T - 0.055, H + 0.012, W / 2 + 0.05, 0.0, H + 0.026, frame, c, bevel=0.006, segs=2)
n = 34
for i in range(n):
    x = -W / 2 + 0.03 + i * (W - 0.06) / (n - 1)
    tk.box('dentil', x - 0.012, -T - 0.034, H - 0.075, x + 0.012, -T - 0.004, H - 0.045, frame, c, bevel=0.003, segs=1)
# fluted pilasters at either end
for s in (-1, 1):
    x = s * (W / 2 - 0.035)
    tk.box('pilaster', x - 0.03, -T - 0.016, 0.0, x + 0.03, -T + 0.01, H - 0.045, frame, c, bevel=0.006, segs=2)
    for k in (-1, 0, 1):
        tk.box('flute', x + k * 0.016 - 0.003, -T - 0.019, 0.05, x + k * 0.016 + 0.003, -T - 0.015, H - 0.1, gilt, c)
# two swan-neck lamps: a wall plate, a curving arm, a shade with a glowing bulb, leaning over the board
for s in (-1, 1):
    x = s * 0.62
    tk.lathe('plate%d' % s, [(0.0, 0.0), (0.03, 0.0), (0.032, 0.006), (0.02, 0.012), (0.0, 0.012)], (x, -T - 0.055, H + 0.05), iron, c, segs=16, resample=0, axis='y')
    tk.tube_path('neck%d' % s, [(x, -T - 0.05, H + 0.05), (x, -T - 0.08, H + 0.12), (x, -T - 0.16, H + 0.15), (x, -T - 0.24, H + 0.12), (x, -T - 0.27, H + 0.07)], 0.007, iron, c, segs=8)
    tk.lathe('shade%d' % s, [(0.0, 0.06), (0.018, 0.06), (0.03, 0.045), (0.06, 0.012), (0.066, 0.0), (0.062, -0.004)], (x, -T - 0.27, H + 0.0), iron, c, segs=24, resample=2)
    tk.blob('bulb%d' % s, (x, -T - 0.27, H + 0.01), (0.03, 0.03, 0.022), glow, c, segs=14, rings=8)

# the model's middle is the board's (the lamps lean out in front of it)
K.centre(0, -T / 2)
K.mark('words', (0, -T - 0.005, (0.07 + H - 0.09) / 2))
K.finish()
