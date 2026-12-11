import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('samovar')
M = tk.mat
c = tk.col('item')

# A Russian samovar in polished brass: a square base on four scrolled feet, a fluted neck, a vase-shaped urn with
# a chased band, two side handles with black wooden grips, a tap (kran) with a key-shaped turn handle over a drip
# bowl, a domed lid with a knob, and on the crown (konforka) a porcelain teapot painted with roses.
brass = M('metal_brass_samovar', '#CFA548', rough=0.25, paint=0.04, scale=6)
brass_dk = M('metal_brass_chased', '#A9832F', rough=0.3, paint=0.05, scale=6)
ebony = M('wood_samovar_grip', '#1E1512', rough=0.4, paint=0.04, scale=5)
porc = M('ceramic_teapot_white', '#F5F1EA', rough=0.2, paint=0.02, scale=6)
rose = M('ceramic_teapot_rose', '#C8435A', rough=0.25, paint=0.03, scale=6)
leaf = M('ceramic_teapot_leaf', '#4C8A50', rough=0.25, paint=0.03, scale=6)
gold = M('ceramic_teapot_gold', '#D4AA4A', rough=0.3, paint=0.03, scale=6)

parts = []
# base: a stepped square plinth on four scrolled feet
parts.append(W.bevbox('base', -0.085, -0.085, 0.035, 0.085, 0.085, 0.055, brass, bevel=0.006, segs=2))
parts.append(W.bevbox('base_top', -0.07, -0.07, 0.055, 0.07, 0.07, 0.065, brass_dk, bevel=0.004, segs=2))
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(K.sweep('foot', [(sx * 0.07, sy * 0.07, 0.04), (sx * 0.085, sy * 0.085, 0.02), (sx * 0.095, sy * 0.095, 0.006), (sx * 0.088, sy * 0.088, 0.0)],
                             [0.012, 0.011, 0.01, 0.009], [0.01, 0.01, 0.009, 0.007], brass, c, n=12, resample=3))
# the neck and the urn, turned
urn = [(0.0, 0.065), (0.045, 0.065), (0.04, 0.09), (0.035, 0.11), (0.05, 0.125), (0.1, 0.15), (0.125, 0.2), (0.13, 0.26), (0.122, 0.31),
       (0.1, 0.345), (0.085, 0.36), (0.09, 0.37), (0.08, 0.38), (0.0, 0.38)]
parts.append(tk.lathe('urn', urn, (0, 0, 0), brass, c, segs=48, resample=5, pleats=None))
# fluting on the neck and a chased band round the belly
parts.append(tk.lathe('neck_flutes', [(0.0, 0.07), (0.047, 0.07), (0.041, 0.1), (0.0, 0.1)], (0, 0, 0), brass_dk, c, segs=48, resample=0, pleats=(16, 0.004)))
parts.append(tk.arc('band_top', (0, 0, 0.235), 0.131, 0, 360, 0.004, brass_dk, c, plane='xy', steps=64, segs=6))
parts.append(tk.arc('band_low', (0, 0, 0.205), 0.128, 0, 360, 0.004, brass_dk, c, plane='xy', steps=64, segs=6))
for k in range(16):
    a = 2 * math.pi * k / 16
    parts.append(tk.blob('boss', (math.cos(a) * 0.131, math.sin(a) * 0.131, 0.22), (0.007, 0.007, 0.009), brass_dk, c, segs=8, rings=5))
# lid, domed, with a knob; the chimney's crown (konforka) on top that the teapot sits in
parts.append(tk.lathe('lid', [(0.0, 0.38), (0.082, 0.38), (0.078, 0.392), (0.06, 0.405), (0.04, 0.41), (0.0, 0.41)], (0, 0, 0), brass, c, segs=40, resample=3))
parts.append(tk.lathe('konforka', [(0.0, 0.41), (0.032, 0.41), (0.026, 0.42), (0.03, 0.44), (0.045, 0.45), (0.05, 0.455), (0.0, 0.455)], (0, 0, 0), brass_dk, c, segs=32, resample=3))
for k in range(2):
    a = math.pi * k + math.pi / 2
    parts.append(tk.lathe('lid_knob', [(0.0, 0.0), (0.008, 0.0), (0.012, 0.01), (0.006, 0.02), (0.0, 0.022)], (math.cos(a) * 0.065, math.sin(a) * 0.065, 0.386), ebony, c, segs=12, resample=2))
