import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('plush_bear')
M = tk.mat
c = tk.col('item')

fur = M('fabric_plush_bear', '#C79A6E', rough=1.0, paint=0.05, scale=14)
belly = M('fabric_plush_bear_belly', '#F3DEC4', rough=1.0, paint=0.04, scale=14)
inner = M('fabric_plush_bear_inner', '#E7B9A3', rough=1.0, paint=0.04, scale=14)
eye = M('plastic_bear_eye', '#2B2230', rough=0.3, paint=0.02, scale=4)
nose = M('plastic_bear_nose', '#3A2D33', rough=0.3, paint=0.02, scale=4)
bow = M('fabric_bear_bow', '#F4A6BA', rough=1.0, paint=0.05, scale=12)

# seated body, pear shaped and plump
tk.blob('bear_body', (0, 0, 0.13), (0.12, 0.105, 0.13), fur, c, segs=20, rings=14)
tk.blob('bear_belly', (0, -0.075, 0.13), (0.075, 0.03, 0.085), belly, c, segs=18, rings=12)
# legs and feet, flat pads on the front
for s in (-1, 1):
    tk.blob('bear_leg', (s * 0.075, -0.05, 0.04), (0.052, 0.07, 0.04), fur, c, segs=16, rings=10)
    tk.blob('bear_foot', (s * 0.075, -0.1, 0.022), (0.04, 0.028, 0.022), belly, c, segs=14, rings=8)
    tk.blob('bear_pad', (s * 0.075, -0.124, 0.02), (0.02, 0.006, 0.014), inner, c, segs=10, rings=6)
# arms at the sides
for s in (-1, 1):
    tk.blob('bear_arm', (s * 0.142, -0.02, 0.15), (0.038, 0.05, 0.085), fur, c, segs=14, rings=10, rz=-s * 12)
    tk.blob('bear_paw', (s * 0.15, -0.05, 0.075), (0.03, 0.03, 0.03), belly, c, segs=12, rings=8)
# head, with a muzzle, ears and a bow
tk.blob('bear_head', (0, 0, 0.31), (0.115, 0.1, 0.105), fur, c, segs=24, rings=16)
tk.blob('bear_muzzle', (0, -0.085, 0.285), (0.05, 0.036, 0.04), belly, c, segs=16, rings=10)
tk.blob('bear_nose', (0, -0.12, 0.3), (0.017, 0.011, 0.013), nose, c, segs=10, rings=6)
for s in (-1, 1):
    tk.blob('bear_ear', (s * 0.085, 0.0, 0.4), (0.04, 0.032, 0.04), fur, c, segs=14, rings=10)
    tk.blob('bear_ear_in', (s * 0.085, -0.02, 0.405), (0.022, 0.015, 0.022), inner, c, segs=10, rings=6)
    tk.blob('bear_eye', (s * 0.04, -0.092, 0.335), (0.013, 0.01, 0.014), eye, c, segs=10, rings=6)
    tk.blob('bear_cheek', (s * 0.07, -0.08, 0.292), (0.018, 0.01, 0.012), inner, c, segs=10, rings=6)
# a little bow at the neck
tk.blob('bear_bow_l', (-0.03, -0.1, 0.245), (0.026, 0.01, 0.018), bow, c, segs=12, rings=8, rz=-25)
tk.blob('bear_bow_r', (0.03, -0.1, 0.245), (0.026, 0.01, 0.018), bow, c, segs=12, rings=8, rz=25)
tk.blob('bear_bow_knot', (0, -0.105, 0.245), (0.013, 0.01, 0.013), bow, c, segs=10, rings=6)
# a tummy stitch
tk.tube_path('bear_stitch', [(0, -0.102, 0.11), (0, -0.104, 0.13), (0, -0.102, 0.15)], 0.0022, eye, c, segs=4)

K.finish()
