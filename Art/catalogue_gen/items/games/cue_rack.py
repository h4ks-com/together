"""Standing wall cue rack for four cues: a panelled walnut back board with a carved crown, a top bar with felt-lined
notches the cues lean into, a bottom tray with four leather-lined cups the butts stand in, and a small chalk shelf
with two cubes of chalk. Slots (the game's too, CueRack in Tools.cs): x = -0.18, -0.06, 0.06, 0.18; cups at z 0.09,
notches at z 0.86, 0.05 in front of the board. Back against the wall at +y, front -y."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('cue_rack')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#7A4A2E', paint=0.08, scale=4, rough=0.6)
wood_dark = M('wood_walnut_dark', '#5C3520', paint=0.08, scale=4, rough=0.6)
felt = M('fabric_felt_green', '#3F8F6B', paint=0.05, scale=14)
leather = M('fabric_leather_brown', '#6B3E26', paint=0.06, scale=8, rough=0.5)
chalk = M('paint_chalk_blue', '#4F86C6', paint=0.1, scale=20)
brass = M('metal_brass', '#D9B36A', rough=0.3)

SLOTS = [-0.18, -0.06, 0.06, 0.18]
BW, BH, BT = 0.56, 0.95, 0.022          # back board width, height, thickness
YB = 0.03                               # the board's front face (y)
YC = -0.02                              # cue line (y)

# back board: frame and a raised inner panel
tk.box('board', -BW / 2, YB, 0.0, BW / 2, YB + BT, BH, wood_dark, c, bevel=0.006, segs=2)
tk.box('panel', -BW / 2 + 0.05, YB - 0.008, 0.2, BW / 2 - 0.05, YB, BH - 0.2, wood, c, bevel=0.005, segs=2)
# carved crown along the top: a stepped cornice with a rounded nose
tk.box('crown1', -BW / 2 - 0.02, YB - 0.025, BH, BW / 2 + 0.02, YB + BT, BH + 0.02, wood, c, bevel=0.008, segs=3)
tk.box('crown2', -BW / 2 - 0.035, YB - 0.04, BH + 0.02, BW / 2 + 0.035, YB + BT, BH + 0.034, wood_dark, c, bevel=0.01, segs=3)
tk.lathe('finial', [(0.0, BH + 0.034), (0.02, BH + 0.034), (0.016, BH + 0.05), (0.022, BH + 0.07), (0.01, BH + 0.09), (0.0, BH + 0.095)],
         (0, YB - 0.01, 0), wood, c, segs=24)

# top bar with notches the cues lean in (lined with felt)
bar = tk.box('bar', -BW / 2 + 0.01, YC - 0.035, 0.84, BW / 2 - 0.01, YB, 0.88, wood, c, bevel=0.008, segs=3)
for x in SLOTS:
    tk.cut(bar, tk.cyl('n', x, YC, 0.8, 0.95, 0.017, segs=24))
    tk.cut(bar, tk.box('nf', x - 0.017, YC - 0.08, 0.8, x + 0.017, YC, 0.95))
    tk.arc('liner', (x, YC, 0.86), 0.0175, 0, 180, 0.0022, felt, c, plane='xy', steps=10, segs=6)
# the bottom tray: a deep shelf with four leather-lined cups
tray = tk.box('tray', -BW / 2 + 0.01, YC - 0.06, 0.05, BW / 2 - 0.01, YB, 0.1, wood, c, bevel=0.008, segs=3)
for x in SLOTS:
    tk.cut(tray, tk.cyl('h', x, YC, 0.07, 0.2, 0.022, segs=24))
    tk.lathe('cup', [(0.022, 0.1), (0.0215, 0.075), (0.0, 0.072)], (x, YC, 0), leather, c, segs=24, resample=0)
# brackets under the tray and the bar
for x in (-BW / 2 + 0.04, BW / 2 - 0.04):
    tk.loft('bracket', [((x, YB - 0.03, 0.0), 0.012, 0.03), ((x, YB - 0.045, 0.03), 0.012, 0.045), ((x, YB - 0.04, 0.05), 0.012, 0.05)], wood_dark, c, n=16)
    tk.loft('bracket2', [((x, YB - 0.01, 0.78), 0.011, 0.012), ((x, YB - 0.03, 0.82), 0.011, 0.03), ((x, YB - 0.032, 0.84), 0.011, 0.034)], wood_dark, c, n=16)
# chalk shelf at the side, with two cubes of chalk
tk.box('shelf', BW / 2 - 0.13, YB - 0.07, 0.52, BW / 2 - 0.03, YB, 0.535, wood, c, bevel=0.005, segs=2)
tk.box('lip', BW / 2 - 0.13, YB - 0.072, 0.535, BW / 2 - 0.03, YB - 0.065, 0.548, wood, c, bevel=0.002, segs=2)
for i, x in enumerate((BW / 2 - 0.105, BW / 2 - 0.065)):
    tk.box('chalk', x - 0.011, YB - 0.05, 0.535, x + 0.011, YB - 0.028, 0.557, chalk, c, bevel=0.002, segs=2)
# brass hanging plates at the top corners
for x in (-BW / 2 + 0.03, BW / 2 - 0.03):
    tk.box('plate', x - 0.012, YB - 0.002, BH - 0.08, x + 0.012, YB, BH - 0.03, brass, c, bevel=0.002, segs=2)

K.finish()
