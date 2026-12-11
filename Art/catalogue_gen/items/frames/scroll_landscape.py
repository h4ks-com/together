import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('scroll_landscape')
M = tk.mat
c = tk.col('item')
random.seed(7)

# A hanging scroll (lizhou) for the wall: a tall silk mount in pale blue-green brocade framing a painting on
# silk of a misty mountain landscape in ink and soft colour (layered peaks fading into mist, pines on a near
# ridge, a waterfall, a little pavilion and a footbridge, a fisherman's boat), a poem in a column top right and two
# red seals; the two hanging bands (jingyan) down from the top; a wooden top stick with a cord, and a heavy bottom
# roller with turned ends. It faces forward (-y), flat against the wall.
mount = M('fabric_brocade_celadon', '#B9CBBE', rough=0.7, paint=0.05, scale=8)
mount_dk = M('fabric_brocade_edge', '#7E9488', rough=0.7, paint=0.05, scale=8)
silk = M('fabric_silk_aged', '#E8DCC0', rough=0.85, paint=0.05, scale=8)
ink = M('paint_ink_black', '#1B1A19', rough=0.6, paint=0.02)
ink2 = M('paint_ink_grey', '#5C5A56', rough=0.6, paint=0.02)
ink3 = M('paint_ink_wash', '#9C978C', rough=0.6, paint=0.02)
mist = M('paint_mist', '#EFE8D8', rough=0.8, paint=0.02)
green = M('paint_mineral_green', '#6F9277', rough=0.6, paint=0.03)
blue = M('paint_mineral_blue', '#6E8FA6', rough=0.6, paint=0.03)
ochre = M('paint_ochre', '#B08A57', rough=0.6, paint=0.03)
red = M('paint_seal_red', '#B8282A', rough=0.6, paint=0.03)
wood = M('wood_roller', '#3E2416', rough=0.45, paint=0.05, scale=4)
ivory = M('ceramic_roller_end', '#E9E0CB', rough=0.3, paint=0.03, scale=5)
cord = M('fabric_cord_blue', '#3B4E6A', rough=0.8, paint=0.04)

W_, H_ = 0.56, 1.6      # mount
Z0 = 0.06
pw, ph = 0.44, 0.86     # painting
pcz = Z0 + 0.36 + ph / 2
parts = [W.bevbox('mount', -W_ / 2, -0.004, Z0, W_ / 2, 0.0, Z0 + H_, mount, bevel=0.0005, segs=1)]
F = (1, 0, 0), (0, 0, 1)    # faces -y
sh = [('rect', 0, 0, pw + 0.02, ph + 0.02, mount_dk), ('rect', 0, 0, pw, ph, silk)]
# far peaks: pale washes
for k in range(6):
    x = -0.18 + k * 0.075 + random.uniform(-0.02, 0.02)
    sh.append(('disc', x, 0.22 + random.uniform(-0.03, 0.06), 0.05 + random.uniform(0, 0.03), 0.16, ink3, 0, 180))
sh.append(('rect', 0, 0.2, pw, 0.04, mist))
# middle peaks: grey with blue-green tops
for k, (x, y, rx, ry) in enumerate(((-0.15, 0.03, 0.08, 0.24), (-0.04, 0.06, 0.07, 0.3), (0.1, 0.0, 0.09, 0.22))):
    sh.append(('disc', x, y, rx, ry, ink2, 0, 180))
    sh.append(('disc', x + 0.01, y + ry * 0.82, rx * 0.5, ry * 0.15, blue, 0, 180))
    sh.append(('disc', x - 0.02, y + ry * 0.4, rx * 0.25, ry * 0.08, green, 0, 180))
sh.append(('rect', 0, 0.02, pw, 0.05, mist))
# waterfall in the cleft of the tall peak
sh.append(('rect', -0.004, 0.12, 0.006, 0.18, mist))
# near ridge with pines, pavilion, bridge
sh.append(('disc', -0.08, -0.36, 0.24, 0.16, ink, 0, 180))
sh.append(('disc', 0.16, -0.38, 0.12, 0.1, ink2, 0, 180))
for k in range(5):
    x = -0.2 + k * 0.045
    y = -0.24 + random.uniform(-0.02, 0.03)
    sh.append(('rect', x, y - 0.03, 0.004, 0.08, ink))
    for j in range(3):
        sh.append(('disc', x + (j - 1) * 0.01, y + 0.01 + j * 0.018, 0.022 - j * 0.004, 0.007, green))
sh.append(('rect', 0.03, -0.27, 0.05, 0.03, ochre))
sh.append(('disc', 0.03, -0.25, 0.04, 0.018, ink, 0, 180))
sh.append(('rect', 0.1, -0.33, 0.09, 0.006, ink))
# water and a boat
sh.append(('rect', 0.08, -0.4, 0.26, 0.04, mist))
sh.append(('disc', 0.13, -0.405, 0.025, 0.006, ink, 180, 360))
sh.append(('rect', 0.13, -0.39, 0.002, 0.02, ink))
# seals
sh.append(('rect', 0.17, 0.2, 0.018, 0.018, red))
sh.append(('rect', -0.19, -0.4, 0.016, 0.02, red))
parts.append(W.flat('painting', (0, -0.0042, pcz), F[0], F[1], sh, c))
# the poem, a column at the top right of the painting
for i, ch in enumerate('遠山含翠'):
    parts.append(W.glyphs('poem', ch, (0.185, -0.0049, pcz + 0.4 - i * 0.03), F[0], F[1], 0.024, ink, depth=0.0))
# the jingyan bands, and the bands framing top and bottom
parts.append(W.flat('bands', (0, -0.0042, Z0 + H_ - 0.2), F[0], F[1], [('rect', -0.06, 0, 0.022, 0.38, mount_dk), ('rect', 0.06, 0, 0.022, 0.38, mount_dk)], c))
parts.append(W.flat('band_lo', (0, -0.0042, Z0 + 0.25), F[0], F[1], [('rect', 0, 0, W_, 0.02, mount_dk)], c))
# top stick and cord
parts.append(W.bevbox('top_stick', -W_ / 2 - 0.004, -0.012, Z0 + H_ - 0.01, W_ / 2 + 0.004, 0.0, Z0 + H_ + 0.008, wood, bevel=0.003, segs=1))
parts.append(tk.arc('cord', (0, -0.006, Z0 + H_ + 0.008), 0.14, 0, 180, 0.0025, cord, c, plane='xz', steps=20, segs=5))
for x in (-0.14, 0.14):
    parts.append(tk.blob('eye', (x, -0.006, Z0 + H_ + 0.01), (0.005, 0.005, 0.005), M('metal_brass', '#B48C3C', rough=0.35), c, segs=6, rings=4))
# bottom roller with turned ends
parts.append(tk.lathe('roller', [(0.0, 0.0), (0.014, 0.0), (0.014, W_ + 0.0), (0.0, W_)], (-W_ / 2, -0.014, Z0), wood, c, segs=16, axis='x', resample=0))
for s in (-1, 1):
    x0 = -W_ / 2 - 0.05 if s < 0 else W_ / 2
    prof = [(0.0, 0.0), (0.016, 0.0), (0.02, 0.012), (0.017, 0.03), (0.022, 0.04), (0.0, 0.05)] if s > 0 else [(0.0, 0.0), (0.022, 0.01), (0.017, 0.02), (0.02, 0.038), (0.016, 0.05), (0.0, 0.05)]
    parts.append(tk.lathe('roller_end', prof, (x0, -0.014, Z0), ivory, c, segs=16, axis='x', resample=3))
tk.join(parts, 'scroll_landscape')
K.finish()
