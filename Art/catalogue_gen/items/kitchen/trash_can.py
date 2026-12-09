import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import casework as C
tk = K.start('trash_can')
M = tk.mat
c = tk.col('item')

yellow = M('paint_yellow', '#FFE9A3', rough=0.4, paint=0.04)
yellow2 = M('paint_yellow_dark', '#F7D977', rough=0.4, paint=0.03)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)

parts = []
# turned pedal bin body: soft foot, straight wall, rolled top
parts.append(tk.lathe('body', [(0.0, 0.0), (0.11, 0.0), (0.125, 0.012), (0.13, 0.03), (0.13, 0.41), (0.128, 0.425),
                               (0.122, 0.43), (0.117, 0.424), (0.118, 0.05), (0.1, 0.03), (0.0, 0.03)], (0, 0, 0), yellow, c, segs=48))
L = []
# chrome band around the top
parts.append(tk.lathe('band', [(0.128, 0.418), (0.136, 0.422), (0.134, 0.432), (0.126, 0.434)], (0, 0, 0), chrome, c, segs=48,
                      resample=0, closed=True))
# domed lid with a finger-lip
L.append(tk.lathe('lid', [(0.0, 0.43), (0.12, 0.43), (0.13, 0.44), (0.125, 0.455), (0.098, 0.468), (0.05, 0.475), (0.0, 0.476)],
                      (0, 0, 0), yellow2, c, segs=48))
L.append(tk.lathe('lid_seam', [(0.12, 0.43), (0.126, 0.431), (0.12, 0.434), (0.114, 0.431)], (0, 0, 0), yellow2, c, segs=48,
                      resample=0, closed=True))
# pedal at the front with a chrome plate and an arm into the body
parts.append(tk.box('pedal', -0.06, -0.165, 0.0, 0.06, -0.12, 0.025, chrome, c, bevel=0.006, segs=2))
parts.append(tk.rod('pedal_arm', (0.0, -0.13, 0.025), (0.0, -0.1, 0.05), 0.008, chrome, c, segs=8))
L.append(tk.blob('lid_knob', (0.0, 0.0, 0.482), (0.025, 0.025, 0.01), dark, c, segs=14, rings=8))
C.lid('lid', L, 0.128, 0.434, angle=80)
K.inside('bin', (-0.08, -0.08, 0.03), (0.08, 0.08, 0.42))

tk.join(parts, 'trash_can')
K.finish()
