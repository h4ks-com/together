import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('pouf_knitted')
M = tk.mat
c = tk.col('item')

peach = M('fabric_knit_peach', '#FFC4A3', paint=0.05, scale=12)
peach_dk = M('fabric_knit_peach_deep', '#F5AE8A', paint=0.05, scale=12)
parts = []

# knitted body: a drum with ribbing, pleats running up the side
parts.append(tk.lathe('body', [(0.0, 0.0), (0.2, 0.0), (0.235, 0.02), (0.25, 0.1), (0.252, 0.22), (0.245, 0.33),
                               (0.225, 0.39), (0.19, 0.405), (0.0, 0.41)], (0, 0, 0), peach, c,
                      segs=36, resample=3, pleats=(18, 0.02)))
# a flat rim where the knit turns over at the top
parts.append(tk.lathe('rim', [(0.19, 0.4), (0.225, 0.39), (0.24, 0.41), (0.235, 0.418), (0.19, 0.416)], (0, 0, 0),
                      peach_dk, c, segs=36, resample=3, closed=True))
# a stitched ring where the top sits
parts.append(tk.arc('stitch', (0, 0, 0.41), 0.2, 0, 360, 0.0042, peach_dk, c, plane='xy', steps=24, segs=6))

tk.join(parts, 'pouf_knitted')
K.finish()
