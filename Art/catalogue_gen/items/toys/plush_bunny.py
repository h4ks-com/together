import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('plush_bunny')
M = tk.mat
c = tk.col('item')

fur = M('fabric_plush_bunny', '#F7EEE6', rough=1.0, paint=0.04, scale=14)
inner = M('fabric_plush_bunny_inner', '#F6B8C6', rough=1.0, paint=0.04, scale=14)
eye = M('plastic_bunny_eye', '#2B2230', rough=0.3, paint=0.02, scale=4)
nose = M('plastic_bunny_nose', '#F08FA6', rough=0.3, paint=0.02, scale=4)
ribbon = M('fabric_bunny_ribbon', '#A9D8F0', rough=1.0, paint=0.05, scale=12)

# seated, round and soft
tk.blob('bunny_body', (0, 0, 0.12), (0.1, 0.095, 0.12), fur, c, segs=20, rings=14)
for s in (-1, 1):
    tk.blob('bunny_foot', (s * 0.06, -0.07, 0.03), (0.045, 0.06, 0.03), fur, c, segs=16, rings=10)
    tk.blob('bunny_arm', (s * 0.095, -0.02, 0.14), (0.03, 0.035, 0.07), fur, c, segs=14, rings=10, rz=-s * 10)
tk.blob('bunny_tail', (0, 0.09, 0.09), (0.035, 0.035, 0.035), fur, c, segs=14, rings=10)
# head
tk.blob('bunny_head', (0, 0, 0.27), (0.095, 0.09, 0.09), fur, c, segs=22, rings=14)
# long ears, tipped a little apart, with pink insides
for s in (-1, 1):
    tk.blob('bunny_ear', (s * 0.04, 0.0, 0.4), (0.03, 0.018, 0.11), fur, c, segs=14, rings=12, rz=-s * 10)
    tk.blob('bunny_ear_in', (s * 0.04, -0.008, 0.4), (0.016, 0.006, 0.08), inner, c, segs=10, rings=8, rz=-s * 10)
    tk.blob('bunny_eye', (s * 0.035, -0.078, 0.285), (0.011, 0.009, 0.012), eye, c, segs=10, rings=6)
    tk.blob('bunny_cheek', (s * 0.05, -0.07, 0.25), (0.016, 0.01, 0.012), inner, c, segs=10, rings=6)
# muzzle and nose
tk.blob('bunny_muzzle', (0, -0.07, 0.25), (0.035, 0.03, 0.03), fur, c, segs=14, rings=10)
tk.blob('bunny_nose', (0, -0.1, 0.262), (0.012, 0.009, 0.009), nose, c, segs=10, rings=6)
# a ribbon bow round the neck
tk.blob('bunny_ribbon_l', (-0.03, -0.085, 0.2), (0.02, 0.008, 0.013), ribbon, c, segs=10, rings=6, rz=-20)
tk.blob('bunny_ribbon_r', (0.03, -0.085, 0.2), (0.02, 0.008, 0.013), ribbon, c, segs=10, rings=6, rz=20)
tk.blob('bunny_ribbon_k', (0, -0.09, 0.2), (0.01, 0.008, 0.01), ribbon, c, segs=8, rings=6)

K.finish()
