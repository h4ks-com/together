import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('tea_table_low')
M = tk.mat
c = tk.col('item')

# A Chinese low tea table (kang table) in elm: a panelled top in a moulded frame, a waisted apron cut into a cusped
# kunmen curve with a carved scroll at its middle, short cabriole legs ending in inward-curling horse-hoof feet.
# On it: a tea tray with a Yixing clay teapot, four little cups and a fairness pitcher.
elm = M('wood_elm_chinese', '#8C5A34', rough=0.5, paint=0.05, scale=4)
elm_dk = M('wood_elm_edge', '#6B4226', rough=0.5, paint=0.05, scale=5)
clay = M('ceramic_yixing_clay', '#7A3B2A', rough=0.55, paint=0.05, scale=6)
cup = M('ceramic_celadon_cup', '#C9DCC4', rough=0.25, paint=0.03, scale=6)
bamboo = M('wood_bamboo_tray', '#C9A66B', rough=0.5, paint=0.04, scale=5)

L, D, H = 1.0, 0.6, 0.35
parts = []
# top: a frame round a floating panel, moulded edge
parts.append(W.bevbox('top_frame', -L / 2, -D / 2, H - 0.035, L / 2, D / 2, H, elm, bevel=0.008, segs=3))
parts.append(W.bevbox('top_panel', -L / 2 + 0.06, -D / 2 + 0.06, H - 0.001, L / 2 - 0.06, D / 2 - 0.06, H + 0.001, elm_dk, bevel=0.002, segs=1))
edge = [(-L / 2, -D / 2, H - 0.018), (L / 2, -D / 2, H - 0.018), (L / 2, D / 2, H - 0.018), (-L / 2, D / 2, H - 0.018)]
parts.append(tk.tube_path('top_bead', edge, 0.008, elm_dk, c, segs=8, closed=True))
# waist
parts.append(W.bevbox('waist', -L / 2 + 0.03, -D / 2 + 0.03, H - 0.06, L / 2 - 0.03, D / 2 - 0.03, H - 0.035, elm_dk, bevel=0.003, segs=1))

# aprons with a cusped lower edge and a carved scroll in the middle
for side in range(4):
    along = L if side % 2 == 0 else D
    span = along / 2 - 0.05
    sgn = -1 if side in (0, 3) else 1
    pts = []
    for i in range(33):
        t = -1 + 2 * i / 32
        dip = 0.05 * (1 - abs(t) ** 1.6) - 0.012 * math.cos(t * math.pi * 4) * (1 - abs(t))
        pts.append((t * span, -0.06 - max(0.0, dip)))
    outline = [(-span, 0.0)] + pts + [(span, 0.0)]
    if side % 2 == 0:
        o = W.slab('apron', outline, (0, sgn * (D / 2 - 0.035) - (0.0 if sgn < 0 else -0.018), H - 0.06), (1, 0, 0), (0, 0, 1), 0.018, elm, bev=0.003)
    else:
        o = W.slab('apron', outline, (sgn * (L / 2 - 0.035) + (0.018 if sgn > 0 else 0), 0, H - 0.06), (0, 1, 0), (0, 0, 1), 0.018, elm, bev=0.003)
    parts.append(o)
    # carved scroll (a pair of curls) at the apron's middle
    for s in (-1, 1):
        cx = s * 0.035
        if side % 2 == 0:
            parts.append(tk.arc('scroll', (cx, sgn * (D / 2 - 0.035) - 0.004 * (-sgn), H - 0.1), 0.02, 0 if s > 0 else 180, 300 if s > 0 else 480, 0.004, elm_dk, c, plane='xz', steps=14, segs=6))
        else:
            parts.append(tk.arc('scroll', (sgn * (L / 2 - 0.035) + 0.004 * sgn, cx, H - 0.1), 0.02, 0 if s > 0 else 180, 300 if s > 0 else 480, 0.004, elm_dk, c, plane='yz', steps=14, segs=6))

# cabriole legs: a knee that bows out, then curls inward into a hoof foot
for sx in (-1, 1):
    for sy in (-1, 1):
        cx, cy = sx * (L / 2 - 0.045), sy * (D / 2 - 0.045)
        secs = []
        for z, out, r in ((H - 0.06, 0.0, 0.028), (H - 0.1, 0.018, 0.03), (H - 0.16, 0.012, 0.024), (0.12, -0.004, 0.019),
                          (0.06, -0.012, 0.018), (0.03, -0.022, 0.022), (0.0, -0.03, 0.026)):
            secs.append(((cx + sx * out, cy + sy * out, z), r, r))
        parts.append(tk.loft('leg', secs, elm, c, n=16, p=3.4))

# the tea things: tray, teapot, cups, pitcher
parts.append(W.bevbox('tray', -0.2, -0.13, H + 0.001, 0.2, 0.13, H + 0.03, bamboo, bevel=0.006, segs=2))
for k in range(9):
    x = -0.17 + k * 0.0425
    parts.append(W.bevbox('slat', x - 0.012, -0.11, H + 0.03, x + 0.012, 0.11, H + 0.034, bamboo, bevel=0.002, segs=1))
pot_at = (-0.06, 0.0, H + 0.034)
parts.append(tk.lathe('teapot', [(0.0, 0.0), (0.042, 0.0), (0.055, 0.02), (0.058, 0.045), (0.05, 0.07), (0.03, 0.082), (0.02, 0.084), (0.0, 0.085)], pot_at, clay, c, segs=28, resample=4))
parts.append(tk.lathe('lid_knob', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.008), (0.008, 0.016), (0.0, 0.02)], (pot_at[0], pot_at[1], pot_at[2] + 0.083), clay, c, segs=16, resample=2))
parts.append(K.sweep('spout', [(pot_at[0], pot_at[1] - 0.05, pot_at[2] + 0.035), (pot_at[0], pot_at[1] - 0.08, pot_at[2] + 0.06), (pot_at[0], pot_at[1] - 0.095, pot_at[2] + 0.08)],
                     [0.012, 0.008, 0.006], [0.012, 0.008, 0.006], clay, c, n=12, resample=4))
parts.append(tk.arc('handle', (pot_at[0], pot_at[1] + 0.06, pot_at[2] + 0.045), 0.026, -80, 80, 0.006, clay, c, plane='yz', steps=12, segs=8))
for k, (x, y) in enumerate(((0.06, -0.06), (0.11, -0.06), (0.06, 0.05), (0.11, 0.05))):
    parts.append(tk.lathe('cup', [(0.0, 0.0), (0.014, 0.0), (0.016, 0.004), (0.022, 0.02), (0.024, 0.032), (0.022, 0.032), (0.0, 0.006)], (x, y, H + 0.034), cup, c, segs=20, resample=3))
parts.append(tk.lathe('pitcher', [(0.0, 0.0), (0.026, 0.0), (0.03, 0.03), (0.026, 0.06), (0.03, 0.07), (0.0, 0.065)], (0.16, 0.0, H + 0.034), cup, c, segs=20, resample=3))

K.mark('top', (0, 0, H))
tk.join(parts, 'tea_table_low')
K.finish()
