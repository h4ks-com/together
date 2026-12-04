import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('tv_flat')
M = tk.mat
c = tk.col('item')

black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
screen = M('tv_screen', '#2F3B55', rough=0.12, paint=0.03)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# slim black bezel: a thin body with rounded edges, 1.3 m wide, 0.75 m tall, centred on its stand
p = [tk.box('Bezel', -0.65, -0.03, 0.5, 0.65, 0.02, 1.25, black, c, bevel=0.016, segs=3)]
p.append(tk.box('Back', -0.6, 0.0, 0.53, 0.6, 0.05, 1.22, dark, c, bevel=0.012, segs=2))
tk.join(p, 'TVBody')

# the screen: a separate quad standing just proud of the bezel, so it can take video later
tk.box('tv_screen', -0.6, -0.036, 0.54, 0.6, -0.031, 1.21, screen, c, bevel=0.0, segs=1)

# power light and two small buttons under the screen, on the right of the bezel
tk.blob('PowerLight', (0.52, -0.031, 0.515), (0.008, 0.003, 0.008), chrome, c, segs=10, rings=6)
for k in range(2):
    tk.lathe('Button', [(0.0, 0.0), (0.012, 0.0), (0.012, -0.004), (0.0, -0.004)],
             (0.43 + 0.04 * k, -0.03, 0.515), black, c, segs=16, axis='y', resample=0)

# stand: a rounded neck rising from a flat oval-ish base with rubber feet
tk.box('Neck', -0.05, -0.02, 0.02, 0.05, 0.02, 0.52, dark, c, bevel=0.012, segs=3)
tk.lathe('Base', [(0.0, 0.0), (0.2, 0.0), (0.22, 0.008), (0.2, 0.016), (0.0, 0.016)],
         (0.0, -0.02, 0.0), dark, c, segs=40, axis='z', resample=0)
tk.lathe('Mount', [(0.0, 0.0), (0.07, 0.0), (0.08, 0.01), (0.07, 0.02), (0.0, 0.02)],
         (0.0, 0.0, 0.5), dark, c, segs=28, axis='z', resample=0)
K.finish()
