import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('plush_cat')
M = tk.mat
c = tk.col('item')

fur = M('fabric_plush_cat', '#F2C48F', rough=1.0, paint=0.05, scale=14)
stripe = M('fabric_plush_cat_stripe', '#D9A46C', rough=1.0, paint=0.04, scale=14)
belly = M('fabric_plush_cat_belly', '#FBEBD3', rough=1.0, paint=0.03, scale=14)
inner = M('fabric_plush_cat_inner', '#F3A7B5', rough=1.0, paint=0.04, scale=14)
eye = M('plastic_cat_eye', '#3A8E7A', rough=0.3, paint=0.02, scale=4)
nose = M('plastic_cat_nose', '#EE8DA0', rough=0.3, paint=0.02, scale=4)
whisker = M('fabric_cat_whisker', '#4A3D42', rough=1.0, paint=0.02, scale=4)

# sitting body, a soft pear
tk.blob('cat_body', (0, 0, 0.12), (0.095, 0.09, 0.12), fur, c, segs=20, rings=14)
tk.blob('cat_belly', (0, -0.06, 0.12), (0.06, 0.03, 0.08), belly, c, segs=16, rings=10)
for s in (-1, 1):
    tk.blob('cat_paw', (s * 0.05, -0.085, 0.03), (0.032, 0.028, 0.025), belly, c, segs=14, rings=8)
# tail curling round the side
tk.tube_path('cat_tail', [(0.06, 0.06, 0.02), (0.11, 0.08, 0.03), (0.13, 0.05, 0.08), (0.11, 0.0, 0.13), (0.09, -0.03, 0.16)],
             [0.024, 0.024, 0.022, 0.02, 0.018], fur, c, segs=10)
# head
tk.blob('cat_head', (0, 0, 0.28), (0.1, 0.09, 0.09), fur, c, segs=22, rings=14)
tk.blob('cat_stripe', (0, -0.085, 0.36), (0.015, 0.008, 0.022), stripe, c, segs=10, rings=6)
# pointed ears, with pink insides
for s in (-1, 1):
    tk.cyl('cat_ear', s * 0.06, 0.0, 0.34, 0.43, 0.045, 0.006, fur, c, segs=16)
    tk.cyl('cat_ear_in', s * 0.06, -0.01, 0.345, 0.41, 0.025, 0.004, inner, c, segs=12)
    tk.blob('cat_eye', (s * 0.038, -0.082, 0.295), (0.014, 0.01, 0.015), eye, c, segs=10, rings=6)
    tk.blob('cat_cheek', (s * 0.06, -0.075, 0.262), (0.02, 0.01, 0.014), belly, c, segs=10, rings=6)
    for k in range(3):
        y = 0.24 - k * 0.012
        tk.rod('cat_whisker', (s * 0.02, -0.09, 0.26), (s * 0.1, -0.09 - 0.005 * k, 0.26 + 0.01 * (k - 1)), 0.0014, whisker, c, segs=4)
tk.blob('cat_nose', (0, -0.094, 0.27), (0.013, 0.009, 0.009), nose, c, segs=10, rings=6)
tk.blob('cat_mouth', (0, -0.09, 0.257), (0.02, 0.006, 0.007), whisker, c, segs=8, rings=5)

K.finish()
