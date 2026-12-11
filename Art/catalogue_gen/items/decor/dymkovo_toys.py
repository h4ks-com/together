import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('dymkovo_toys')
M = tk.mat
c = tk.col('item')

# Dymkovo clay toys from Vyatka: modelled in clay, whitewashed with chalk and painted in bright tempera with
# circles, dots, stripes and checks, touches of gold leaf: a lady (barynya) in a huge bell skirt, a little
# jacket, a tall kokoshnik and a muff; a dappled horse with a curled mane; and a proud goose. Each can be
# picked up.
white = M('ceramic_dymkovo_white', '#F6F4EE', rough=0.6, paint=0.04, scale=5)
red = M('paint_dymkovo_red', '#D8202A', rough=0.5, paint=0.03)
orange = M('paint_dymkovo_orange', '#F07A1E', rough=0.5, paint=0.03)
yellow = M('paint_dymkovo_yellow', '#F6C82A', rough=0.5, paint=0.03)
blue = M('paint_dymkovo_blue', '#2A5AD0', rough=0.5, paint=0.03)
green = M('paint_dymkovo_green', '#2E9A3A', rough=0.5, paint=0.03)
crimson = M('paint_dymkovo_crimson', '#B0205A', rough=0.5, paint=0.03)
gold = M('paint_gold_leaf', '#E9BE4C', rough=0.3, paint=0.03)
black = M('paint_dymkovo_black', '#141210', rough=0.5, paint=0.02)
skin = M('paint_dymkovo_face', '#F8E6D6', rough=0.5, paint=0.03)

# the lady
lx = -0.1
sk = [(0.0, 0.0), (0.06, 0.0), (0.062, 0.01), (0.05, 0.06), (0.035, 0.1), (0.022, 0.11)]
lady = [tk.lathe('skirt', sk + [(0.0, 0.11)], (lx, 0, 0), white, c, segs=28, resample=3)]
sr = W.radius_fn(sk)
for row, (z, m, n) in enumerate(((0.012, blue, 12), (0.035, red, 10), (0.058, green, 9), (0.08, crimson, 7))):
    for k in range(n):
        a = 2 * math.pi * (k + 0.5 * row) / n
        lady.append(W.on_turned('skirt_dot', sr, (lx, 0, 0), a, z, [('disc', 0, 0, 0.008, 0.008, m), ('disc', 0, 0, 0.003, 0.003, yellow), ('disc', 0, 0, 0.0012, 0.0012, gold)]))
lady.append(tk.arc('hem', (lx, 0, 0.004), 0.061, 0, 360, 0.002, red, c, plane='xy', steps=28, segs=3))
lady.append(tk.blob('jacket', (lx, 0, 0.125), (0.026, 0.022, 0.025), orange, c, segs=12, rings=8))
lady.append(tk.blob('muff', (lx, -0.024, 0.11), (0.02, 0.01, 0.012), yellow, c, segs=10, rings=6))
lady.append(tk.blob('head', (lx, 0, 0.162), (0.016, 0.015, 0.018), skin, c, segs=12, rings=8))
lady.append(W.flat('face', (lx, -0.0155, 0.162), (1, 0, 0), (0, 0, 1), [('disc', -0.005, 0.003, 0.0018, 0.0018, black), ('disc', 0.005, 0.003, 0.0018, 0.0018, black), ('disc', 0, -0.006, 0.003, 0.0015, red), ('disc', -0.008, -0.003, 0.003, 0.003, red), ('disc', 0.008, -0.003, 0.003, 0.003, red)], c))
lady.append(tk.lathe('kokoshnik', [(0.0, 0.0), (0.02, 0.0), (0.024, 0.02), (0.02, 0.035), (0.0, 0.038)], (lx, 0.004, 0.172), red, c, segs=16, resample=2))
lady.append(W.flat('kokoshnik_gold', (lx, -0.0186, 0.19), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.012, 0.012, gold), ('disc', 0, 0, 0.006, 0.006, yellow)], c))
K.piece('lady', lady)
# the horse
hx = 0.04
hs = [tk.blob('horse_body', (hx, 0, 0.075), (0.045, 0.02, 0.022), white, c, segs=14, rings=8)]
for sx in (-1, 1):
    for sy in (-1, 1):
        hs.append(tk.lathe('horse_leg', [(0.0, 0.0), (0.009, 0.0), (0.007, 0.06), (0.0, 0.062)], (hx + sx * 0.03, sy * 0.012, 0.0), white, c, segs=10, resample=1))
        hs.append(tk.arc('hoof', (hx + sx * 0.03, sy * 0.012, 0.005), 0.0085, 0, 360, 0.002, red, c, plane='xy', steps=10, segs=3))
