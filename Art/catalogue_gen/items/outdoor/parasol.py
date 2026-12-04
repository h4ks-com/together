import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('parasol')
M = tk.mat
c = tk.col('item')
canopy = M('fabric_parasol_pink', '#F6A6B8', rough=0.9, paint=0.05, scale=6)
canopy2 = M('fabric_parasol_cream', '#FFF1DC', rough=0.9, paint=0.05, scale=6)
pole = M('wood_parasol_pole', '#B98A5E', rough=0.6, paint=0.05, scale=4)
metal = M('metal_parasol_brass', '#D9B36A', rough=0.4, paint=0.03)
stand = M('stone_parasol_base', '#C9C3BA', rough=0.8, paint=0.04, scale=4)
parts = []
# weighted base: a turned disc with a socket for the pole
parts.append(tk.lathe('base', [(0.0, 0.0), (0.26, 0.0), (0.28, 0.02), (0.27, 0.08), (0.2, 0.1), (0.0, 0.1)], (0, 0, 0), stand, c, segs=40))
parts.append(tk.cyl('pole', 0, 0, 0.1, 2.14, 0.026, 0.02, pole, c, segs=14))
parts.append(tk.blob('finial', (0, 0, 2.2), (0.04, 0.04, 0.05), metal, c, segs=12, rings=8))
parts.append(tk.lathe('ferrule', [(0.0, 0.0), (0.035, 0.0), (0.035, 0.05), (0.0, 0.05)], (0, 0, 2.1), metal, c, segs=16, resample=0))
# the canopy: a domed, scalloped shade with a pointed centre, sloping to a scalloped hem
parts.append(tk.lathe('canopy', [(0.0, 0.26), (0.2, 0.25), (0.5, 0.2), (0.85, 0.12), (1.1, 0.04), (1.22, -0.03), (1.25, -0.06)],
                      (0, 0, 2.04), canopy, c, segs=64, pleats=(8, 0.035), resample=4, smooth_angle=20))
# a cream lining under the hem, a little lower and narrower
parts.append(tk.lathe('lining', [(0.0, 0.2), (0.6, 0.15), (1.0, 0.04), (1.1, -0.02), (1.05, -0.02), (0.0, 0.16)],
                      (0, 0, 2.04), canopy2, c, segs=64, pleats=(8, 0.035), resample=0))
parts.append(tk.arc('tilt_arm', (0.0, 0.0, 2.04), 0.05, 0, 90, 0.008, metal, c, plane='xz', steps=6, segs=6))
K.finish()
