import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('mailbox')
M = tk.mat
c = tk.col('item')
box_m = M('paint_mailbox_blue', '#8FB8E8', rough=0.45, paint=0.04)
post = M('wood_mailbox_post', '#B98C5E', rough=0.7, paint=0.05, scale=5)
dark = M('metal_mailbox_slot', '#3A3D46', rough=0.4, paint=0.02)
flag = M('paint_mailbox_flag', '#F26B6B', rough=0.45, paint=0.03)
chrome = M('metal_mailbox_brass', '#D9B36A', rough=0.35, paint=0.02)
parts = []
# post, with a small base plate
parts.append(tk.cyl('post', 0, 0, 0.0, 0.95, 0.035, 0.03, post, c, segs=14))
parts.append(tk.box('post_plate', -0.1, -0.1, 0.0, 0.1, 0.1, 0.03, post, c, bevel=0.01, segs=2))
# body: a box with a rounded barrel top
parts.append(tk.box('body', -0.18, -0.11, 0.92, 0.18, 0.11, 1.1, box_m, c, bevel=0.015, segs=3))
parts.append(tk.lathe('barrel', [(0.0, 0.0), (0.11, 0.0), (0.12, 0.02), (0.12, 0.34), (0.11, 0.36), (0.0, 0.36)],
                      (-0.18, 0, 1.1 - 0.0), box_m, c, segs=40, axis='x'))
# letter slot and door hinge, flag on the side, a small brass nameplate
parts.append(tk.box('slot', -0.12, -0.125, 1.1, 0.12, -0.13, 1.13, dark, c, bevel=0.004, segs=2))
parts.append(tk.box('hinge', -0.14, -0.125, 1.12, 0.14, -0.14, 1.14, chrome, c, bevel=0.004, segs=2))
parts.append(tk.box('flag_pole', 0.18, 0.0, 1.0, 0.2, 0.02, 1.07, dark, c, bevel=0.0, segs=1))
parts.append(tk.box('flag', 0.2, 0.0, 1.05, 0.2, 0.02, 1.2, flag, c, bevel=0.006, segs=2))
parts.append(tk.box('nameplate', -0.07, -0.125, 0.96, 0.07, -0.13, 1.0, chrome, c, bevel=0.004, segs=2))
K.finish()
