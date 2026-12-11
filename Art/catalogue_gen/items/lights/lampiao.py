import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('lampiao')
M = tk.mat
c = tk.col('item')

# A lampião: the hurricane kerosene lantern of the sertão: a pressed-tin fuel tank at the bottom, the wick
# burner with its brass wick-wind knob, a bulbous glass globe held in a cage of two wire guards, the vented
# chimney cap on top, a wire bail handle; painted red but worn to bare tin round the edges. The flame glows inside.
red = M('paint_lantern_red', '#A82A24', rough=0.45, paint=0.08, scale=5)
tin = M('metal_tin_worn', '#9EA2A4', rough=0.4, paint=0.06, scale=5)
brass = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05)
glass = M('glass_globe', '#E4ECE8', rough=0.05, paint=0.02, scale=5)
wire = M('metal_wire', '#5A5C5E', rough=0.45, paint=0.04)
flame = M('lamp_flame', '#FFB04A', rough=0.6, emit='#FFB04A', emit_strength=4.0)

parts = [tk.lathe('tank', [(0.0, 0.0), (0.075, 0.0), (0.085, 0.01), (0.088, 0.035), (0.075, 0.055), (0.04, 0.065), (0.0, 0.065)], (0, 0, 0), red, c, segs=32, resample=3)]
parts.append(tk.arc('tank_wear', (0, 0, 0.035), 0.0885, 0, 360, 0.004, tin, c, plane='xy', steps=32, segs=4))
parts.append(tk.lathe('filler', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.012), (0.0, 0.014)], (0.05, 0.0, 0.058), tin, c, segs=12, resample=0))
parts.append(tk.lathe('burner', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.012), (0.03, 0.03), (0.0, 0.03)], (0, 0, 0.065), brass, c, segs=24, resample=2))
parts.append(tk.rod('wick_knob_stem', (0, -0.03, 0.08), (0, -0.055, 0.08), 0.003, brass, c, segs=6))
parts.append(tk.lathe('wick_knob', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.005), (0.0, 0.005)], (0, -0.06, 0.08), brass, c, segs=14, axis='y', resample=0))
GZ = 0.095
parts.append(tk.lathe('globe', [(0.035, 0.0), (0.06, 0.03), (0.068, 0.07), (0.06, 0.11), (0.035, 0.14), (0.03, 0.15), (0.0275, 0.15), (0.0325, 0.14), (0.0575, 0.11), (0.0655, 0.07), (0.0575, 0.03), (0.0325, 0.0)], (0, 0, GZ), glass, c, segs=28, resample=2, closed=True))
parts.append(tk.lathe('flame', [(0.0, 0.0), (0.008, 0.004), (0.006, 0.02), (0.0, 0.035)], (0, 0, GZ + 0.005), flame, c, segs=10, resample=2))
for k in range(6):
    a = 2 * math.pi * k / 6
    pts = [(math.cos(a) * r, math.sin(a) * r, GZ + z) for r, z in ((0.05, -0.005), (0.075, 0.04), (0.078, 0.07), (0.07, 0.11), (0.045, 0.155))]
    parts.append(tk.tube_path('guard', tk.densify(pts, 2), 0.0018, wire, c, segs=4))
for z, r in ((GZ + 0.07, 0.078), (GZ + 0.04, 0.075)):
    parts.append(tk.arc('guard_ring', (0, 0, z), r, 0, 360, 0.0018, wire, c, plane='xy', steps=28, segs=4))
parts.append(tk.lathe('cap', [(0.0, 0.0), (0.05, 0.0), (0.052, 0.008), (0.035, 0.03), (0.02, 0.04), (0.022, 0.05), (0.0, 0.052)], (0, 0, GZ + 0.15), red, c, segs=24, resample=2))
for k in range(8):
    a = 2 * math.pi * k / 8
    parts.append(W.on_turned('vent', W.radius_fn([(0.05, 0.0), (0.052, 0.008), (0.035, 0.03), (0.02, 0.04)]), (0, 0, GZ + 0.15), a, 0.018, [('rect', 0, 0, 0.008, 0.006, M('paint_soot', '#151312', rough=0.95))]))
parts.append(tk.arc('bail', (0, 0, GZ + 0.2), 0.085, 0, 180, 0.0022, wire, c, plane='xz', steps=18, segs=4))
parts.append(tk.lathe('bail_grip', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.04), (0.0, 0.04)], (-0.02, 0, GZ + 0.285), M('wood_handle_black', '#2A2420', rough=0.5), c, segs=10, axis='x', resample=0))
K.mark('light', (0, 0, GZ + 0.03))
tk.join(parts, 'lampiao')
K.finish()
