"""Laser light machine for the floor or a shelf. A lilac projector sits in a steel U-shaped yoke on a round base, tipped
up a little. Big knurled knobs on the yoke's arms hold the tilt. The projector's front has a dark aperture window behind
window, where three small emitters (red, green, blue) and a gold prism sit, in an ivory bezel with a warning stripe.
Heat-sink fins run down both sides. At the back are a fan grille, a small display, a sound-sensor hole and two
knobs. The middle of the aperture is marked 'aperture', which is where the game sends its beams from."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('laser_machine')
M = tk.mat
c = tk.col('item')

body = M('plastic_lilac', '#B9A6E8', paint=0.05, rough=0.4)
trim = M('plastic_ivory', '#F3EEE2', rough=0.4)
dark = M('paint_vent_dark', '#2A2B31', paint=0.02, rough=0.85)
fin = M('metal_fin_dark', '#4A4C57', rough=0.35)
steel = M('metal_steel', '#A9B0BA', rough=0.28)
rubber = M('plastic_rubber', '#3A3940', paint=0.03, rough=0.95)
glass = M('glass_aperture', '#3B3F52', rough=0.04, paint=0.0)
gold = M('metal_prism_gold', '#E8C76A', rough=0.2)
stripe = M('paint_stripe_yellow', '#F7D86A', paint=0.03, rough=0.6)
red = M('paint_led_red', '#FF7A8A', rough=0.3, paint=0, emit='#FF5A6A', emit_strength=2.0)
green = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#7CFFB0', emit_strength=2.0)
blue = M('paint_led_blue', '#8FB8FF', rough=0.3, paint=0, emit='#7AA8FF', emit_strength=2.0)
screen = M('tv_screen', '#2F3B55', rough=0.12, paint=0.03, emit='#5A7DB8', emit_strength=0.6)

# the base: a round foot with a rubber ring under it
tk.lathe('base', [(0.0, 0.006), (0.085, 0.006), (0.09, 0.012), (0.088, 0.022), (0.075, 0.028), (0.0, 0.029)], (0, 0, 0), steel, c, segs=48)
tk.lathe('base_ring', [(0.0, 0.0), (0.084, 0.0), (0.086, 0.004), (0.084, 0.007), (0.0, 0.007)], (0, 0, 0), rubber, c, segs=48, resample=0)
tk.lathe('swivel', [(0.0, 0.028), (0.03, 0.028), (0.032, 0.034), (0.028, 0.042), (0.0, 0.042)], (0, 0, 0), dark, c, segs=32, resample=0)

# the yoke: a flat steel strap bent into a U
YW = 0.122                     # half the width between its arms (outer)
AXIS = 0.135                   # the tilt axis' height
pts = [(-YW + 0.004, 0, AXIS + 0.02), (-YW + 0.004, 0, 0.075), (-YW + 0.02, 0, 0.052), (-0.06, 0, 0.046),
       (0.0, 0, 0.045), (0.06, 0, 0.046), (YW - 0.02, 0, 0.052), (YW - 0.004, 0, 0.075), (YW - 0.004, 0, AXIS + 0.02)]
dense = tk.densify(pts, 6)
# a strap: sweep a flat rectangle along the path (in the xz plane), 3 cm deep in y, 4 mm thick
import bpy, bmesh
from mathutils import Vector
me = bpy.data.meshes.new('yoke')
bm = bmesh.new()
rings = []
for i, p in enumerate(dense):
    p = Vector(p[:3])
    a = Vector(dense[max(i - 1, 0)][:3]); b = Vector(dense[min(i + 1, len(dense) - 1)][:3])
    t = (b - a).normalized()
    n = Vector((-t.z, 0, t.x))           # across the strap, in the xz plane
    ring = [bm.verts.new(p + n * sx * 0.004 + Vector((0, sy * 0.017, 0))) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    rings.append(ring)
for r0, r1 in zip(rings[:-1], rings[1:]):
    for k in range(4):
        bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k]))
bm.faces.new(list(reversed(rings[0])))
bm.faces.new(rings[-1])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new('yoke', me); c.objects.link(ob); me.materials.append(steel)
# rounded ends of the arms round the axis
for sx in (-1, 1):
    tk.lathe('arm_end', [(0.0, -0.004), (0.017, -0.004), (0.017, 0.004), (0.0, 0.004)], (sx * (YW - 0.004), 0, AXIS), steel, c, segs=28, axis='x', resample=0)
    # the big knurled tilt knob outside each arm
    tk.lathe("knob", [(0.0, 0.0), (0.022, 0.0), (0.024, sx * 0.004), (0.024, sx * 0.016), (0.02, sx * 0.02), (0.0, sx * 0.021)], (sx * YW, 0, AXIS), dark, c, segs=36, axis="x", resample=0)
    for i in range(18):                # knurls round it
        a = 2 * math.pi * i / 18
        b = tk.box('knurl', -0.002, -0.0012, -0.0012, 0.014, 0.0012, 0.0012, rubber, c)
        for v in b.data.vertices:
            y, z = v.co.y, v.co.z
            v.co.y = y + math.cos(a) * 0.0245
            v.co.z = z + math.sin(a) * 0.0245 + AXIS
            v.co.x = sx * (YW + 0.003 + v.co.x)
# the projector body, built level about the axis and then tipped up
TILT = -12      # (negative x turn: the front tips up)
parts = []
BX, BY0, BY1, BZ0, BZ1 = 0.1, -0.1, 0.085, AXIS - 0.05, AXIS + 0.055
parts.append(tk.box('body', -BX, BY0, BZ0, BX, BY1, BZ1, body, c, bevel=0.014, segs=4))
parts.append(tk.box('top_trim', -BX + 0.012, BY0 + 0.02, BZ1 - 0.001, BX - 0.012, BY1 - 0.02, BZ1 + 0.003, trim, c, bevel=0.0015, segs=1))
# side heat-sink fins
for sx in (-1, 1):
    for i in range(9):
        z = BZ0 + 0.014 + i * 0.0095
        parts.append(tk.box('fin', sx * BX - 0.002 if sx > 0 else -BX - 0.012, BY0 + 0.03, z, sx * BX + 0.012 if sx > 0 else -BX + 0.002, BY1 - 0.025, z + 0.0035, fin, c))
# the front: an ivory bezel, the dark aperture window, and behind it the emitters and prism
FY = BY0 - 0.001
WX0, WX1, WZ0, WZ1 = -0.06, 0.06, BZ0 + 0.028, BZ1 - 0.026      # the window
OX0, OX1, OZ0, OZ1 = -0.075, 0.075, BZ0 + 0.016, BZ1 - 0.014      # the bezel round it
for (x0, x1, z0, z1) in ((OX0, OX1, OZ0, WZ0), (OX0, OX1, WZ1, OZ1), (OX0, WX0, WZ0, WZ1), (WX1, OX1, WZ0, WZ1)):
    parts.append(tk.box("bezel", x0, FY - 0.01, z0, x1, FY + 0.004, z1, trim, c, bevel=0.003, segs=2))
parts.append(tk.box('window_back', WX0, FY - 0.001, WZ0, WX1, FY + 0.003, WZ1, dark, c))
for i, m in enumerate((red, green, blue)):
    parts.append(tk.blob('emitter', (-0.03 + i * 0.03, FY - 0.006, AXIS + 0.004), (0.006, 0.003, 0.006), m, c, segs=12, rings=8))
    parts.append(tk.lathe('emitter_rim', [(0.0, 0.0), (0.009, 0.0), (0.009, -0.004), (0.0, -0.004)], (-0.03 + i * 0.03, FY - 0.003, AXIS + 0.004), steel, c, segs=16, axis='y', resample=0))
prism = tk.box('prism', 0.045, FY - 0.009, AXIS - 0.006, 0.055, FY - 0.003, AXIS + 0.014, gold, c, bevel=0.001, segs=1)
tk.rot(prism, ry=45)
parts.append(prism)
# a warning stripe under the window
for i in range(9):
    s = tk.box('stripe', -0.058 + i * 0.0135, FY - 0.0105, BZ0 + 0.019, -0.052 + i * 0.0135, FY - 0.0085, BZ0 + 0.0235, stripe if i % 2 == 0 else dark, c)
    parts.append(s)
# the back: a fan grille, a display, a sound-sensor hole and two knobs
BK = BY1 + 0.001
parts.append(tk.lathe('fan_well', [(0.0, 0.0), (0.033, 0.0), (0.033, -0.003), (0.0, -0.003)], (-0.045, BK + 0.003, AXIS), dark, c, segs=36, axis='y', resample=0))
for r in (0.012, 0.021, 0.03):
    parts.append(tk.arc('grille', (-0.045, BK + 0.002, AXIS), r, 0, 360, 0.0016, steel, c, plane='xz', steps=24, segs=6))
parts.append(tk.rod('grille_bar', (-0.078, BK + 0.002, AXIS), (-0.012, BK + 0.002, AXIS), 0.0016, steel, c))
parts.append(tk.rod('grille_bar', (-0.045, BK + 0.002, AXIS - 0.033), (-0.045, BK + 0.002, AXIS + 0.033), 0.0016, steel, c))
parts.append(tk.box('display', 0.015, BK - 0.001, AXIS + 0.012, 0.075, BK + 0.004, AXIS + 0.034, screen, c, bevel=0.002, segs=1))
for i, x in enumerate((0.028, 0.062)):
    parts.append(tk.lathe('rear_knob', [(0.0, 0.0), (0.009, 0.0), (0.009, 0.01), (0.007, 0.013), (0.0, 0.0135)], (x, BK, AXIS - 0.018), trim, c, segs=20, axis='y', resample=0))
parts.append(tk.lathe('mic', [(0.0, 0.0), (0.005, 0.0), (0.005, -0.002), (0.0, -0.002)], (0.0, BK + 0.002, AXIS - 0.03), dark, c, segs=16, axis='y', resample=0))
# the pivot bosses on the body's sides (the yoke's bolts go into these)
for sx in (-1, 1):
    parts.append(tk.lathe('boss', [(0.0, 0.0), (0.014, 0.0), (0.014, 0.008), (0.0, 0.008)], (-BX - 0.008 if sx < 0 else BX, 0, AXIS), steel, c, segs=24, axis='x', resample=0))
for p in parts:
    tk.rot(p, rx=TILT, pivot=(0, 0, AXIS))
# the aperture's middle, tipped the same way
a = math.radians(TILT)
py, pz = FY - 0.012, AXIS + 0.004 - AXIS
K.mark('aperture', (0, py * math.cos(a) - pz * math.sin(a), AXIS + py * math.sin(a) + pz * math.cos(a)))

K.finish()
