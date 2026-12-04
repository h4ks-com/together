import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('garden_gnome')
M = tk.mat
c = tk.col('item')
robe = M('fabric_gnome_robe', '#7FA6D9', rough=0.9, paint=0.05, scale=8)
hat = M('paint_gnome_hat', '#E85D5D', rough=0.7, paint=0.04)
skin = M('ceramic_gnome_skin', '#F5D3B3', rough=0.6, paint=0.03)
beard = M('fabric_gnome_beard', '#F4F1EC', rough=0.95, paint=0.04, scale=10)
boot = M('rubber_gnome_boot', '#6B4A2F', rough=0.8, paint=0.03)
dark = M('plastic_gnome_eye', '#2B2730', rough=0.4, paint=0.01)
cheek = M('paint_gnome_cheek', '#F7A8A8', rough=0.6, paint=0.03)
parts = []
# robe: a bell-shaped body, wider at the hem, with a round belly and a little tie
parts.append(tk.lathe('robe', [(0.0, 0.0), (0.1, 0.0), (0.12, 0.02), (0.13, 0.1), (0.12, 0.17), (0.095, 0.22), (0.085, 0.25), (0.0, 0.25)],
                      (0, 0, 0), robe, c, segs=36))
parts.append(tk.blob('belly', (0.0, -0.06, 0.15), (0.075, 0.05, 0.07), robe, c, segs=12, rings=8))
parts.append(tk.blob('tie', (0.0, -0.095, 0.11), (0.018, 0.012, 0.018), hat, c, segs=8, rings=5))
# boots
for sx in (-0.05, 0.05):
    parts.append(tk.blob('boot', (sx, -0.04, 0.02), (0.042, 0.06, 0.03), boot, c, segs=10, rings=6))
# arms with round mitten hands, resting at the sides
for sx in (-1, 1):
    parts.append(tk.rod('arm', (sx * 0.1, 0.0, 0.19), (sx * 0.16, -0.03, 0.13), 0.025, robe, c, segs=8))
    parts.append(tk.blob('hand', (sx * 0.165, -0.035, 0.115), (0.03, 0.03, 0.03), skin, c, segs=8, rings=6))
# head: round face, beard, nose, rosy cheeks, eyes
parts.append(tk.blob('head', (0.0, 0.0, 0.31), (0.07, 0.065, 0.07), skin, c, segs=16, rings=10))
parts.append(tk.blob('beard', (0.0, -0.05, 0.27), (0.06, 0.04, 0.05), beard, c, segs=12, rings=8))
parts.append(tk.blob('nose', (0.0, -0.07, 0.31), (0.018, 0.016, 0.018), skin, c, segs=8, rings=5))
for sx in (-1, 1):
    parts.append(tk.blob('eye', (sx * 0.025, -0.06, 0.33), (0.008, 0.006, 0.008), dark, c, segs=6, rings=4))
    parts.append(tk.blob('cheek', (sx * 0.038, -0.05, 0.3), (0.012, 0.006, 0.01), cheek, c, segs=6, rings=4))
# pointed red hat with a soft bend at the tip and a cream band
parts.append(tk.lathe('hat', [(0.0, 0.0), (0.08, 0.0), (0.075, 0.02), (0.05, 0.08), (0.025, 0.15), (0.0, 0.19)], (0, 0, 0.36), hat, c,
                      segs=32, resample=4))
parts.append(tk.lathe('hat_band', [(0.0, 0.0), (0.08, 0.0), (0.082, 0.015), (0.0, 0.015)], (0, 0, 0.365), beard, c, segs=32, resample=0))
parts.append(tk.blob('hat_tip', (0.03, 0.0, 0.53), (0.035, 0.035, 0.035), beard, c, segs=10, rings=6))
K.finish()
