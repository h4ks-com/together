"""Living room, hard goods remodelled with turned forms: coffee table, floor lamp, ceiling pendant, bar stools.
Re-runnable; removes the primitive versions it replaces."""
import bpy, math, tk

M = tk.mat
V = tk.Vector
tk.clear('Slice_Living_Hard')
c = tk.col('Slice_Living_Hard', tk.col('Furniture'))
for n in ('CoffeeTable', 'FloorLamp', 'FloorLamp_Shade', 'FloorLamp_Bulb', 'CeilingLamp_Living', 'CeilingLamp_Living_Shade',
          'BarStool_1', 'BarStool_2', 'BarStool_3'):
    o = bpy.data.objects.get(n)
    if o:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)

honey = M('wood_honey', '#DA9970', scale=2)
caramel = M('wood_caramel', '#CC9367', scale=2)
brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
shade = M('lamp_shade', '#FFE9C7', paint=0.03, emit='#FFCA79', emit_strength=2.5)
bulb = M('lamp_bulb', '#FFF3D6', paint=0, emit='#FFD9A0', emit_strength=12)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)

# ---------------- coffee table: turned top with an eased edge, a lower shelf, three splayed turned legs ----------------
TX, TY = 3.75, 7.7
p = [tk.lathe('top', [(0.0, 0.378), (0.46, 0.378), (0.492, 0.384), (0.505, 0.398), (0.5, 0.414), (0.48, 0.422), (0.0, 0.422)], (TX, TY, 0), honey, c, segs=64),
     tk.lathe('apron', [(0.0, 0.34), (0.4, 0.34), (0.41, 0.36), (0.41, 0.38), (0.0, 0.38)], (TX, TY, 0), caramel, c, segs=48, resample=0),
     tk.lathe('shelf', [(0.0, 0.142), (0.33, 0.142), (0.352, 0.148), (0.358, 0.158), (0.35, 0.168), (0.0, 0.168)], (TX, TY, 0), caramel, c, segs=48)]
leg_profile = [(0.0, 0.0), (0.016, 0.0), (0.019, 0.01), (0.015, 0.03), (0.021, 0.12), (0.027, 0.2), (0.024, 0.215), (0.03, 0.235), (0.031, 0.33), (0.0, 0.345)]
for k in range(3):
    a = math.radians(90 + 120 * k)
    leg = tk.lathe('leg', leg_profile, (TX + 0.36 * math.cos(a), TY + 0.36 * math.sin(a), 0), caramel, c, segs=20)
    tk.rot(leg, rx=6 * math.sin(a), ry=-6 * math.cos(a), pivot=(TX + 0.36 * math.cos(a), TY + 0.36 * math.sin(a), 0.34))
    p.append(leg)
tk.join(p, 'CoffeeTable')

# ---------------- floor lamp: weighted base, slender stem with a turned collar, pleated drum shade ----------------
LX, LY = 7.55, 10.05
p = [tk.lathe('base', [(0.0, 0.0), (0.16, 0.0), (0.172, 0.008), (0.168, 0.02), (0.12, 0.034), (0.04, 0.045), (0.022, 0.07), (0.0, 0.07)], (LX, LY, 0), brass, c, segs=48),
     tk.lathe('stem', [(0.0, 0.06), (0.013, 0.06), (0.013, 0.7), (0.02, 0.715), (0.02, 0.735), (0.013, 0.75), (0.012, 1.34), (0.022, 1.36), (0.022, 1.385), (0.0, 1.39)], (LX, LY, 0), brass, c, segs=20, resample=0),
     tk.tube_path('pull', [V((LX + 0.02, LY, 1.37)), V((LX + 0.05, LY, 1.3)), V((LX + 0.05, LY, 1.16))], 0.0018, brass, c, segs=6),
     tk.blob('pull_bead', (LX + 0.05, LY, 1.15), (0.008, 0.008, 0.012), brass, c, segs=10, rings=8)]
tk.join(p, 'FloorLamp')
tk.lathe('FloorLamp_Shade', [(0.245, 1.36), (0.25, 1.366), (0.175, 1.71), (0.17, 1.716), (0.164, 1.71), (0.238, 1.366)], (LX, LY, 0), shade, c, segs=96, pleats=(32, 0.035), smooth_angle=80, resample=0)
tk.blob('FloorLamp_Bulb', (LX, LY, 1.5), (0.045, 0.045, 0.06), bulb, c, segs=16, rings=12)

# ---------------- ceiling pendant: rose, cord, a turned glass-globe shade with a brass cap ----------------
p = [tk.lathe('rose', [(0.0, 3.0), (0.07, 3.0), (0.075, 2.99), (0.05, 2.965), (0.012, 2.955), (0.0, 2.955)], (4.0, 7.7, 0), brass, c, segs=28, resample=0),
     tk.cyl('cord', 4.0, 7.7, 2.66, 2.96, 0.005, 0.005, dark, c, segs=8),
     tk.lathe('cap', [(0.0, 2.69), (0.03, 2.69), (0.06, 2.67), (0.075, 2.645), (0.07, 2.635), (0.0, 2.635)], (4.0, 7.7, 0), brass, c, segs=32)]
tk.join(p, 'CeilingLamp_Living')
tk.lathe('CeilingLamp_Living_Shade', [(0.06, 2.64), (0.16, 2.615), (0.25, 2.55), (0.285, 2.47), (0.27, 2.39), (0.2, 2.33), (0.1, 2.305), (0.0, 2.3)], (4.0, 7.7, 0), shade, c, segs=48)

# ---------------- bar stools: turned seat with a padded top, four splayed turned legs, a brass foot ring ----------------
stool_leg = [(0.0, 0.0), (0.014, 0.0), (0.017, 0.012), (0.014, 0.035), (0.018, 0.26), (0.024, 0.285), (0.02, 0.3), (0.019, 0.5), (0.025, 0.62), (0.026, 0.69), (0.0, 0.7)]
for i, x in enumerate((3.3, 4.1, 4.9)):
    y = 5.0
    q = [tk.lathe('seat', [(0.0, 0.68), (0.15, 0.68), (0.172, 0.688), (0.178, 0.702), (0.172, 0.714), (0.0, 0.716)], (x, y, 0), caramel, c, segs=40),
         tk.lathe('pad', [(0.0, 0.714), (0.165, 0.714), (0.172, 0.73), (0.168, 0.755), (0.14, 0.776), (0.08, 0.786), (0.0, 0.788)], (x, y, 0), (rose, creamf, sage)[i], c, segs=40),
         tk.lathe('pad_piping', [(0.168, 0.714), (0.176, 0.718), (0.176, 0.726), (0.168, 0.73), (0.162, 0.722)], (x, y, 0), (rose, creamf, sage)[i], c, segs=40, closed=True, resample=0)]
    for k in range(4):
        a = math.radians(45 + 90 * k)
        lx, ly = x + 0.125 * math.cos(a), y + 0.125 * math.sin(a)
        leg = tk.lathe('leg', stool_leg, (lx, ly, 0), caramel, c, segs=16)
        tk.rot(leg, rx=5 * math.sin(a), ry=-5 * math.cos(a), pivot=(lx, ly, 0.69))
        q.append(leg)
    q.append(tk.arc('ring', (x, y, 0.27), 0.178, 0, 360, 0.008, brass, c, plane='xy', steps=40, segs=8))
    tk.join(q, 'BarStool_%d' % (i + 1))
print('living hard goods done')
