import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('soviet_tv')
M = tk.mat
c = tk.col('item')

# A late-1960s Soviet valve television (a Rubin-style set) on its own splayed-leg stand: a deep wooden cabinet
# in polished walnut veneer, a rounded-corner grey-green picture tube behind a slightly curved glass face, a
# fabric speaker grille down the right side with a row of chunky ivory knobs (the channel switch with its 12
# positions, volume, brightness), a little gold badge; the back bulging with the tube's housing; a rabbit-ear
# antenna on top and a lace doily under it. The screen glows faintly when on.
ven = M('wood_walnut_veneer_polished', '#5A3420', rough=0.2, paint=0.05, scale=4)
ven_dk = M('wood_walnut_dark', '#3A2012', rough=0.3, paint=0.05, scale=4)
screen = M('lamp_tv_screen', '#2E3A36', rough=0.1, paint=0.02, emit='#5A6E6A', emit_strength=0.2)
bezel = M('plastic_bezel_cream', '#E3DCC8', rough=0.35, paint=0.04)
grille = M('fabric_speaker_grille', '#B9A884', rough=0.9, paint=0.05, scale=10)
ivory = M('plastic_knob_ivory', '#EDE4CC', rough=0.3, paint=0.03)
gold = M('metal_badge_gold', '#D4AA45', rough=0.3, paint=0.04)
black = M('plastic_back_black', '#1E1E1E', rough=0.5, paint=0.04)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03)
lace = M('fabric_lace_white', '#F6F2EA', rough=0.85, paint=0.04)
leg = M('wood_leg_beech', '#B98A56', rough=0.4, paint=0.05, scale=4)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05)

Wd, D, H = 0.56, 0.42, 0.44
SZ = 0.5      # stand top
parts = []
# stand with four splayed tapered legs and brass ferrules
parts.append(W.bevbox('stand_top', -0.3, -0.24, SZ - 0.03, 0.3, 0.24, SZ, ven, bevel=0.006, segs=2))
for sx in (-1, 1):
    for sy in (-1, 1):
        top = (sx * 0.24, sy * 0.18, SZ - 0.03)
        foot = (sx * 0.3, sy * 0.24, 0.03)
        parts.append(tk.tube_path('leg', [top, ((top[0] + foot[0]) / 2, (top[1] + foot[1]) / 2, (top[2] + foot[2]) / 2), foot], [0.018, 0.014, 0.01], leg, c, segs=10))
        parts.append(tk.lathe('ferrule', [(0.0, 0.0), (0.011, 0.0), (0.011, 0.035), (0.0, 0.035)], foot[:2] + (0.0,), brass, c, segs=10, resample=0))
# doily
dl = [('disc', 0, 0, 0.2, 0.15, lace)] + [('disc', math.cos(a) * 0.2, math.sin(a) * 0.15, 0.022, 0.022, lace) for a in [k * math.pi / 9 for k in range(18)]]
parts.append(W.flat('doily', (0, 0, SZ + 0.0005), (1, 0, 0), (0, 1, 0), dl, c))
# cabinet
Z = SZ + 0.002
parts.append(W.bevbox('cabinet', -Wd / 2, -D / 2, Z, Wd / 2, D / 2 - 0.12, Z + H, ven, bevel=0.012, segs=3))
parts.append(tk.lathe('back_hood', [(0.0, 0.0), (0.16, 0.0), (0.14, 0.12), (0.08, 0.16), (0.0, 0.17)], (0, D / 2 - 0.12, Z + H * 0.55), black, c, segs=6, axis='y', resample=0))
# screen
SW_, SH_ = 0.36, 0.29
SX = -0.07
sh = [('rect', 0, 0, SW_ + 0.04, SH_ + 0.04, bezel)]
parts.append(W.flat('bezel', (SX, -D / 2 - 0.0005, Z + H * 0.55), (1, 0, 0), (0, 0, 1), sh, c))
scr = W.slab('screen', [(-SW_ / 2 + 0.03 * (1 - abs(math.cos(a))) * 0 + math.copysign(SW_ / 2 - 0.03, math.cos(a)) + 0.03 * math.cos(a), math.copysign(SH_ / 2 - 0.03, math.sin(a)) + 0.03 * math.sin(a)) for a in [k * math.pi / 16 for k in range(32)]], (SX, -D / 2 - 0.004, Z + H * 0.55), (1, 0, 0), (0, 0, 1), 0.004, screen, bev=0.003)
for v in scr.data.vertices:
    v.co.x = v.co.x
parts.append(scr)
# right panel: grille, knobs, badge
GX = SW_ / 2 + SX + 0.08
parts.append(W.flat('grille', (GX, -D / 2 - 0.0006, Z + H * 0.62), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.09, 0.2, grille)] + [('rect', 0, -0.09 + k * 0.012, 0.09, 0.002, M('fabric_grille_line', '#8E7E5C')) for k in range(16)], c))
for k, (z, r) in enumerate(((0.12, 0.022), (0.06, 0.016), (0.02, 0.014))):
    parts.append(tk.lathe('knob', [(0.0, 0.0), (r, 0.0), (r, 0.02), (r * 0.8, 0.025), (0.0, 0.026)], (GX, -D / 2, Z + z + 0.02), ivory, c, segs=16, axis='y', resample=0))
    tk.rot(parts[-1], rz=180, pivot=(GX, -D / 2, Z + z + 0.02))
for k in range(12):
    a = math.pi / 2 - 2 * math.pi * k / 12
    parts.append(W.flat('channel_tick', (GX + math.cos(a) * 0.03, -D / 2 - 0.0007, Z + 0.14 + math.sin(a) * 0.03), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.0025, 0.0025, gold)], c))
parts.append(W.flat('badge', (SX, -D / 2 - 0.0007, Z + 0.05), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.08, 0.018, gold)], c))
parts.append(W.glyphs('badge_txt', 'РУБИН', (SX, -D / 2 - 0.0009, Z + 0.045), (1, 0, 0), (0, 0, 1), 0.012, ven_dk, depth=0.0, font='sans'))
# rabbit-ear antenna
parts.append(tk.lathe('antenna_base', [(0.0, 0.0), (0.04, 0.0), (0.035, 0.02), (0.0, 0.025)], (0.05, 0.0, Z + H), black, c, segs=16, resample=2))
for s in (-1, 1):
    parts.append(tk.rod('antenna', (0.05, 0.0, Z + H + 0.02), (0.05 + s * 0.22, 0.03, Z + H + 0.42), 0.0025, chrome, c, segs=5))
    parts.append(tk.blob('antenna_tip', (0.05 + s * 0.22, 0.03, Z + H + 0.42), (0.005, 0.005, 0.005), chrome, c, segs=6, rings=4))
K.mark('screen', (SX, -D / 2 - 0.01, Z + H * 0.55))
tk.join(parts, 'soviet_tv')
K.finish()
