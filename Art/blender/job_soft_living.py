"""Headless job: the living room's soft goods. Sofa seat and back cushions stuffed and settled into the frame, throw
pillows dropped onto them, a blanket thrown over the corner, and the balcony curtains gathered on their rod.
Run:  blender -b -P job_soft_living.py"""
import bpy, sys, os, time, math, runpy, random

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.append(HERE)
import tk, cloth, soft, folds

M = tk.mat
V = tk.Vector
T0 = time.time()


def log(msg):
    print('[soft] %5.0fs  %s' % (time.time() - T0, msg), flush=True)


sc = bpy.data.scenes.new('Together_Apartment') if 'Together_Apartment' not in bpy.data.scenes else bpy.data.scenes['Together_Apartment']
if bpy.context.window:
    bpy.context.window.scene = sc
c = tk.col('Soft_Living')
tk.REAL_SOFT = True
runpy.run_path(os.path.join(HERE, 'b10_sofa.py'))          # the frame only
frame = bpy.data.objects['Sofa_U']
cloth.collider(frame, 0.006)
floor = cloth.collider(tk.box('tmp_floor', 0, 4.5, -0.1, 8, 10.5, 0, None, c))
wallN = cloth.collider(tk.box('tmp_wallN', 0, 10.42, 0, 8, 10.6, 3, None, c))

oat = M('fabric_oatmeal', '#DDD2C6', paint=0.06, scale=5)
pipe = M('fabric_oatmeal_piping', '#C9BBAA', paint=0.04, scale=5)
sage = M('fabric_sage', '#99BB77', paint=0.07, scale=6)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
creamf = M('fabric_cream', '#F2DCC4', paint=0.06, scale=6)
blanket_m = M('fabric_blanket', '#F2A0A8', paint=0.06, scale=5)
blanket_s = M('fabric_blanket_stripe', '#FFF3E6', paint=0.04, scale=5)
curtain_m = M('fabric_curtain', '#FBE9DC', paint=0.04, scale=4)

X0, X1, Y0, Y1 = 2.7, 5.6, 5.9, 9.5
A, SH, BK = 0.95, 0.44, 0.24
mid = (X0 + X1 - 1.0) / 2
seats = [(X1 - 1.0, Y0 + BK, X1 - BK, Y0 + A), (X1 - 1.0, Y0 + A, X1 - BK, (Y0 + Y1) / 2), (X1 - 1.0, (Y0 + Y1) / 2, X1 - BK, Y1 - A),
         (X1 - 1.0, Y1 - A, X1 - BK, Y1 - BK), (X0 + 0.05, Y0 + BK, mid, Y0 + A), (mid, Y0 + BK, X1 - 1.0, Y0 + A),
         (X0 + 0.05, Y1 - A, mid, Y1 - BK), (mid, Y1 - A, X1 - 1.0, Y1 - BK)]

# ---- seat cushions: stuffed cases dropped into the frame, settling against each other ----
made = []
loops = {}
for i, (a, b, d, e) in enumerate(seats):
    ob, top, bot = soft.cushion_shell('Sofa_Seat_%d' % (i + 1), a + 0.035, b + 0.035, 0.35, d - 0.035, e - 0.035, 0.45, c, oat)
    made.append(ob)
    loops[ob.name] = (top, bot)
soft.stuff(made, frames=70, pressure=1.8, mass=0.4, bending=8.0, spring=4.0)
log('seat cushion thickness %.3f m' % (max(v.co.z for v in made[0].data.vertices) - min(v.co.z for v in made[0].data.vertices)))
for ob in made:
    cloth.collider(ob, 0.006)
log('seat cushions settled')
seat_objs = list(made)

# ---- back cushions: lean them against the rails and let them slump onto the seats ----
backs = []
n = 4
L = (Y1 - Y0 - 2 * BK - 0.3) / n
for i in range(n):
    y0 = Y0 + BK + 0.15 + i * L + 0.012
    ob, top, bot = soft.cushion_shell('Sofa_Back_%d' % (i + 1), X1 - BK - 0.2, y0 + 0.02, SH + 0.1, X1 - BK - 0.04, y0 + L - 0.044, SH + 0.5, c, oat)
    soft.pin_if(ob, lambda co: co.z < SH + 0.125 or co.x > X1 - BK - 0.052)
    tk.rot(ob, ry=-7)
    backs.append(ob)
    loops[ob.name] = (top, bot)
