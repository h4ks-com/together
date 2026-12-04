import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('beanbag_round')
M = tk.mat
c = tk.col('item')

mint = M('fabric_mint', '#A8E6CF', paint=0.07, scale=6)
mint_dk = M('fabric_mint_deep', '#8ED6B8', paint=0.07, scale=6)
parts = []

# a slumped round bag: squat, full in the middle, a dip on top where someone sat
parts.append(tk.loft('bag', [((0, 0, 0.02), 0.3, 0.3), ((0, 0, 0.1), 0.38, 0.38), ((0, 0, 0.24), 0.4, 0.4),
                             ((0, 0, 0.36), 0.37, 0.37), ((0, 0, 0.44), 0.26, 0.26), ((0, 0, 0.5), 0.12, 0.12)],
                     mint, c, n=56, p=2.0))
# stitched seam that runs round the middle of the bag
parts.append(tk.arc('seam', (0, 0, 0.23), 0.405, 0, 360, 0.0065, mint_dk, c, plane='xy', steps=28, segs=8))
# the dip in the top, a soft pleat
parts.append(tk.blob('dip', (0, 0, 0.5), (0.1, 0.1, 0.03), mint_dk, c, segs=24, rings=10))

tk.join(parts, 'beanbag_round')
K.finish()
