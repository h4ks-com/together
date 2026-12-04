"""Headless job: fabric for the bedroom, bathroom and kitchen. A duvet and pillows on the bed, curtains gathered on
their rods, towels over the rail, the shower curtain, the bathrobe hung by its neck, a tea towel on the oven handle.
Run:  blender -b -P job_soft_rest.py"""
import bpy, sys, os, time, math, random

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.append(HERE)
import tk, cloth, soft, folds, garments
from garments import Spec

M = tk.mat
V = tk.Vector
T0 = time.time()
c = tk.col('Soft_Rest')


def log(msg):
    print('[soft] %5.0fs  %s' % (time.time() - T0, msg), flush=True)


def solid(*a):
    return cloth.collider(tk.box('tmp', *a, None, c))


tmp = []
final = []

# ======================================================================== bedroom
duvet = M('fabric_duvet_bed', '#FFC2CB', paint=0.05, scale=4)
duvet_s = M('fabric_duvet_bed_stripe', '#FFF3F1', paint=0.03, scale=4)
linen = M('fabric_linen_white', '#FFF9F5', paint=0.03, scale=5)
rose = M('fabric_rose', '#FF8899', paint=0.07, scale=6)
lav = M('ink_4', '#C9A0DC', paint=0.03)
curtain_p = M('fabric_curtain_pink', '#FFC2CB', paint=0.05, scale=4)
sheer = M('fabric_sheer', '#FFF4F2', paint=0.02, scale=4)

BX0, BX1, BY0, BY1 = 9.28, 11.44, 8.6, 10.4
tmp += [solid(8, 4.5, -0.1, 13, 10.5, 0),                                   # floor
        solid(BX0 + 0.14, BY0 + 0.03, 0.08, BX1 - 0.03, BY1 - 0.03, 0.56),  # mattress and base
        solid(BX0 - 0.02, BY0 - 0.02, 0.1, BX0 + 0.15, BY1, 1.32),          # headboard
        solid(8, 10.42, 0, 13, 10.6, 4), solid(12.92, 4.5, 0, 13.1, 10.5, 4),
        solid(9.14, 10.2, 0.44, 11.86, 10.42, 0.5)]                          # the bay sill

# pillows first: stuffed cases dropped against the headboard
pill = []
loops = {}
for i, (y0, y1) in enumerate(((BY0 + 0.1, BY0 + 0.86), (BY0 + 0.94, BY1 - 0.1))):
    ob, top, bot = soft.cushion_shell('Bed_Pillow_%d' % (i + 1), BX0 + 0.2, y0, 0.6, BX0 + 0.66, y1, 0.69, c, linen, cell=0.03)
    tk.rot(ob, ry=-12)
    pill.append(ob)
    loops[ob.name] = (top,)
soft.stuff(pill, frames=70, pressure=2.4, mass=0.25, bending=1.5, stiffness=10, spring=4.0)
for ob in pill:
    tmp.append(cloth.collider(ob, 0.006))
extras = []
for i, (y, s, m, rz) in enumerate(((BY0 + 0.5, 0.36, rose, 12), (BY0 + 1.25, 0.34, lav, -15))):
    ob, top, bot = soft.cushion_shell('Bed_Cushion_%d' % (i + 1), BX0 + 0.62, y - s / 2, 0.66, BX0 + 0.72, y + s / 2, 0.66 + s, c, m, cell=0.03)
    tk.rot(ob, ry=-22)
    tk.rot(ob, rz=rz)
    extras.append(ob)
    loops[ob.name] = (top,)
soft.stuff(extras, frames=90, pressure=2.6, mass=0.2, bending=2.0, stiffness=10, spring=5.0)
for ob in extras:
    tmp.append(cloth.collider(ob, 0.005))
log('pillows on the bed')

# the duvet: a wide quilt thrown over the bed, hanging off the open side and the foot
NU, NV = 62, 66
quilt = cloth.panel('Bed_Duvet', ((BX0 + 0.72 + BX1 + 0.12) / 2, (BY0 - 0.3 + BY1) / 2 - 0.02, 0.74), (1, 0, 0), (0, 1, 0), BX1 + 0.12 - (BX0 + 0.72), BY1 - BY0 + 0.3,
                    NU, NV, c, material=duvet, stripe=lambda i, j: i < 5, stripe_material=duvet_s,
                    )
