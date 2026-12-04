import os, sys, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import cat_kit as K
tk = K.start('kotatsu')
import _furn as F
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#9C6B45', scale=2)
quilt = M('fabric_quilt_pink', '#F4B6C2', paint=0.06, scale=6)
quilt_dark = M('fabric_quilt_rose', '#E79AAE', paint=0.06, scale=6)

# low square table top
F.slab('top', -0.5, -0.5, 0.36, 0.5, 0.5, 0.39, wood, c, bev=0.01)
# quilt blanket hanging from under the top to the floor on all four sides
tk.soft('blanket_front', -0.52, -0.56, 0.02, 0.52, -0.48, 0.37, quilt, c, r=0.02, puff=0.02)
tk.soft('blanket_back', -0.52, 0.48, 0.02, 0.52, 0.56, 0.37, quilt, c, r=0.02, puff=0.02)
tk.soft('blanket_left', -0.56, -0.52, 0.02, -0.48, 0.52, 0.37, quilt, c, r=0.02, puff=0.02)
tk.soft('blanket_right', 0.48, -0.52, 0.02, 0.56, 0.52, 0.37, quilt, c, r=0.02, puff=0.02)
# the blanket's folded hem, a darker band along the front, just under the top
tk.soft('blanket_hem', -0.5, -0.57, 0.33, 0.5, -0.49, 0.36, quilt_dark, c, r=0.02, puff=0.01)

K.finish()
