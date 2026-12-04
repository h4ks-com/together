import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('record_player')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#B98158', rough=0.5, paint=0.06, scale=4)
wood_l = M('wood_maple', '#E2B98A', rough=0.5, paint=0.05, scale=4)
felt = M('fabric_felt_mint', '#A9D8C8', paint=0.04, scale=20)
platter = M('plastic_charcoal', '#3A3642', rough=0.35, paint=0.02)
vinyl = M('plastic_black', '#2B2730', rough=0.25, paint=0.02)
label = M('paper_label_pink', '#F08FAE', rough=0.7, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
cream = M('plastic_cream', '#FBF3E2', rough=0.45, paint=0.02)

# plinth: walnut case with a maple top panel, rounded edges, short feet
p = [tk.box('Plinth', -0.22, -0.18, 0.04, 0.22, 0.16, 0.1, wood, c, bevel=0.012, segs=3),
     tk.box('TopPanel', -0.21, -0.17, 0.1, 0.21, 0.15, 0.108, wood_l, c, bevel=0.006, segs=2)]
for x in (-0.19, 0.19):
    for y in (-0.15, 0.13):
        p.append(tk.cyl('Foot', x, y, 0.0, 0.04, 0.018, 0.016, rubber, c, segs=12))
tk.join(p, 'Plinth')

# felt mat and platter with a vinyl record on it, spindle and label
PX, PY = 0.0, -0.005
tk.lathe('Platter', [(0.0, 0.0), (0.15, 0.0), (0.155, 0.006), (0.15, 0.012), (0.0, 0.012)], (PX, PY, 0.108), platter, c,
         segs=56, resample=0)
tk.lathe('PlatterRim', [(0.145, 0.012), (0.156, 0.012), (0.157, 0.02), (0.15, 0.024), (0.144, 0.02)], (PX, PY, 0.108), chrome, c,
         segs=56, resample=0, closed=True)
tk.lathe('Record', [(0.0, 0.0), (0.14, 0.0), (0.142, 0.002), (0.14, 0.003), (0.0, 0.003)], (PX, PY, 0.12), vinyl, c,
         segs=56, resample=0)
tk.lathe('Label', [(0.0, 0.0), (0.047, 0.0), (0.047, 0.0015), (0.0, 0.0015)], (PX, PY, 0.123), label, c, segs=40, resample=0)
tk.lathe('Spindle', [(0.0, 0.0), (0.008, 0.0), (0.006, 0.02), (0.005, 0.03), (0.0, 0.032)], (PX, PY, 0.12), chrome, c,
         segs=16, resample=0)

# tonearm on a pivot at the back right: a rest, a bent arm, and a headshell
tk.lathe('ArmBase', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.01), (0.018, 0.02), (0.0, 0.02)], (0.16, 0.12, 0.11), brass, c,
         segs=24, resample=0)
tk.tube_path('ArmTube', [(0.16, 0.12, 0.13), (0.16, 0.1, 0.135), (0.16, 0.06, 0.14), (0.16, 0.02, 0.14), (0.16, 0.0, 0.14)],
             0.0065, chrome, c, segs=8)
tk.rod('Headshell', (0.16, 0.0, 0.14), (0.16, -0.02, 0.135), 0.008, cream, c, segs=8)
tk.box('Cartridge', 0.155, -0.035, 0.125, 0.165, -0.015, 0.133, cream, c, bevel=0.002, segs=1)
tk.cyl('ArmRest', 0.16, 0.14, 0.11, 0.12, 0.014, 0.014, brass, c, segs=14)

# speed selector and power knobs on the front right edge of the plinth
for z in (0.06,):
    for x in (0.1, 0.15):
        tk.lathe('Knob', [(0.0, 0.0), (0.014, 0.0), (0.015, -0.003), (0.012, -0.008), (0.0, -0.008)],
                 (x, -0.18, z), brass, c, segs=20, axis='y', resample=2)
K.finish()