for t_ in tmp:
    if t_.collision:
        t_.collision.cloth_friction = 60     # bedding grips the bed
cloth.simulate([quilt], frames=46, bending=1.0, mass=0.45, stiffness=6.0)
cloth.finish(quilt, 0.045)
final.append(quilt)
log('duvet thrown over the bed')

# curtains: east window, and the sheers framing the bed nook (they come to rest on the bed)
cur = [soft.gathered_curtain('Bedroom_Curtain_E1', (12.84, 6.34, 2.5), (12.84, 6.86, 2.5), 1.78, c, curtain_p),
       soft.gathered_curtain('Bedroom_Curtain_E2', (12.84, 7.54, 2.5), (12.84, 8.06, 2.5), 1.78, c, curtain_p),
       soft.gathered_curtain('BedNook_Sheer_L', (9.5, 9.7, 2.5), (9.87, 9.7, 2.5), 2.42, c, sheer, fullness=2.2, rings=7),
       soft.gathered_curtain('BedNook_Sheer_R', (11.1, 9.7, 2.5), (11.47, 9.7, 2.5), 2.42, c, sheer, fullness=2.2, rings=7)]
tmp.append(cloth.collider(tk.box('tmp', BX0 + 0.14, BY0 + 0.03, 0.5, BX1 + 0.1, BY1, 0.64, None, c)))   # the made bed, for the sheers
cloth.simulate(cur, frames=120, bending=0.5, mass=0.2, stiffness=6.0)
for ob in cur:
    cloth.finish(ob, 0.005)
final += cur
log('bedroom curtains hung')

# ======================================================================== bathroom
towel = M('fabric_towel', '#FFD9DE', paint=0.05, scale=8)
towel_s = M('fabric_towel_stripe', '#FFFDF6', paint=0.03, scale=8)
towel2 = M('fabric_towel_mint', '#B7E0D2', paint=0.05, scale=8)
shower = M('fabric_shower', '#D9C2EE', paint=0.05, scale=6)
robe_m = M('fabric_lilac_robe', '#D9C2EE', paint=0.05, scale=6)
tmp += [solid(8, 4.42, 0, 13, 4.6, 3), solid(12.92, 1.5, 0, 13.1, 4.5, 3), solid(8, 1.5, -0.1, 13, 4.5, 0),
        solid(11.05, 3.55, 0, 12.9, 4.42, 0.6)]
rail = cloth.collider(tk.rod('tmp', (9.95, 4.36, 1.2), (10.85, 4.36, 1.2), 0.014, None, c, segs=12), 0.004)
tmp.append(rail)
tw = []
for i, (x, w, ln, m) in enumerate(((10.2, 0.34, 1.05, towel), (10.62, 0.32, 0.86, towel2))):
    nv = int(ln / 0.02)
    mid = int(nv * (0.46 if i == 0 else 0.5))
    ob = cloth.panel('Towel_%d' % (i + 1), (x, 4.36, 1.217), (1, 0, 0), (0, 1, 0), w, ln, int(w / 0.02), nv, c,
                     pin=lambda a, b, mid=mid: abs(b - mid) <= 1, material=m,
                     stripe=lambda a, b, nv=nv: b in (3, 4, 5, 8, nv - 4, nv - 5, nv - 6, nv - 9), stripe_material=towel_s)
    tw.append(ob)
cloth.simulate(tw, frames=110, bending=0.5, mass=0.4, stiffness=5.0)
for ob in tw:
    cloth.finish(ob, 0.014)
final += tw
log('towels over the rail')

sh = soft.gathered_curtain('ShowerCurtain', (11.03, 3.5, 2.04), (11.75, 3.5, 2.04), 1.82, c, shower, fullness=2.6, rings=8)
cloth.simulate([sh], frames=110, bending=0.8, mass=0.2, stiffness=8.0)
cloth.finish(sh, 0.004)
final.append(sh)
log('shower curtain hung')
if os.environ.get('ONLY') == 'a':     # just the bed, towels and shower curtain
    final_a = list(final)

    def _save_a():
        out = list(final_a)
        for ob in pill + extras:
            ob.modifiers.clear()
            out.extend(soft.upholster(ob, loops[ob.name], ob.data.materials[0], c, piping=0.004))
        folds.bake([o for o in out if '_piping_' not in o.name and o.name[:3] != 'tmp'])
        lib = os.path.join(HERE, 'out', 'soft_rest_a.blend')
        bpy.data.libraries.write(lib, set(out), fake_user=True)
        log('wrote %s (%d objects)' % (lib, len(out)))
    _save_a()
    sys.exit(0)

