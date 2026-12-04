import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
import _plantkit as P
tk = K.start('plant_cactus_set')
M = tk.mat
c = tk.col('item')
pot_a = M('ceramic_pink', '#F4B6C2', rough=0.4, paint=0.03)
pot_b = M('ceramic_mint', '#B8E3D3', rough=0.4, paint=0.03)
pot_c = M('ceramic_lilac', '#CDB8E8', rough=0.4, paint=0.03)
soil = M('plant_soil', '#6B5444', paint=0.08, scale=8)
cact = M('plant_cactus_green', '#7FBF8A', rough=0.6, paint=0.05, scale=4)
spine = M('plant_spine_cream', '#F7F0D8', rough=0.5, paint=0.02)
rnd = P.rnd(5)


def cactus(x, y, z0, h, r, arms=0):
    parts = []
    body = [(0, 0), (r * 0.9, 0), (r, h * 0.12), (r, h * 0.85), (r * 0.82, h), (0, h)]
    parts.append(tk.lathe('cactus_body', body, (x, y, z0), cact, c, segs=40, pleats=(9, 0.07), resample=4))
    for k in range(9):          # spines in rows around the ribs
        for row in (0.3, 0.6, 0.85):
            a = k * 2 * math.pi / 9 + row
            zz = z0 + h * row
            px, py = x + math.cos(a) * r * 1.02, y + math.sin(a) * r * 1.02
            parts.append(tk.rod('spine', (px, py, zz), (px + math.cos(a) * 0.012, py + math.sin(a) * 0.012, zz + 0.004),
                                0.0016, spine, c, segs=4))
    for i in range(arms):
        side = 1 if i % 2 == 0 else -1
        zp = z0 + h * (0.4 + 0.2 * i)
        ax = x + side * (r + 0.005)
        arm = tk.lathe('cactus_arm', [(0, 0), (r * 0.7, 0), (r * 0.72, 0.02), (r * 0.7, h * 0.5), (r * 0.66, h * 0.6), (0, h * 0.6)],
                       (ax, y, zp), cact, c, segs=30, pleats=(7, 0.06), resample=3)
        tk.rot(arm, ry=side * -48, pivot=(ax, y, zp))
        parts.append(arm)
    return parts


parts = []
for (x, y, R, H, mat, body_h, body_r, arms) in [
        (-0.09, 0.0, 0.06, 0.07, pot_a, 0.2, 0.035, 2),
        (0.1, -0.02, 0.055, 0.065, pot_b, 0.15, 0.03, 1),
        (0.0, 0.1, 0.05, 0.06, pot_c, 0.1, 0.028, 0)]:
    p, s, top = P.pot('pot_cactus', x, y, R, H, mat, soil, c)
    parts += [p, s]
    parts += cactus(x, y, top - 0.01, body_h, body_r, arms)
M_obj = P.gather('plant_cactus_set')
K.finish()
