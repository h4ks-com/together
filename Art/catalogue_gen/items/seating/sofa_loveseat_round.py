import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('sofa_loveseat_round')
M = tk.mat
c = tk.col('item')

boucle = M('fabric_boucle_cream', '#F2E4CF', paint=0.09, scale=10)
boucle_dk = M('fabric_boucle_shadow', '#E4D2B8', paint=0.08, scale=10)
wood = M('wood_pale', '#E8C9A8', rough=0.6, paint=0.03, scale=3)
parts = []

# a rounded pill-shaped body in plan, so the front curves round at both ends
parts.append(tk.loft('body', [((0, 0, 0.14), 0.72, 0.42), ((0, 0, 0.28), 0.76, 0.44), ((0, 0, 0.4), 0.74, 0.43)],
                     boucle, c, n=48, p=2.2))
# curved back: a tall soft band across the rear half
parts.append(tk.soft('back', -0.6, 0.06, 0.34, 0.6, 0.36, 0.86, boucle, c, r=0.16, puff=0.06, cuts=9))
# rounded arm ends, each a short pill rising to the back
for s in (-1, 1):
    x = s * 0.6
    parts.append(tk.loft('arm', [((x, 0, 0.14), 0.16, 0.42), ((x, 0, 0.5), 0.18, 0.44), ((x, 0, 0.66), 0.17, 0.4)],
                         boucle, c, n=32, p=2.0))
# two seat cushions, puffy, one each side of centre
for x0, x1 in ((-0.56, -0.02), (0.02, 0.56)):
    parts.append(tk.soft('seat', x0, -0.36, 0.4, x1, 0.2, 0.52, boucle, c, r=0.09, puff=0.05, cuts=9))
# knitted-look ridges: soft flat bands on the seat front
for x0, x1 in ((-0.56, -0.02), (0.02, 0.56)):
    parts.append(tk.soft('ridge', x0 + 0.02, -0.4, 0.5, x1 - 0.02, -0.34, 0.55, boucle_dk, c, r=0.02, puff=0.01, cuts=5))
# small pale wooden feet
foot = [(0.0, 0.0), (0.018, 0.0), (0.02, 0.008), (0.014, 0.026), (0.016, 0.04), (0.0, 0.045)]
for x in (-0.5, 0.5):
    parts.append(tk.lathe('foot', foot, (x, -0.22, 0.0), wood, c, segs=14, resample=3))
    parts.append(tk.lathe('foot', foot, (x, 0.3, 0.0), wood, c, segs=14, resample=3))

tk.join(parts, 'sofa_loveseat_round')
K.finish()