for i in range(2):
    a = X0 + 0.1 + i * (mid - X0 - 0.05)
    d = a + (mid - X0 - 0.07)
    for j, (yy0, yy1, lean) in enumerate(((Y0 + BK + 0.02, Y0 + BK + 0.2, -7), (Y1 - BK - 0.2, Y1 - BK - 0.02, 7))):
        ob, top, bot = soft.cushion_shell('Sofa_Back_%d' % (5 + i * 2 + j), a + 0.02, yy0 + 0.02, SH + 0.1, d - 0.02, yy1 - 0.02 + 0.02, SH + 0.5, c, oat)
        back_y = (yy0 + 0.02) if lean < 0 else yy1
        soft.pin_if(ob, lambda co: co.z < SH + 0.125 or abs(co.y - back_y) < 0.012)
        tk.rot(ob, rx=lean)
        backs.append(ob)
        loops[ob.name] = (top, bot)
soft.stuff(backs, frames=80, pressure=1.8, mass=0.35, bending=7.0, spring=4.0)
for ob in backs:
    cloth.collider(ob, 0.006)
log('back cushions settled')

# ---- throw pillows: dropped where someone left them ----
random.seed(5)
throws = []
spots = [(X0 + 0.45, Y0 + BK + 0.36, 0.44, sage, 8), (X0 + 1.0, Y0 + BK + 0.4, 0.38, rose, -20), (X1 - BK - 0.45, Y1 - BK - 0.55, 0.44, creamf, 50),
         (X0 + 0.55, Y1 - BK - 0.36, 0.42, sage, 170), (X1 - BK - 0.45, Y0 + 1.55, 0.4, rose, 95)]
for i, (x, y, s, m, rz) in enumerate(spots):
    if i in (1, 3):      # left lying flat on the seat
        ob, top, bot = soft.cushion_shell("ThrowPillow_%d" % (i + 1), x - s / 2, y - s / 2, 0.52, x + s / 2, y + s / 2, 0.62, c, m, cell=0.03)
        tk.rot(ob, rz=rz)
    else:                # propped against the back cushions
        ob, top, bot = soft.cushion_shell("ThrowPillow_%d" % (i + 1), x - s / 2, y - 0.05, 0.5, x + s / 2, y + 0.05, 0.5 + s, c, m, cell=0.03)
        soft.pin_if(ob, lambda co: co.z < 0.525)
        tk.rot(ob, rx=20, pivot=(x, y, 0.5))      # top leans toward -y before the turn below, which points that at the back cushion
        tk.rot(ob, rz=rz, pivot=(x, y, 0.5))
    throws.append(ob)
    loops[ob.name] = (top,)
soft.stuff(throws, frames=100, pressure=2.6, mass=0.2, bending=2.0, stiffness=10, spring=5.0)
for ob in throws:
    cloth.collider(ob, 0.005)
log('throw pillows landed')

# ---- a blanket thrown over the corner of the sofa ----
blanket = cloth.panel('Blanket', (5.25, 8.7, 1.12), (1, 0.15, 0), (-0.15, 1, 0), 1.25, 1.5, 44, 52, c, material=blanket_m,
                      stripe=lambda i, j: i % 8 == 0, stripe_material=blanket_s)
cloth.simulate([blanket], frames=120, bending=0.25, mass=0.3, stiffness=4.0)
cloth.finish(blanket, 0.012)
log('blanket draped')

# ---- balcony curtains: wide cloth gathered onto the rod, drawn to each side ----
ROD_Y, ROD_Z = 10.33, 2.585
curtains = [soft.gathered_curtain('Curtain_L', (0.64, ROD_Y, ROD_Z), (1.5, ROD_Y, ROD_Z), 2.52, c, curtain_m),
            soft.gathered_curtain('Curtain_R', (4.5, ROD_Y, ROD_Z), (5.36, ROD_Y, ROD_Z), 2.52, c, curtain_m)]
cloth.simulate(curtains, frames=110, bending=0.6, mass=0.22, stiffness=6.0, self_collide=True)
for ob in curtains:
    cloth.finish(ob, 0.006)
log('curtains hung')

final = []
for ob in seat_objs + backs + throws:
    ob.modifiers.clear()
    final += soft.upholster(ob, loops[ob.name], pipe if ob.name.startswith('Sofa_') else ob.data.materials[0], c)
final += [blanket] + curtains
for o in (floor, wallN):
    me = o.data
    bpy.data.objects.remove(o, do_unlink=True)
    bpy.data.meshes.remove(me)
frame.modifiers.clear()
folds.bake([o for o in final if not o.name.count('_piping_')] + [frame])
os.makedirs(os.path.join(HERE, 'out'), exist_ok=True)
lib = os.path.join(HERE, 'out', 'soft_living.blend')
bpy.data.libraries.write(lib, set(final), fake_user=True)
log('wrote %s (%d objects)' % (lib, len(final)))
