import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('rubber_duck')
M = tk.mat
c = tk.col('item')

yellow = M('rubber_yellow', '#FFE070', rough=0.3, paint=0.03)
orange = M('rubber_orange', '#FFA64D', rough=0.3, paint=0.03)
black = M('rubber_black', '#2B2730', rough=0.3, paint=0.0)

parts = []
# body: a fat bean, lying on the water
parts.append(tk.blob('body', (0.0, 0.0, 0.035), (0.05, 0.04, 0.035), yellow, c, segs=24, rings=14))
# head, slightly forward and raised
parts.append(tk.blob('head', (0.0, -0.035, 0.085), (0.034, 0.034, 0.034), yellow, c, segs=20, rings=12))
# tail tuft at the back
parts.append(tk.blob('tail', (0.0, 0.05, 0.06), (0.016, 0.014, 0.014), yellow, c, segs=12, rings=8))
# flat beak
parts.append(tk.blob('beak', (0.0, -0.07, 0.082), (0.02, 0.013, 0.009), orange, c, segs=16, rings=8))
# eyes
for x in (-0.013, 0.013):
    parts.append(tk.blob('eye', (x, -0.05, 0.1), (0.005, 0.005, 0.005), black, c, segs=10, rings=6))

tk.join(parts, 'rubber_duck')
K.finish()
