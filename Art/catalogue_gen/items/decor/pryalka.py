import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('pryalka')
M = tk.mat
c = tk.col('item')

# A pryalka: the Northern Russian spinning distaff in one piece of wood: a flat seat-board (the donce) the
# spinner sits on, a turned leg rising from it and a broad flat blade (lopaska) at the top where the flax is
# tied, its top cut in little 'heads' (knobs); the blade painted in the Mezen / Northern Dvina style: a red
# ground with a sun rosette, a tree with birds, and a band showing a horse and rider; a bundle of grey flax
# tied to it with a ribbon, a spindle with yarn resting on the seat.
wood = M('wood_birch_pryalka', '#D2B48A', rough=0.5, paint=0.06, scale=4)
red = M('paint_pryalka_red', '#B02A22', rough=0.5, paint=0.05)
yellow = M('paint_pryalka_ochre', '#E0A83A', rough=0.5, paint=0.04)
green = M('paint_pryalka_green', '#2E6A3A', rough=0.5, paint=0.04)
black = M('paint_pryalka_black', '#1E1A18', rough=0.5, paint=0.03)
white = M('paint_pryalka_white', '#F1E9D6', rough=0.5, paint=0.03)
flax = M('fabric_flax', '#B9B2A2', rough=0.95, paint=0.08, scale=8)
ribbon = M('fabric_ribbon_red', '#C8202A', rough=0.6, paint=0.03)
yarn = M('fabric_yarn_grey', '#C9C2B2', rough=0.9, paint=0.05, scale=8)

F = ((1, 0, 0), (0, 0, 1))
parts = [W.bevbox('donce', -0.11, -0.3, 0.0, 0.11, 0.3, 0.04, wood, bevel=0.008, segs=2)]
parts.append(tk.lathe('leg', [(0.0, 0.0), (0.04, 0.0), (0.03, 0.04), (0.035, 0.08), (0.022, 0.12), (0.025, 0.3), (0.035, 0.33), (0.022, 0.36), (0.02, 0.5), (0.0, 0.5)], (0, 0.22, 0.04), wood, c, segs=12, resample=3))
BZ = 0.54
BW, BH = 0.2, 0.36
blade = [(-0.03, 0.0), (0.03, 0.0), (0.06, 0.04), (BW / 2, 0.08), (BW / 2, BH - 0.02)]
for k in range(4):
    x = BW / 2 - (k + 0.5) * BW / 4
    blade += [(x + 0.02, BH - 0.02), (x + 0.018, BH), (x + 0.012, BH + 0.03), (x, BH + 0.04), (x - 0.012, BH + 0.03), (x - 0.018, BH)]
blade += [(-BW / 2, BH - 0.02), (-BW / 2, 0.08), (-0.06, 0.04)]
parts.append(W.slab('lopaska', blade, (0, 0.22 - 0.012, BZ), F[0], F[1], 0.024, wood, bev=0.003))
sh = [('rect', 0, BH / 2 + 0.03, BW - 0.02, BH - 0.08, red)]
# sun rosette
sh += [('disc', 0, BH - 0.06, 0.05, 0.05, yellow), ('disc', 0, BH - 0.06, 0.04, 0.04, red)]
for k in range(12):
    a = 2 * math.pi * k / 12
    sh.append(('disc', math.cos(a) * 0.025, BH - 0.06 + math.sin(a) * 0.025, 0.012, 0.005, yellow))
sh.append(('disc', 0, BH - 0.06, 0.01, 0.01, white))
# tree with birds
sh.append(('rect', 0, BH * 0.45, 0.006, 0.1, black))
for j in range(3):
    sh += [('disc', -0.02, BH * 0.4 + j * 0.025, 0.02, 0.007, green), ('disc', 0.02, BH * 0.4 + j * 0.025, 0.02, 0.007, green)]
for s in (-1, 1):
    sh += [('disc', s * 0.06, BH * 0.45, 0.022, 0.012, black), ('disc', s * 0.045, BH * 0.47, 0.008, 0.008, black), ('disc', s * 0.08, BH * 0.46, 0.012, 0.005, white)]
# horse and rider band
sh += [('rect', 0, 0.12, BW - 0.03, 0.004, yellow), ('rect', 0, 0.06, BW - 0.03, 0.004, yellow)]
sh += [('disc', 0.0, 0.09, 0.03, 0.012, white), ('disc', 0.032, 0.1, 0.01, 0.009, white)]
for lx in (-0.018, -0.008, 0.012, 0.022):
    sh.append(('rect', lx, 0.074, 0.003, 0.018, white))
sh += [('rect', -0.002, 0.105, 0.006, 0.02, black), ('disc', -0.002, 0.12, 0.005, 0.005, black)]
parts.append(W.flat('painting', (0, 0.22 - 0.0122, BZ), F[0], F[1], sh, c, step=0.0002))
# flax bundle tied to the back, top
parts.append(tk.blob('flax', (0, 0.22 + 0.03, BZ + BH * 0.7), (0.06, 0.035, 0.12), flax, c, segs=14, rings=10))
parts.append(tk.arc('flax_ribbon', (0, 0.22 + 0.01, BZ + BH * 0.6), 0.05, 0, 360, 0.004, ribbon, c, plane='xy', steps=16, segs=4))
# spindle with yarn on the seat
sp = [tk.lathe('spindle', [(0.0, 0.0), (0.003, 0.0), (0.006, 0.08), (0.004, 0.25), (0.0, 0.27)], (-0.05, -0.15, 0.06), wood, c, segs=8, axis='y', resample=2)]
sp.append(tk.blob('spindle_yarn', (-0.05, -0.04, 0.06), (0.025, 0.06, 0.025), yarn, c, segs=12, rings=8))
K.piece('spindle', sp)
K.mark('seat', (0, -0.1, 0.04))
tk.join(parts, 'pryalka')
K.finish()
