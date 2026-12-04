import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('kettle')
M = tk.mat
c = tk.col('item')

lilac = M('paint_lilac', '#D9C7F0', rough=0.35, paint=0.04)
chrome = M('metal_chrome', '#DDE2E6', rough=0.22, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)

parts = []
# turned body: rounded shoulders, flat top
parts.append(tk.lathe('body', [(0.0, 0.0), (0.07, 0.0), (0.08, 0.01), (0.085, 0.08), (0.08, 0.15), (0.06, 0.18),
                               (0.035, 0.19), (0.0, 0.19)], (0, 0, 0), lilac, c, segs=40))
# lid with chrome rim and a turned knob
parts.append(tk.lathe('lid', [(0.0, 0.19), (0.06, 0.19), (0.062, 0.195), (0.045, 0.2), (0.02, 0.206), (0.0, 0.21)],
                      (0, 0, 0), chrome, c, segs=32))
parts.append(tk.lathe('knob', [(0.0, 0.21), (0.016, 0.21), (0.022, 0.222), (0.018, 0.232), (0.0, 0.236)], (0, 0, 0), dark, c, segs=18))
# dark base disc
parts.append(tk.cyl('base', 0, 0, 0.0, 0.012, 0.066, 0.064, dark, c, segs=32))
# spout, tapering up and out from the body
parts.append(tk.tube_path('spout', [(0.06, 0, 0.05), (0.1, 0, 0.065), (0.125, 0, 0.1), (0.14, 0, 0.15)],
                          [0.02, 0.015, 0.011, 0.008], lilac, c, segs=10))
# curved handle on the back (y+), in the yz plane
parts.append(tk.arc('handle', (0, -0.02, 0.12), 0.11, -55, 55, 0.011, lilac, c, plane='yz', steps=12, segs=10))

tk.join(parts, 'kettle')
K.finish()
