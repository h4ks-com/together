import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('matryoshka')
M = tk.mat
c = tk.col('item')

# A set of five Semyonov-style matryoshkas standing in a row from big to small: each turned in lime wood and
# lacquered: a red headscarf (with white polka dots on the biggest), a yellow-and-red sarafan, a white apron
# painted with a big red rose bouquet and green leaves, a round pale face with rosy cheeks, blue eyes, little red
# mouth and a fringe of brown hair under the scarf. Each doll can be picked up.
lac = lambda n, h: M(n, h, rough=0.18, paint=0.04, scale=5)
scarf = lac('paint_matr_scarf_red', '#C8202A')
scarf2 = lac('paint_matr_scarf_blue', '#2A4E9E')
dress = lac('paint_matr_dress_yellow', '#F2B62A')
apron = lac('paint_matr_apron', '#F6F0E2')
face = lac('paint_matr_face', '#F6DCC4')
hair = lac('paint_matr_hair', '#6E3A1E')
red = lac('paint_matr_rose', '#D02830')
green = lac('paint_matr_leaf', '#2E8A3A')
eye = lac('paint_matr_eye', '#2A5AAE')
dark = lac('paint_matr_line', '#1E1A18')
cheek = lac('paint_matr_cheek', '#F08A8A')
white = lac('paint_matr_white', '#FFFFFF')

# a matryoshka profile at unit height: wide base, waist, round head
P = [(0.0, 0.0), (0.27, 0.0), (0.32, 0.06), (0.35, 0.25), (0.3, 0.48), (0.22, 0.6), (0.24, 0.7), (0.25, 0.8), (0.2, 0.92), (0.1, 0.985), (0.0, 1.0)]
sizes = [0.22, 0.175, 0.14, 0.11, 0.08]
x = -0.2
for k, h in enumerate(sizes):
    w = h * 0.36
    x += w + 0.012
    prof = [(r * h, z * h) for r, z in P]
    r_at = W.radius_fn(prof)
    d = [tk.lathe('body', prof, (x, 0, 0), scarf if k % 2 == 0 else scarf2, c, segs=32, resample=3)]
    # sarafan band (lower body), facing -y
    a = -math.pi / 2
    d.append(W.on_turned('dress', r_at, (x, 0, 0), a, 0.3 * h, [('disc', 0, 0, 0.3 * h, 0.28 * h, dress)]))
    sh = [('disc', 0, 0, 0.18 * h, 0.22 * h, apron)]
    sh += W.flower_flat(0, 0.02 * h, 0.07 * h, red, dress, n=7)
    sh += [('disc', -0.08 * h, -0.06 * h, 0.05 * h, 0.022 * h, green), ('disc', 0.08 * h, -0.06 * h, 0.05 * h, 0.022 * h, green)]
    sh += W.flower_flat(-0.07 * h, 0.1 * h, 0.035 * h, red, dress, n=5) + W.flower_flat(0.07 * h, 0.1 * h, 0.035 * h, red, dress, n=5)
    d.append(W.on_turned('apron', r_at, (x, 0, 0), a, 0.3 * h, sh, step=0.0002))
    # face
    fz = 0.75 * h
    fs = [('disc', 0, 0, 0.15 * h, 0.13 * h, face), ('disc', 0, 0.1 * h, 0.14 * h, 0.04 * h, hair, 0, 180)]
    fs += [('disc', -0.045 * h, 0.015 * h, 0.018 * h, 0.012 * h, eye), ('disc', 0.045 * h, 0.015 * h, 0.018 * h, 0.012 * h, eye)]
    fs += [('disc', -0.045 * h, 0.017 * h, 0.006 * h, 0.006 * h, dark), ('disc', 0.045 * h, 0.017 * h, 0.006 * h, 0.006 * h, dark)]
    fs += [('disc', -0.07 * h, -0.035 * h, 0.025 * h, 0.02 * h, cheek), ('disc', 0.07 * h, -0.035 * h, 0.025 * h, 0.02 * h, cheek)]
    fs += [('disc', 0, -0.06 * h, 0.02 * h, 0.009 * h, red)]
    d.append(W.on_turned('face', r_at, (x, 0, 0), a, fz, fs, step=0.0002))
    # scarf knot and polka dots on the biggest
    d.append(W.on_turned('knot', r_at, (x, 0, 0), a, 0.58 * h, [('disc', 0, 0, 0.05 * h, 0.03 * h, scarf if k % 2 == 0 else scarf2)]))
    if k == 0:
        for j in range(18):
            aa = 2 * math.pi * j / 18
            if abs(math.sin(aa) + 1) < 0.5:
                continue
            d.append(W.on_turned('dot', r_at, (x, 0, 0), aa, (0.72 + 0.1 * (j % 2)) * h, [('disc', 0, 0, 0.012 * h, 0.012 * h, white)]))
    # the seam line where she opens
    d.append(tk.arc('seam', (x, 0, 0.5 * h), r_at(0.5 * h) + 0.0004, 0, 360, 0.0004, dark, c, plane='xy', steps=32, segs=3))
    K.piece('doll_%d' % (k + 1), d)
    x += w
tk.join([W.floor_anchor('anchor', apron)], 'matryoshka')
K.finish()
