import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('radio_kitchen')
M = tk.mat
c = tk.col('item')

mint = M('plastic_mint', '#A6E0CF', rough=0.45, paint=0.04)
cream = M('plastic_cream', '#FBF3E2', rough=0.45, paint=0.02)
grille = M('fabric_grille_cream', '#E9DCC0', paint=0.03, scale=40)
slot = M('plastic_dark', '#34303C', rough=0.6, paint=0.02)
dial_face = M('paint_dial_cream', '#F7EED8', paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
knob = M('plastic_black', '#2B2730', rough=0.5, paint=0.02)
pointer = M('paint_pointer_red', '#E8607A', paint=0.02)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

# rounded mint case, sitting on small feet
p = [tk.box('case', -0.15, -0.07, 0.03, 0.15, 0.07, 0.16, mint, c, bevel=0.02, segs=4)]
for x in (-0.12, 0.12):
    for y in (-0.05, 0.05):
        p.append(tk.cyl('foot', x, y, 0.0, 0.035, 0.012, 0.01, rubber, c, segs=10))
tk.join(p, 'RadioBody')

# front speaker: a cream cloth panel with horizontal slots, behind a cream frame
tk.box('GrilleFrame', -0.12, -0.075, 0.05, 0.02, -0.071, 0.145, cream, c, bevel=0.008, segs=3)
p = [tk.box('GrilleCloth', -0.112, -0.076, 0.058, 0.012, -0.074, 0.137, grille, c)]
for k in range(7):
    z = 0.068 + k * 0.011
    p.append(tk.box('Slot', -0.1, -0.0765, z, 0.0, -0.0745, z + 0.0045, slot, c))
tk.join(p, 'Speaker')

# tuning dial on the right: round cream face with a red pointer and a ring
DX, DZ = 0.085, 0.1
tk.lathe('DialRing', [(0.04, 0.0), (0.042, -0.004), (0.036, -0.006), (0.034, -0.002), (0.034, 0.0)],
         (DX, -0.07, DZ), chrome, c, segs=40, axis='y', resample=0)
tk.lathe('DialFace', [(0.0, 0.0), (0.034, 0.0), (0.034, -0.003), (0.0, -0.003)], (DX, -0.07, DZ), dial_face, c,
         segs=40, axis='y', resample=0)
ptr = tk.box('Pointer', DX - 0.0013, -0.074, DZ, DX + 0.0013, -0.078, DZ + 0.03, pointer, c, bevel=0.0006, segs=1)
tk.rot(ptr, ry=40, pivot=(DX, -0.075, DZ))

# knob under the dial, and a top handle
tk.lathe('Knob', [(0.0, 0.0), (0.011, 0.0), (0.013, -0.003), (0.012, -0.01), (0.0, -0.01)],
         (DX, -0.07, 0.03), knob, c, segs=22, axis='y', resample=2)
tk.arc('Handle', (0.0, 0.0, 0.16), 0.11, 0, 180, 0.006, chrome, c, plane='xz', steps=14, segs=8)
K.finish()