hs.append(tk.tube_path('horse_neck', [(hx + 0.035, 0, 0.085), (hx + 0.05, 0, 0.11), (hx + 0.055, 0, 0.125)], [0.013, 0.011, 0.01], white, c, segs=10))
hs.append(tk.blob('horse_head', (hx + 0.065, 0, 0.125), (0.016, 0.01, 0.01), white, c, segs=10, rings=6))
hs.append(tk.tube_path('horse_mane', [(hx + 0.045, 0, 0.13), (hx + 0.035, 0, 0.115), (hx + 0.03, 0, 0.098)], 0.006, orange, c, segs=8))
hs.append(tk.tube_path('horse_tail', [(hx - 0.045, 0, 0.08), (hx - 0.06, 0, 0.07), (hx - 0.06, 0, 0.045)], 0.005, orange, c, segs=8))
for k in range(8):
    a = 2 * math.pi * k / 8
    for s in (-1, 1):
        hs.append(W.flat('dapple', (hx - 0.03 + k * 0.009, s * 0.0205, 0.075 + 0.008 * math.sin(a * 2)), (1, 0, 0) if s < 0 else (-1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.0045, 0.0045, [blue, red, green, yellow][k % 4]), ('disc', 0, 0, 0.0015, 0.0015, gold)], c))
hs.append(W.flat('saddle', (hx, 0, 0.0975), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.03, 0.04, crimson), ('rect', 0, 0, 0.03, 0.004, gold)], c))
K.piece('horse', hs)
# the goose
gx = 0.15
gs = [tk.blob('goose_body', (gx, 0, 0.04), (0.04, 0.026, 0.028), white, c, segs=14, rings=8)]
gs.append(tk.tube_path('goose_neck', [(gx - 0.025, 0, 0.055), (gx - 0.04, 0, 0.09), (gx - 0.035, 0, 0.12)], [0.012, 0.009, 0.008], white, c, segs=10))
gs.append(tk.blob('goose_head', (gx - 0.038, 0, 0.125), (0.012, 0.01, 0.01), white, c, segs=10, rings=6))
gs.append(tk.lathe('goose_beak', [(0.0, 0.0), (0.005, 0.0), (0.0, 0.018)], (gx - 0.048, 0, 0.124), orange, c, segs=8, axis='x', resample=0))
tk.rot(gs[-1], rz=180, pivot=(gx - 0.048, 0, 0.124))
gs.append(tk.lathe('goose_stand', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.014), (0.0, 0.014)], (gx, 0, 0.0), green, c, segs=20, resample=0))
for s in (-1, 1):
    for k in range(5):
        gs.append(W.flat('goose_wing', (gx + 0.01 - k * 0.006, s * 0.0262, 0.045 + k * 0.002), (1, 0, 0) if s < 0 else (-1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.012 - k * 0.0015, 0.004, [red, blue, yellow][k % 3])], c))
    gs.append(W.flat('goose_eye', (gx - 0.04, s * 0.0102, 0.128), (1, 0, 0) if s < 0 else (-1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.0018, 0.0018, black)], c))
K.piece('goose', gs)
tk.join([W.floor_anchor('anchor', white)], 'dymkovo_toys')
K.finish()