rs = Spec(sleeve_slope=1.4, length=1.05, flare=0.08, collar=0.07, pockets='patch', thickness=0.014, mass=0.42, bending=1.6, stiffness=12)
robe = garments.cut_and_sew('Bathrobe', rs, (12.92 - 0.075, 2.17, 1.83), (0, -1, 0), (-1, 0, 0), c, [robe_m, lav, lav])
garments.pin_where(robe, lambda fr, u, d: (not fr) and abs(u) < 0.065 and 0 <= d < 0.1)
tmp.append(cloth.collider(tk.rod('tmp', (12.92, 2.17, 1.8), (12.82, 2.17, 1.77), 0.012, None, c, segs=10), 0.004))
garments.drape(robe, rs, 240)
garments.tailor(robe, rs, M('fabric_towel', ''))
final.append(robe)
log('bathrobe hung by its neck')

# ======================================================================== kitchen
gingham = M('fabric_gingham', '#F7B7B0', paint=0.05, scale=7)
tea = M('fabric_teatowel', '#FFF6E6', paint=0.04, scale=8)
tea_s = M('fabric_teatowel_stripe', '#EE5577', paint=0.04, scale=8)
kc = [soft.gathered_curtain('Kitchen_Curtain_W1', (0.16, 1.1, 2.49), (0.16, 1.64, 2.49), 0.76, c, gingham, rings=7),
      soft.gathered_curtain('Kitchen_Curtain_W2', (0.16, 2.76, 2.49), (0.16, 3.3, 2.49), 0.76, c, gingham, rings=7),
      soft.gathered_curtain('Kitchen_Curtain_S1', (1.9, 0.16, 2.49), (2.4, 0.16, 2.49), 0.76, c, gingham, rings=7),
      soft.gathered_curtain('Kitchen_Curtain_S2', (3.2, 0.16, 2.49), (3.7, 0.16, 2.49), 0.76, c, gingham, rings=7)]
tmp += [solid(-0.1, 0, 0, 0.08, 4.5, 3), solid(0, -0.1, 0, 6, 0.08, 3)]
cloth.simulate(kc, frames=90, bending=0.5, mass=0.2, stiffness=6.0)
for ob in kc:
    cloth.finish(ob, 0.005)
final += kc
tmp += [solid(4.01, 0.08, 0, 4.61, 0.7, 0.93)]
tmp.append(cloth.collider(tk.rod('tmp', (4.1, 0.722, 0.692), (4.52, 0.722, 0.692), 0.013, None, c, segs=12), 0.004))
nv = 36
tt = cloth.panel('TeaTowel', (4.36, 0.722, 0.716), (1, 0, 0), (0, 1, 0), 0.26, 0.72, 13, nv, c, pin=lambda a, b: abs(b - 17) <= 1, material=tea,
                 stripe=lambda a, b: b in (2, 3, 6, nv - 3, nv - 4, nv - 7) or a in (2, 10), stripe_material=tea_s)
cloth.simulate([tt], frames=100, bending=0.3, mass=0.3, stiffness=5.0)
cloth.finish(tt, 0.008)
final.append(tt)
log('kitchen curtains and tea towel')

def save(tag):
    out = list(final)
    for ob in pill + extras:
        ob.modifiers.clear()
        out += soft.upholster(ob, loops[ob.name], ob.data.materials[0], c, piping=0.004)
    keep = {o.name for o in out}
    for o in tmp:
        if o.name in keep:
            continue
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)
    folds.bake([o for o in out if '_piping_' not in o.name])
    lib = os.path.join(HERE, 'out', 'soft_rest%s.blend' % tag)
    bpy.data.libraries.write(lib, set(out), fake_user=True)
    log('wrote %s (%d objects)' % (lib, len(out)))


save('')
