import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('banya_polok')
M = tk.mat
c = tk.col('item')

# A Russian banya polok: two tiers of pale linden slats (linden never gets too hot to touch), the upper one deep
# enough to lie on, the lower a step and a seat; rounded slat edges with gaps between for the steam; a frame of
# posts and rails behind; a shaped wooden headrest at one end of the top. A felt banya hat lies on the top.
lind = M('wood_linden', '#E8CFA0', rough=0.7, paint=0.06, scale=3)
lind_dk = M('wood_linden_frame', '#CDAF7C', rough=0.7, paint=0.06, scale=3)
felt = M('fabric_banya_felt', '#E9E2D2', rough=1.0, paint=0.05, scale=10)

L = 0.95                      # half length
parts = []
TIERS = [(0.45, -0.3, 0.05, 0.4), (0.9, 0.05, 0.6, 0.6)]      # (height, front y, back y, depth): lower and upper
for z, y0, y1, d in TIERS:
    n = int((y1 - y0) / 0.095)
    for k in range(n):
        ya = y0 + k * (y1 - y0) / n + 0.008
        yb = y0 + (k + 1) * (y1 - y0) / n - 0.008
        parts.append(W.bevbox('slat', -L, ya, z - 0.03, L, yb, z, lind, bevel=0.01, segs=3))
    # bearers under the slats
    for x in (-L + 0.08, 0.0, L - 0.08):
        parts.append(W.bevbox('bearer', x - 0.025, y0, z - 0.09, x + 0.025, y1, z - 0.03, lind_dk, bevel=0.004, segs=1))
# posts down to the floor
for x in (-L + 0.08, 0.0, L - 0.08):
    for y, top in ((-0.28, 0.36), (0.03, 0.81), (0.58, 0.81)):
        parts.append(W.bevbox('post', x - 0.025, y - 0.025, 0.0, x + 0.025, y + 0.025, top, lind_dk, bevel=0.005, segs=2))
# the riser boards closing the front of the upper tier above the lower seat
for k in range(4):
    z0 = 0.46 + k * 0.105
    parts.append(W.bevbox('riser', -L, 0.03, z0, L, 0.05, z0 + 0.095, lind, bevel=0.006, segs=2))
# the headrest: a slanted board on two shaped cheeks
parts.append(W.slab('headrest_cheek', [(0, 0), (0.28, 0), (0.28, 0.02), (0.05, 0.16), (0, 0.16)], (-L + 0.05, 0.12, 0.9), (0, 1, 0), (0, 0, 1), 0.02, lind_dk, bev=0.004))
parts.append(W.slab('headrest_cheek', [(0, 0), (0.28, 0), (0.28, 0.02), (0.05, 0.16), (0, 0.16)], (-L + 0.33, 0.12, 0.9), (0, 1, 0), (0, 0, 1), 0.02, lind_dk, bev=0.004))
board = W.bevbox('headrest', -L + 0.03, 0.1, 0.9, -L + 0.35, 0.4, 0.92, lind, bevel=0.006, segs=2)
tk.rot(board, rx=-28, pivot=(-L + 0.19, 0.4, 0.9))
parts.append(board)
# a felt banya hat left on the top
parts.append(tk.lathe('hat', [(0.0, 0.0), (0.16, 0.0), (0.165, 0.012), (0.1, 0.02), (0.1, 0.11), (0.08, 0.15), (0.0, 0.16)], (0.55, 0.35, 0.9), felt, c, segs=28, resample=3))

K.mark('lie_head', (-L + 0.3, 0.33, 0.92))
K.mark('lie_foot', (L - 0.15, 0.33, 0.92))
K.mark('seat', (0.0, -0.1, 0.45))
tk.join(parts, 'banya_polok')
K.finish()
