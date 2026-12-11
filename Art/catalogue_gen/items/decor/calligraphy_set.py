import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('calligraphy_set')
M = tk.mat
c = tk.col('item')

# The four treasures of the study, laid out for writing: a sheet of rice paper on a felt mat held by a pair of
# carved paperweights, with a line of characters already written down its right side; a black ink stone with a
# pool of ink in its well and an ink stick resting on it; a little water dropper; brushes of three sizes resting
# on a mountain-shaped brush rest, and two more hanging from a small rack.
felt = M('fabric_felt_mat', '#2E3236', rough=0.95, paint=0.04, scale=8)
paper = M('fabric_rice_paper', '#F1E9D6', rough=0.9, paint=0.04, scale=8)
ink = M('paint_ink_black', '#141212', rough=0.3, paint=0.02)
stone = M('ceramic_inkstone', '#2B2A2C', rough=0.55, paint=0.06, scale=5)
stick = M('paint_ink_stick', '#1A1918', rough=0.4, paint=0.04)
gilt = M('paint_inkstick_gilt', '#C8A040', rough=0.4, paint=0.03)
bamboo = M('wood_brush_bamboo', '#C8A469', rough=0.5, paint=0.05, scale=5)
hair = M('fabric_brush_hair', '#3A2C22', rough=0.9, paint=0.04, scale=8)
hair_w = M('fabric_brush_hair_white', '#E6DCC8', rough=0.9, paint=0.04, scale=8)
wood = M('wood_rosewood', '#4E2518', rough=0.45, paint=0.05, scale=4)
jade = M('ceramic_jade', '#7FB59A', rough=0.25, paint=0.04, scale=5)
blue = M('ceramic_blue_white', '#F2F2EE', rough=0.2, paint=0.03, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
red = M('paint_seal_red', '#B8282A', rough=0.6, paint=0.03)

parts = [W.bevbox('felt', -0.24, -0.15, 0.0, 0.08, 0.15, 0.004, felt, bevel=0.0015, segs=1)]
parts.append(W.bevbox('paper', -0.22, -0.13, 0.004, 0.06, 0.13, 0.0048, paper, bevel=0.0003, segs=1))
# a column of characters, read top to bottom from the right, and a red seal
txt = '山高水長'
for i, ch in enumerate(txt):
    parts.append(W.glyphs('char', ch, (0.015, 0.095 - i * 0.055, 0.0052), (1, 0, 0), (0, 1, 0), 0.045, ink, depth=0.0))
parts.append(W.glyphs('char', '靜', (-0.06, 0.06, 0.0052), (1, 0, 0), (0, 1, 0), 0.1, ink, depth=0.0, font='kai'))
parts.append(W.flat('seal', (-0.03, -0.11, 0.0052), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.018, 0.018, red)], c))
# paperweights: two long rosewood bars with jade inlay
for y in (0.12, -0.12):
    parts.append(W.bevbox('weight', -0.2, y - 0.01, 0.0048, 0.04, y + 0.01, 0.018, wood, bevel=0.003, segs=2))
    parts.append(W.flat('inlay', (-0.08, y, 0.0181), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.12, 0.006, jade)], c))
