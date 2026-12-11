import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('cleaver_block')
M = tk.mat
c = tk.col('item')

# A Chinese cleaver on a round chopping block: the block is a thick cross-section of a tree trunk (end grain up,
# growth rings and a radial crack showing, the bark band round its side); the cleaver lies across it, a tall
# rectangular steel blade with a bright honed edge and a darker forged spine, a turned wooden handle with a steel
# ferrule. The cleaver can be picked up.
wood = M('wood_block_endgrain', '#C79A62', rough=0.7, paint=0.06, scale=4)
ring = M('wood_block_ring', '#A97B47', rough=0.7, paint=0.04)
crack = M('wood_block_crack', '#4A3220', rough=0.9, paint=0.04)
bark = M('wood_bark', '#5C3E28', rough=0.9, paint=0.08, scale=6)
steel = M('metal_cleaver_steel', '#8E9396', rough=0.35, paint=0.05, scale=5)
edge = M('metal_cleaver_edge', '#C9CDCF', rough=0.2, paint=0.03, scale=5)
spine = M('metal_cleaver_spine', '#4A4C4E', rough=0.5, paint=0.06, scale=5)
handle = M('wood_cleaver_handle', '#6E4426', rough=0.55, paint=0.05, scale=4)

R, H = 0.17, 0.1
parts = [tk.lathe('block', [(0.0, 0.0), (R, 0.0), (R + 0.002, 0.01), (R + 0.002, H - 0.006), (R - 0.004, H), (0.0, H)], (0, 0, 0), wood, c, segs=48, resample=3)]
parts.append(tk.lathe('bark', [(R + 0.001, 0.006), (R + 0.008, 0.01), (R + 0.009, H - 0.014), (R + 0.002, H - 0.008)], (0, 0, 0), bark, c, segs=48, resample=0))
shapes = [('disc', 0.004, -0.002, 0.007, 0.007, ring)]
for k in range(1, 9):
    shapes.append(('ring', 0.003 * (k % 2), 0.0, k * 0.0195, 0.0018, ring))
shapes.append(('rect', 0.12, 0.012, 0.085, 0.0022, crack))
parts.append(W.flat('grain', (0, 0, H), (1, 0, 0), (0, 1, 0), shapes, c))
# the cleaver, lying flat across the block (slab extrudes upward with right=x, up=-y)
T = H + 0.0035
blade = [W.slab('blade', [(0, 0), (0.2, 0), (0.205, 0.004), (0.205, 0.095), (0.0, 0.1)], (-0.08, 0.06, T), (1, 0, 0), (0, -1, 0), 0.004, steel, bev=0.0008)]
blade.append(W.flat('edge', (0.022, -0.034, T + 0.0042), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.2, 0.01, edge)], c))
blade.append(W.bevbox('spine', -0.08, 0.055, T, 0.12, 0.06, T + 0.006, spine, bevel=0.001, segs=1))
HZ = T + 0.003
blade.append(tk.lathe('ferrule', [(0.0, 0.0), (0.012, 0.0), (0.013, 0.02), (0.0, 0.02)], (-0.1, 0.045, HZ + 0.009), steel, c, segs=14, axis='x', resample=0))
blade.append(tk.lathe('handle', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.04), (0.0135, 0.1), (0.011, 0.12), (0.0, 0.12)], (-0.22, 0.045, HZ + 0.009), handle, c, segs=16, axis='x', resample=3))
K.piece('cleaver', blade)
tk.join(parts, 'cleaver_block')
K.finish()
