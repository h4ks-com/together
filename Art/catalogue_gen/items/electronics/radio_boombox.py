import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('radio_boombox')
M = tk.mat
c = tk.col('item')

body = M('paint_boombox_pink', '#F3B6C8', rough=0.5, paint=0.04)
trim = M('paint_boombox_cream', '#FBF1E4', rough=0.5, paint=0.02)
grille = M('fabric_speaker_dark', '#3A3442', paint=0.03, scale=30)
rim = M('plastic_black', '#2B2730', rough=0.45, paint=0.02)
steel = M('metal_steel', '#C9CCD2', rough=0.3, paint=0.03)
deck = M('plastic_grey', '#B9BCC4', rough=0.5, paint=0.02)
window = M('glass_smoke', '#6E7280', rough=0.08, paint=0)
reel = M('plastic_white', '#F7F5F0', rough=0.4, paint=0.02)
btn_p = M('paint_button_pink', '#F08FAE', rough=0.4, paint=0.03)
btn_m = M('paint_button_mint', '#8FD3C1', rough=0.4, paint=0.03)
btn_y = M('paint_button_yellow', '#F7D978', rough=0.4, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# pastel case with rounded edges, cream end caps and feet
p = [tk.box('case', -0.25, -0.095, 0.05, 0.25, 0.095, 0.24, body, c, bevel=0.024, segs=4)]
for x in (-0.23, 0.23):
    p.append(tk.box('endcap', x - 0.02, -0.1, 0.065, x + 0.02, 0.1, 0.225, trim, c, bevel=0.01, segs=3))
for x in (-0.2, 0.2):
    for y in (-0.07, 0.07):
        p.append(tk.cyl('foot', x, y, 0.0, 0.055, 0.02, 0.016, rubber, c, segs=12))
tk.join(p, 'BoomboxBody')

# two round speakers on the front, each with a rim, a dark cloth cone and a ring of dots
for sx in (-0.13, 0.13):
    SZ = 0.12
    tk.lathe('SpeakerRim', [(0.088, 0.0), (0.09, -0.007), (0.082, -0.01), (0.08, -0.006), (0.08, 0.0)],
             (sx, -0.095, SZ), rim, c, segs=56, axis='y', resample=0)
    tk.lathe('SpeakerCloth', [(0.0, 0.0), (0.08, 0.0), (0.08, -0.002), (0.0, -0.002)], (sx, -0.1, SZ), grille, c,
             segs=56, axis='y', resample=0)
    dots = []
    for r, n in ((0.025, 6), (0.047, 12), (0.066, 14)):
        for k in range(n):
            a = 2 * math.pi * k / n
            dots.append(tk.blob('dot', (sx + r * math.cos(a), -0.104, SZ + r * math.sin(a)), (0.0045, 0.0045, 0.0028),
                                rim, c, segs=6, rings=4))
    tk.join(dots, 'SpeakerDots')
    tk.blob('Dust', (sx, -0.104, SZ), (0.014, 0.012, 0.012), trim, c, segs=12, rings=8)

# cassette deck between the speakers: deck plate, window with two reels
tk.box('Deck', -0.065, -0.096, 0.1, 0.065, -0.1, 0.17, deck, c, bevel=0.006, segs=2)
tk.box('DeckWindow', -0.05, -0.101, 0.115, 0.05, -0.103, 0.155, window, c, bevel=0.004, segs=2)
for x in (-0.024, 0.024):
    tk.lathe('Reel', [(0.0, 0.0), (0.014, 0.0), (0.014, -0.003), (0.011, -0.004), (0.0, -0.004)],
             (x, -0.103, 0.135), reel, c, segs=24, axis='y', resample=0)

# buttons under the deck, three colours
for k, m in enumerate((btn_p, btn_m, btn_y, btn_p, btn_m)):
    x = -0.06 + k * 0.03
    tk.box('Button', x - 0.011, -0.1, 0.06, x + 0.011, -0.108, 0.078, m, c, bevel=0.004, segs=2)

# top carry handle on steel stalks, and two rounded knobs on the top edge
for sx in (-0.19, 0.19):
    tk.cyl('HandleStalk', sx, 0.0, 0.2, 0.25, 0.008, 0.008, steel, c, segs=8)
tk.arc('Handle', (0.0, 0.0, 0.25), 0.19, 0, 180, 0.01, steel, c, plane='xz', steps=18, segs=8)
for sx in (-0.11, 0.11):
    tk.lathe('Knob', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.006), (0.02, 0.014), (0.012, 0.02), (0.0, 0.02)],
             (sx, 0.0, 0.24), rim, c, segs=24, axis='z', resample=3)
K.finish()
