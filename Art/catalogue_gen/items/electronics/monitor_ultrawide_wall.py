import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy, bmesh
import cat_kit as K
tk = K.start('monitor_ultrawide_wall')
M = tk.mat
c = tk.col('item')

black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
screen = M('pc_screen', '#3A4A6B', rough=0.12, paint=0.03)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)

# A 34 inch, 21:9 curved monitor (1800R) on an arm from a wall plate. Front faces -y; the wall is at the back (+y).
W, H, R = 0.82, 0.355, 1.8          # panel width along the curve, height, radius of the curve
Z0 = 0.0                            # bottom edge of the panel
HALF = W / 2 / R                    # half the arc, in radians


def curved(name, half_w, z0, z1, y_front, thick, material, steps=28, inset=0.0):
    """A slab bent round a vertical axis in front of the monitor: its ends come towards the viewer."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    cols = []
    a_half = half_w / R
    for i in range(steps + 1):
        a = -a_half + 2 * a_half * i / steps
        x = R * math.sin(a)
        y = y_front - R * (1 - math.cos(a))
        nx, ny = -math.sin(a), math.cos(a)          # pointing to the back of the slab at this point
        f0 = bm.verts.new((x, y, z0)); f1 = bm.verts.new((x, y, z1))
        b0 = bm.verts.new((x + nx * thick, y + ny * thick, z0)); b1 = bm.verts.new((x + nx * thick, y + ny * thick, z1))
        cols.append((f0, f1, b0, b1))
    for i in range(steps):
        p, q = cols[i], cols[i + 1]
        bm.faces.new((p[0], q[0], q[1], p[1]))      # front
        bm.faces.new((q[2], p[2], p[3], q[3]))      # back
        bm.faces.new((p[1], q[1], q[3], p[3]))      # top
        bm.faces.new((q[0], p[0], p[2], q[2]))      # bottom
    bm.faces.new((cols[0][0], cols[0][1], cols[0][3], cols[0][2]))
    bm.faces.new((cols[-1][1], cols[-1][0], cols[-1][2], cols[-1][3]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    c.objects.link(ob)
    ob.data.materials.append(material)
    for poly in me.polygons:
        poly.use_smooth = False
    return ob


# the case: a slim shell with a slightly thicker belly behind the middle (where the electronics are)
body = curved('Case', W / 2, Z0, Z0 + H, 0.0, 0.016, black)
bev = body.modifiers.new('bevel', 'BEVEL'); bev.width = 0.004; bev.segments = 2; bev.limit_method = 'ANGLE'
belly = curved('Belly', W * 0.33, Z0 + 0.05, Z0 + H - 0.05, 0.014, 0.022, dark, steps=16)
bev = belly.modifiers.new('bevel', 'BEVEL'); bev.width = 0.008; bev.segments = 3; bev.limit_method = 'ANGLE'
# the picture: thin bezels on three sides, a slightly deeper chin; stands a hair proud of the case
curved('pc_screen', W / 2 - 0.007, Z0 + 0.022, Z0 + H - 0.007, -0.0015, 0.0012, screen, steps=28)
# chin details: a small logo bar and the power light at the right
tk.box('LogoBar', -0.03, -0.0025, Z0 + 0.008, 0.03, 0.0, Z0 + 0.014, chrome, c, bevel=0.001, segs=1)
xr = R * math.sin(HALF * 0.93)
yr = -R * (1 - math.cos(HALF * 0.93))
tk.blob('PowerLight', (xr, yr - 0.002, Z0 + 0.011), (0.004, 0.002, 0.004), led, c, segs=10, rings=6)
# air slots along the top of the belly
for k in range(9):
    x = -0.12 + k * 0.03
    tk.box('Slot', x - 0.009, 0.0375, Z0 + H - 0.075, x + 0.009, 0.039, Z0 + H - 0.066, black, c, bevel=0.001, segs=1)

# the mount: square plate on the back of the monitor, a ball joint, a two-part arm, and the plate on the wall
ZC = Z0 + H / 2
WALL = 0.16                          # how far the wall is behind the front of the panel's middle
tk.box('VesaPlate', -0.06, 0.036, ZC - 0.06, 0.06, 0.046, ZC + 0.06, dark, c, bevel=0.004, segs=2)
for sx in (-1, 1):
    for sz in (-1, 1):
        tk.rod('VesaScrew', (sx * 0.045, 0.045, ZC + sz * 0.045), (sx * 0.045, 0.049, ZC + sz * 0.045), 0.005, chrome, c, segs=10)
tk.blob('Joint', (0.0, 0.062, ZC), (0.022, 0.022, 0.022), chrome, c, segs=18, rings=12)
tk.box('ArmFront', -0.018, 0.062, ZC - 0.02, 0.018, 0.115, ZC + 0.02, dark, c, bevel=0.006, segs=3)
tk.rod('Elbow', (0.0, 0.115, ZC - 0.028), (0.0, 0.115, ZC + 0.028), 0.022, chrome, c, segs=18)
tk.box('ArmBack', -0.018, 0.115, ZC - 0.02, 0.018, WALL - 0.012, ZC + 0.02, dark, c, bevel=0.006, segs=3)
tk.box('WallPlate', -0.055, WALL - 0.012, ZC - 0.1, 0.055, WALL, ZC + 0.1, dark, c, bevel=0.004, segs=2)
for sz in (-1, 1):
    tk.rod('WallScrew', (0.0, WALL - 0.016, ZC + sz * 0.08), (0.0, WALL - 0.012, ZC + sz * 0.08), 0.006, chrome, c, segs=10)
# the cable, dropping from the belly to the wall plate
tk.rod('Cable1', (0.03, 0.036, ZC - 0.07), (0.03, 0.09, ZC - 0.12), 0.004, black, c, segs=8)
tk.rod('Cable2', (0.03, 0.09, ZC - 0.12), (0.03, WALL - 0.004, ZC - 0.09), 0.004, black, c, segs=8)
K.finish()
