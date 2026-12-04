import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('cake_stand')
M = tk.mat
c = tk.col('item')

ceramic = M('ceramic_cream', '#F6F0E8', rough=0.3, paint=0.03)
pink = M('paint_pink', '#FFC4D6', rough=0.6, paint=0.04)
sponge = M('paint_cream', '#F6E7CF', rough=0.7, paint=0.04)
red = M('fruit_red', '#F2545B', paint=0.05)
gold = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
green = M('plant_leaf', '#8DBE8A', rough=0.6, paint=0.05)

parts = []
# turned stand: foot, slender stem with a knop, flat plate
parts.append(tk.lathe('foot', [(0.0, 0.0), (0.08, 0.0), (0.09, 0.01), (0.075, 0.022), (0.04, 0.03), (0.0, 0.032)], (0, 0, 0), ceramic, c, segs=40))
parts.append(tk.lathe('stem', [(0.0, 0.03), (0.02, 0.03), (0.014, 0.07), (0.022, 0.1), (0.012, 0.125), (0.024, 0.14), (0.0, 0.15)],
                      (0, 0, 0), ceramic, c, segs=24))
parts.append(tk.lathe('plate', [(0.0, 0.15), (0.12, 0.15), (0.135, 0.158), (0.14, 0.165), (0.13, 0.17), (0.0, 0.172)],
                      (0, 0, 0), ceramic, c, segs=48))
# gold rim on the plate
parts.append(tk.lathe('gilt', [(0.134, 0.163), (0.14, 0.166), (0.136, 0.17), (0.13, 0.168)], (0, 0, 0), gold, c, segs=48, resample=0, closed=True))
# sponge cake, then pink frosting and a top layer
parts.append(tk.lathe('sponge', [(0.0, 0.17), (0.1, 0.17), (0.102, 0.2), (0.1, 0.23), (0.0, 0.235)], (0, 0, 0), sponge, c, segs=40))
parts.append(tk.lathe('frosting', [(0.0, 0.235), (0.11, 0.235), (0.108, 0.245), (0.09, 0.26), (0.06, 0.262), (0.0, 0.264)],
                      (0, 0, 0), pink, c, segs=40))
# frosting drips down the side
for a in (20, 80, 140, 200, 260, 320):
    r = math.radians(a)
    parts.append(tk.blob('drip', (0.1 * math.cos(r), 0.1 * math.sin(r), 0.225), (0.012, 0.012, 0.02), pink, c, segs=10, rings=6))
# strawberries on top and a leaf
for a in (0, 90, 180, 270):
    r = math.radians(a + 45)
    parts.append(tk.blob('berry', (0.06 * math.cos(r), 0.06 * math.sin(r), 0.29), (0.024, 0.024, 0.03), red, c, segs=12, rings=8))
    parts.append(tk.blob('leaf', (0.06 * math.cos(r), 0.06 * math.sin(r), 0.315), (0.012, 0.006, 0.006), green, c, rz=a, segs=8, rings=6))
parts.append(tk.blob('centre_berry', (0.0, 0.0, 0.29), (0.03, 0.03, 0.035), red, c, segs=12, rings=8))

tk.join(parts, 'cake_stand')
K.finish()