# ink stone with its well, and a stick resting across it
S = (0.17, -0.05, 0.0)
parts.append(W.bevbox('inkstone', S[0] - 0.06, S[1] - 0.09, 0.0, S[0] + 0.06, S[1] + 0.09, 0.024, stone, bevel=0.005, segs=2))
parts.append(W.flat('grind', (S[0], S[1] - 0.015, 0.0241), (1, 0, 0), (0, 1, 0), [('rect', 0, 0, 0.09, 0.1, M('ceramic_inkstone_worn', '#3A383A', rough=0.4, paint=0.03))], c))
parts.append(W.flat('ink', (S[0], S[1] + 0.06, 0.0241), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.04, 0.022, ink)], c))
st = [W.bevbox('stick', S[0] - 0.01, S[1] - 0.06, 0.024, S[0] + 0.01, S[1] + 0.03, 0.033, stick, bevel=0.001, segs=1)]
st.append(W.glyphs('stick_gilt', '墨', (S[0], S[1] - 0.015, 0.0331), (0, 1, 0), (-1, 0, 0), 0.016, gilt, depth=0.0))
K.piece('ink_stick', st)
# water dropper (blue-and-white, a little peach shape)
parts.append(tk.lathe('dropper', [(0.0, 0.0), (0.016, 0.0), (0.024, 0.012), (0.022, 0.026), (0.008, 0.036), (0.004, 0.044), (0.0, 0.044)], (0.17, 0.1, 0.0), blue, c, segs=22, resample=3))
for k in range(5):
    a = 2 * math.pi * k / 5
    parts.append(W.on_turned('dropper_leaf', W.radius_fn([(0.016, 0.0), (0.024, 0.012), (0.022, 0.026), (0.008, 0.036)]), (0.17, 0.1, 0.0), a, 0.016, [('disc', 0, 0, 0.006, 0.004, cobalt)]))
# brush rest: a little mountain of three peaks in jade, three brushes lying on it
pr = [(-0.04, 0), (0.04, 0), (0.035, 0.012), (0.025, 0.022), (0.018, 0.014), (0.008, 0.03), (-0.002, 0.016), (-0.014, 0.024), (-0.026, 0.012), (-0.036, 0.01)]
parts.append(W.slab('brush_rest', pr, (0.15 - 0.0, 0.17 + 0.008, 0.0), (1, 0, 0), (0, 0, 1), 0.016, jade, bev=0.002))
for k, (r, L) in enumerate(((0.0035, 0.2), (0.005, 0.23), (0.0065, 0.25))):
    x = 0.118 + k * 0.022
    y = 0.17
    br = [tk.rod('brush_shaft', (x, y + 0.05, 0.02 - k * 0.002), (x - 0.0, y - L + 0.08, 0.008), r, bamboo, c, segs=8)]
    br.append(tk.lathe('brush_tip', [(0.0, 0.0), (r * 1.3, 0.0), (r * 1.4, 0.012), (r * 0.6, 0.035), (0.0, 0.045)], (x, y + 0.05, 0.02 - k * 0.002), hair_w if k == 0 else hair, c, segs=10, axis='y', resample=3))
    K.piece('brush_%d' % (k + 1), br)
# a small brush rack with two brushes hanging
RX, RY = -0.04, 0.24
for x in (RX - 0.08, RX + 0.08):
    parts.append(tk.rod('rack_post', (x, RY, 0.0), (x, RY, 0.24), 0.005, wood, c, segs=8))
    parts.append(W.bevbox('rack_foot', x - 0.012, RY - 0.03, 0.0, x + 0.012, RY + 0.03, 0.012, wood, bevel=0.002, segs=1))
parts.append(tk.rod('rack_bar', (RX - 0.1, RY, 0.235), (RX + 0.1, RY, 0.235), 0.006, wood, c, segs=8))
for k, x in enumerate((RX - 0.03, RX + 0.035)):
    parts.append(tk.arc('loop', (x, RY, 0.232), 0.006, 0, 360, 0.0012, M('fabric_cord_red', '#B32A2A', rough=0.7), c, plane='xz', steps=10, segs=4))
    parts.append(tk.rod('hang_shaft', (x, RY, 0.225), (x, RY, 0.09 + k * 0.02), 0.004 + k * 0.0015, bamboo, c, segs=8))
    parts.append(tk.lathe('hang_tip', [(0.0, 0.0), (0.006 + k * 0.002, 0.0), (0.007 + k * 0.002, -0.012), (0.003, -0.03), (0.0, -0.04)], (x, RY, 0.09 + k * 0.02), hair, c, segs=10, resample=3))
tk.join(parts, 'calligraphy_set')
K.finish()
