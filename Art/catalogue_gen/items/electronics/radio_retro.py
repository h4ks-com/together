import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('radio_retro')
M = tk.mat
c = tk.col('item')

wood = M('wood_walnut', '#B98158', rough=0.55, paint=0.06, scale=4)
grille = M('fabric_grille_cream', '#E9DCC0', paint=0.04, scale=40)
dial_face = M('paint_dial_cream', '#F7EED8', paint=0.02)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
knob = M('plastic_black', '#2B2730', rough=0.5, paint=0.02)
pointer = M('paint_pointer_red', '#E8607A', paint=0.02)
glass = M('glass_clear', '#EAF6FF', rough=0.05, paint=0)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# carcass: walnut box, softened edges, feet underneath
p = [tk.box('body', -0.2, -0.085, 0.04, 0.2, 0.085, 0.26, wood, c, bevel=0.018, segs=3)]
for x in (-0.165, 0.165):
    for y in (-0.06, 0.06):
        p.append(tk.cyl('foot', x, y, 0.0, 0.045, 0.016, 0.013, rubber, c, segs=12))
tk.join(p, 'RadioBody')

# speaker grille: a cream cloth panel proud of the front with vertical mesh bars
p = [tk.box('grille', -0.17, -0.089, 0.07, 0.05, -0.084, 0.22, grille, c, bevel=0.004, segs=2)]
for k in range(26):
    x = -0.162 + k * 0.0085
    p.append(tk.rod('bar', (x, -0.09, 0.077), (x, -0.09, 0.213), 0.0019, grille, c, segs=4))
tk.join(p, 'Grille')

# tuning dial: brass bezel, cream face, ticks, glass, red pointer
CX, CZ = 0.12, 0.15
tk.lathe('DialBezel', [(0.058, 0.0), (0.058, -0.005), (0.05, -0.008), (0.042, -0.005), (0.042, 0.0)],
         (CX, -0.085, CZ), brass, c, segs=48, axis='y', resample=0)
tk.lathe('DialFace', [(0.0, 0.0), (0.042, 0.0), (0.042, -0.003), (0.0, -0.003)], (CX, -0.085, CZ), dial_face, c,
         segs=48, axis='y', resample=0)
ticks = []
for k in range(9):
    t = tk.box('tick', CX - 0.0015, -0.086, CZ + 0.027, CX + 0.0015, -0.09, CZ + 0.036, brass, c)
    tk.rot(t, ry=-120 + 30 * k, pivot=(CX, -0.087, CZ))
    ticks.append(t)
tk.join(ticks, 'DialTicks')
tk.lathe('DialGlass', [(0.0, 0.0), (0.041, 0.0), (0.041, -0.002), (0.0, -0.002)], (CX, -0.088, CZ), glass, c,
         segs=48, axis='y', resample=0)
ptr = tk.box('pointer', CX - 0.0018, -0.089, CZ, CX + 0.0018, -0.093, CZ + 0.04, pointer, c, bevel=0.0008, segs=1)
tk.rot(ptr, ry=-35, pivot=(CX, -0.09, CZ))
ptr.name = 'DialPointer'

# volume knob under the dial, with a skirt and a grip
tk.lathe('Knob', [(0.0, 0.0), (0.018, 0.0), (0.02, -0.004), (0.02, -0.012), (0.016, -0.018), (0.0, -0.018)],
         (CX, -0.085, 0.062), knob, c, segs=28, axis='y', resample=3)

# carry handle over the top, and a telescopic antenna at the back-left
tk.arc('Handle', (0.0, 0.0, 0.2), 0.1, 0, 180, 0.008, knob, c, plane='xz', steps=16, segs=8)
tk.rod('Antenna', (-0.13, 0.05, 0.26), (-0.19, 0.05, 0.37), 0.004, steel, c, segs=6)
tk.cyl('AntennaBase', -0.13, 0.05, 0.26, 0.27, 0.007, 0.007, steel, c, segs=8)
K.finish()
