import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('pandeiro')
M = tk.mat
c = tk.col('item')

# A pandeiro, the samba tambourine: a 10-inch wooden shell, lacquered dark wood with a pale inlay line, a
# goatskin head (translucent cream, darker where hands play it) held by a chrome tension hoop with six tuning
# lugs; five pairs of cupped brass platinelas (jingles) on pins in slots round the shell. Lying head-up.
shell = M('wood_pandeiro', '#6E3E22', rough=0.3, paint=0.05, scale=4)
inlay = M('wood_inlay_light', '#D9B57A', rough=0.35, paint=0.03)
skin = M('fabric_goatskin', '#E6D2A8', rough=0.6, paint=0.06, scale=6)
skin_dk = M('fabric_goatskin_worn', '#C9AE80', rough=0.6, paint=0.05)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
brass = M('metal_brass_jingle', '#C9A24A', rough=0.25, paint=0.04, scale=5)

R, H = 0.13, 0.055
parts = [tk.lathe('shell', [(R - 0.008, 0.0), (R, 0.0), (R, H), (R - 0.008, H)], (0, 0, 0), shell, c, segs=64, resample=0, closed=True)]
parts.append(tk.arc('inlay', (0, 0, H * 0.3), R + 0.0004, 0, 360, 0.0012, inlay, c, plane='xy', steps=64, segs=4))
parts.append(tk.lathe('head', [(0.0, H + 0.002), (R + 0.002, H + 0.002), (R + 0.003, H - 0.006), (R + 0.0025, H - 0.006)], (0, 0, 0), skin, c, segs=64, resample=0))
parts.append(W.flat('worn', (0, 0, H + 0.0025), (1, 0, 0), (0, 1, 0), [('disc', 0.04, -0.03, 0.05, 0.045, skin_dk), ('disc', -0.03, 0.02, 0.03, 0.03, skin_dk)], c))
parts.append(tk.lathe('hoop', [(R + 0.002, H - 0.012), (R + 0.006, H - 0.012), (R + 0.006, H + 0.004), (R + 0.003, H + 0.004)], (0, 0, 0), chrome, c, segs=64, resample=0, closed=True))
jingle_at = []
for k in range(6):
    a = 2 * math.pi * (k + 0.5) / 6
    x, y = math.cos(a), math.sin(a)
    parts.append(W.bevbox('lug', x * (R + 0.006) - 0.006, y * (R + 0.006) - 0.006, 0.008, x * (R + 0.006) + 0.006, y * (R + 0.006) + 0.006, H - 0.012, chrome, bevel=0.002, segs=1))
    parts.append(tk.rod('lug_bolt', (x * (R + 0.006), y * (R + 0.006), 0.008), (x * (R + 0.006), y * (R + 0.006), H - 0.004), 0.002, chrome, c, segs=6))
for k in range(5):
    a = 2 * math.pi * k / 5
    x, y = math.cos(a), math.sin(a)
    # the slot through the shell (dark), the pin across, two cupped jingles
    parts.append(W.on_turned('slot', lambda z: R, (0, 0, 0), a, H / 2, [('rect', 0, 0, 0.05, 0.026, M('paint_slot_dark', '#1E120A', rough=0.9))]))
    parts.append(tk.rod('pin', (x * R - y * 0.026, y * R + x * 0.026, H / 2), (x * R + y * 0.026, y * R - x * 0.026, H / 2), 0.0012, chrome, c, segs=4))
    for s in (-1, 1):
        p = (x * (R - 0.002), y * (R - 0.002), H / 2 + s * 0.003)
        j = tk.lathe('jingle', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.0015), (0.0, 0.004 * s + 0.0015)], p, brass, c, segs=18, resample=0)
        parts.append(j)
        tk.rot(j, ry=90, pivot=p)
        tk.rot(j, rz=math.degrees(a), pivot=p)
tk.join(parts, 'pandeiro')
K.finish()
