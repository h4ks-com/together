import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fishbowl')
M = tk.mat
c = tk.col('item')

glass = M('glass_fishbowl', '#DDF1F6', rough=0.05, paint=0.0, scale=4)
water = M('glass_fishbowl_water', '#9AD2E6', rough=0.05, paint=0.02, scale=4)
gravel = M('stone_fishbowl_gravel', '#E9D8C2', rough=0.9, paint=0.05, scale=12)
fish = M('plastic_goldfish_orange', '#F5893A', rough=0.4, paint=0.05, scale=6)
weed = M('plant_fishbowl_weed', '#7FB88A', rough=0.8, paint=0.04, scale=8)

# the bowl wall: a round glass bowl with a thick rim (outer curve up, inner curve down)
outer = [(0.0, 0.0), (0.09, 0.0), (0.13, 0.05), (0.15, 0.12), (0.145, 0.18), (0.13, 0.215)]
inner = [(0.12, 0.215), (0.128, 0.18), (0.135, 0.12), (0.118, 0.05), (0.082, 0.012), (0.0, 0.012)]
tk.lathe('bowl', outer + inner, (0, 0, 0), glass, c, segs=48, resample=3)
# water filling to just under the rim
tk.lathe('water', [(0.0, 0.014), (0.1, 0.014), (0.127, 0.05), (0.14, 0.12), (0.137, 0.19), (0.0, 0.19)],
         (0, 0, 0), water, c, segs=48, resample=0)
# gravel on the base
for k in range(14):
    a = k * 2.399
    r = 0.02 + 0.07 * ((k * 37) % 10) / 10
    tk.blob('gravel%d' % k, (math.cos(a) * r, math.sin(a) * r, 0.02), (0.012, 0.009, 0.007), gravel, c, segs=8, rings=5)
# a weed stem and a goldfish
tk.tube_path('weed', [(-0.06, 0.04, 0.02), (-0.06, 0.04, 0.1), (-0.07, 0.04, 0.16)], 0.004, weed, c, segs=6)
tk.blob('fish_body', (0.02, 0.0, 0.11), (0.028, 0.012, 0.016), fish, c, segs=16, rings=10)
tk.blob('fish_tail', (-0.012, 0.0, 0.11), (0.012, 0.004, 0.014), fish, c, segs=10, rings=6)
tk.blob('fish_fin', (0.02, 0.0, 0.126), (0.012, 0.004, 0.006), fish, c, segs=8, rings=5)

K.finish()
