import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('frame_wall_round')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#A96E4E', scale=2)
wood_l = M('wood_honey', '#DA9970', scale=2)
photo = M('photo_slot', '#D9D9D9', paint=0.0, rough=0.8)

R = 0.25
cz = 0.25    # centre height, so the disc rests on z = 0
# the ring: a turned moulding, closed round a vertical axis through the centre, facing -y
tk.lathe('ring', [(0.2, -0.035), (0.23, -0.035), (0.245, -0.03), (0.25, -0.02), (0.25, 0.0), (0.245, 0.01), (0.22, 0.012), (0.2, 0.012)],
         (0, 0, cz), wood, c, segs=48, axis='y', closed=True, resample=3)
# inner rebate ring, lighter, so the front reads as a real frame
tk.lathe('rebate', [(0.19, -0.042), (0.205, -0.042), (0.205, -0.034), (0.19, -0.034)],
         (0, 0, cz), wood_l, c, segs=48, axis='y', closed=True, resample=0)
# a small hanging loop on the back, at the top
tk.arc('hook', (0, 0.0, cz + 0.27), 0.02, 0, 360, 0.004, wood_l, c, plane='xz', steps=12, segs=6)

# the picture area: a flat disc quad, facing the front
tk.flat('photo', (0, -0.005, cz), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.19, 0.19, photo)], c)

K.finish()