# side handles: brass loops with ebony grips
for sx in (-1, 1):
    parts.append(tk.tube_path('handle', [(sx * 0.12, 0, 0.32), (sx * 0.16, 0, 0.33), (sx * 0.175, 0, 0.3), (sx * 0.16, 0, 0.265), (sx * 0.125, 0, 0.26)], 0.005, brass, c, segs=8))
    parts.append(tk.lathe('grip', [(0.0, 0.0), (0.009, 0.0), (0.011, 0.008), (0.011, 0.034), (0.009, 0.042), (0.0, 0.042)], (sx * 0.176, 0, 0.274), ebony, c, segs=12, resample=2))
# the tap: a spout from the belly, a key handle on top, a drip bowl below
parts.append(K.sweep('tap', [(0, -0.115, 0.2), (0, -0.15, 0.2), (0, -0.175, 0.19), (0, -0.183, 0.17)], [0.011, 0.01, 0.009, 0.008], [0.011, 0.01, 0.009, 0.008], brass, c, n=12, resample=3))
parts.append(tk.lathe('tap_collar', [(0.0, 0.0), (0.018, 0.0), (0.018, 0.012), (0.0, 0.012)], (0, -0.115, 0.2), brass_dk, c, segs=16, axis='y', resample=0))
tk.rot(parts[-1], rz=180, pivot=(0, -0.115, 0.2))
parts.append(tk.rod('tap_stem', (0, -0.15, 0.21), (0, -0.15, 0.235), 0.004, brass, c, segs=8))
parts.append(W.flat('tap_key', (0, -0.15, 0.25), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.018, 0.014, brass_dk), ('disc', 0, 0, 0.008, 0.006, brass)], c))
parts.append(W.bevbox('tap_key_body', -0.018, -0.153, 0.236, 0.018, -0.147, 0.262, brass_dk, bevel=0.003, segs=1))
parts.append(tk.lathe('drip_bowl', [(0.0, 0.065), (0.04, 0.065), (0.045, 0.072), (0.04, 0.074), (0.0, 0.07)], (0, -0.18, 0), brass, c, segs=24, resample=2))
# the teapot on the crown
tp = (0, 0, 0.455)
parts.append(tk.lathe('teapot', [(0.0, 0.0), (0.03, 0.0), (0.05, 0.012), (0.06, 0.04), (0.058, 0.07), (0.045, 0.09), (0.035, 0.095), (0.0, 0.095)], tp, porc, c, segs=32, resample=4))
parts.append(tk.lathe('teapot_knob', [(0.0, 0.0), (0.008, 0.0), (0.012, 0.01), (0.005, 0.02), (0.0, 0.022)], (tp[0], tp[1], tp[2] + 0.094), gold, c, segs=12, resample=2))
parts.append(K.sweep('teapot_spout', [(0, -0.05, 0.49), (0, -0.075, 0.515), (0, -0.09, 0.54)], [0.01, 0.007, 0.005], [0.01, 0.007, 0.005], porc, c, n=12, resample=4))
parts.append(tk.arc('teapot_handle', (0, 0.06, 0.505), 0.026, -80, 80, 0.005, porc, c, plane='yz', steps=12, segs=8))
for k in range(3):
    a = math.radians(-90 + (k - 1) * 40)
    x, y = math.cos(a) * 0.061, math.sin(a) * 0.061
    parts.append(W.flat('rose', (x, y - 0.0005, 0.5), (-math.sin(a), math.cos(a), 0), (0, 0, 1),
                         W.flower_flat(0, 0, 0.014, rose, gold, n=6) + [('disc', 0.012, -0.008, 0.008, 0.004, leaf), ('disc', -0.012, -0.008, 0.008, 0.004, leaf)], c))
parts.append(tk.arc('teapot_gilt', (0, 0, tp[2] + 0.088), 0.046, 0, 360, 0.0018, gold, c, plane='xy', steps=40, segs=5))

K.mark('tap', (0, -0.183, 0.16))
tk.join(parts, 'samovar')
K.finish()
