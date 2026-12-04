import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('jewellery_box')
M = tk.mat
c = tk.col('item')

wood = M('wood_jewel_box', '#C48A6A', rough=0.4, paint=0.05, scale=6)
velvet = M('fabric_jewel_velvet', '#8FB5D8', rough=1.0, paint=0.05, scale=12)
gold = M('metal_jewel_gold', '#E0B86A', rough=0.25, paint=0.03, scale=10)
pearl = M('ceramic_jewel_pearl', '#FFF7EE', rough=0.2, paint=0.02, scale=6)

W, D, H = 0.2, 0.13, 0.07
# the base: a wooden box with a velvet lining visible inside
tk.box('jbox_base', -W / 2, -D / 2, 0.0, W / 2, D / 2, H, wood, c, bevel=0.008, segs=3)
tk.box('jbox_lining', -W / 2 + 0.012, -D / 2 + 0.012, H - 0.005, W / 2 - 0.012, D / 2 - 0.012, H + 0.004, velvet, c, bevel=0.002, segs=2)
# the lid, opened up and back on its hinge at the rear edge
lid = tk.box('jbox_lid', -W / 2, -D / 2, H, W / 2, D / 2, H + 0.018, wood, c, bevel=0.008, segs=3)
tk.box('jbox_lid_inset', -W / 2 + 0.012, -D / 2 + 0.012, H + 0.018, W / 2 - 0.012, D / 2 - 0.012, H + 0.02, velvet, c, bevel=0.002, segs=2)
tk.rot(lid, rx=-68, pivot=(0, D / 2, H))
tk.rot(c.objects.get('jbox_lid_inset'), rx=-68, pivot=(0, D / 2, H))
# hinge barrels along the back edge
tk.rod('hinge', (-W / 2 + 0.01, D / 2 + 0.003, H), (W / 2 - 0.01, D / 2 + 0.003, H), 0.0035, gold, c, segs=8)
# the lock plate on the front
tk.box('lock_plate', -0.016, -D / 2 - 0.002, H * 0.45, 0.016, -D / 2, H * 0.75, gold, c, bevel=0.002, segs=2)
tk.blob('lock_knob', (0, -D / 2 - 0.006, H * 0.6), (0.006, 0.004, 0.006), pearl, c, segs=10, rings=6)
# a pearl necklace draped over the velvet
pts = []
for i in range(24):
    t = 2 * math.pi * i / 24
    pts.append((math.cos(t) * 0.04, -0.01 + math.sin(t) * 0.012, H + 0.006))
tk.tube_path('necklace', pts, 0.0028, pearl, c, segs=6, closed=True)

K.finish()
