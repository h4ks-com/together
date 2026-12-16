"""The island city's things: vehicles, boats, trees, lamps, street furniture, landmarks. Real metres, on z = 0 (boats on
the waterline), x across, front towards -y for things that have one; vehicles run along x with their front at +x.
An item script is three lines:  import cat_kit as K, citythings;  tk = K.start('city_pine');  citythings.city_pine(tk);  K.finish()
Seat and stand positions of vehicles are written in WorkLog/city-things.md and also as marks."""
import bpy, bmesh, math, random
from mathutils import Vector
import cat_kit as K
import tk as _tk

tk = _tk
def V(*a):
    return Vector(a[0]) if len(a) == 1 else Vector(a)
_MT = {}


def C():
    return tk.col('item')


def M(name, hexcol, rough=0.6, paint=0.04, scale=4.0, emit=None, emit_strength=0.0):
    return tk.mat(name, hexcol, rough=rough, paint=paint, scale=scale, emit=emit, emit_strength=emit_strength)


def pal():
    """The shared materials (same name, same colour, in every item)."""
    return dict(
        cream=M('paint_city_cream', '#F2E8CF'), sage=M('paint_city_sage', '#8FBFB0'), coral=M('paint_city_coral', '#E8917F'),
        sky=M('paint_city_sky', '#8DB8DE'), butter=M('paint_city_butter', '#F2D98B'), mint=M('paint_city_mint', '#B5DEC6'),
        pink=M('paint_city_pink', '#EDB7C4'), white=M('paint_city_white', '#F7F4EC'), navy=M('paint_city_navy', '#3F5878'),
        brass=M('metal_city_brass', '#CFA95C', rough=0.3), chrome=M('metal_city_chrome', '#D5DAE0', rough=0.22),
        iron=M('metal_city_iron', '#3B3F4A', rough=0.5), steel=M('metal_city_steel', '#8E96A3', rough=0.4),
        wood=M('wood_city_oak', '#A9764A', rough=0.7, scale=10), pale=M('wood_city_pale', '#D9B98A', rough=0.7, scale=10),
        dark=M('wood_city_dark', '#6B4A36', rough=0.7, scale=10), teak=M('wood_city_teak', '#C28F57', rough=0.65, scale=10),
        glass=M('glass_clear', '#CFE6EE', rough=0.08, paint=0.0), rubber=M('rubber_city_black', '#2B2A30', rough=0.85, paint=0.02),
        leather=M('leather_city_tan', '#B97B4E', rough=0.55, scale=12), stone=M('stone_city_cream', '#E6DCC6', rough=0.9, scale=6),
        stone2=M('stone_city_grey', '#B9B5AE', rough=0.9, scale=6), rope=M('fabric_city_rope', '#D8C9A0', rough=0.9, scale=14),
        canvas=M('fabric_city_canvas', '#F4EEDC', rough=0.95, scale=14), red=M('paint_city_red', '#D9544F'),
        lamp=M('lamp_bulb', '#FFF1C2', emit='#FFE9A8', emit_strength=3.0),
        leaf=M('plant_city_leaf', '#7DB36E', rough=0.9, scale=5), leaf2=M('plant_city_leaf_deep', '#4F8F5E', rough=0.9, scale=5),
        pine=M('plant_city_pine', '#3F7A55', rough=0.9, scale=5), bark=M('wood_city_bark', '#7A5A44', rough=0.95, scale=8),
        palm=M('plant_city_palm', '#6BAE5A', rough=0.85, scale=5), water=M('stone_city_water', '#BFE3EA', rough=0.2),
        sand=M('stone_city_sand', '#E9D7A8', rough=0.95, scale=6), soil=M('stone_city_soil', '#7A5C48', rough=1.0, scale=6),
    )


# ---------------------------------------------------------------- solid-building helpers
def mesh(name, bm, mats, angle=40):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    C().objects.link(ob)
    for m in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(m)
    if angle:
        tk.autosmooth(ob, angle)
    return ob


def extrude(name, poly, axis, a, b, mat, angle=40):
    """A solid: the closed polygon `poly` ((u, v) points) extruded from a to b along `axis`.
    axis 'x': poly is (y, z); 'y': poly is (x, z); 'z': poly is (x, y)."""
    bm = bmesh.new()

    def P(u, v, w):
        return V((w, u, v)) if axis == 'x' else V((u, w, v)) if axis == 'y' else V((u, v, w))
    r0 = [bm.verts.new(P(u, v, a)) for u, v in poly]
    r1 = [bm.verts.new(P(u, v, b)) for u, v in poly]
    n = len(poly)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    f0 = bm.faces.new(r0)
    f1 = bm.faces.new(r1)
    bmesh.ops.triangulate(bm, faces=[f0, f1], quad_method='BEAUTY', ngon_method='EAR_CLIP')
    return mesh(name, bm, mat, angle)


def hbox(name, x0, y0, z0, x1, y1, z1, m, bevel=0.0, segs=1):
    if min(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)) < 7 * bevel:
        bevel = 0.0
    return tk.box(name, min(x0, x1), min(y0, y1), min(z0, z1), max(x0, x1), max(y0, y1), max(z0, z1), m, C(), bevel=bevel, segs=segs)


def cyl(x, y, z0, z1, r0, m, r1=None, segs=16):
    return tk.cyl('cyl', x, y, z0, z1, r0, r1, m, C(), segs=segs)


def rod(a, b, r, m, segs=8):
    return tk.rod('rod', a, b, r, m, C(), segs=min(segs, 6) if r < 0.02 else segs)


def tube(pts, r, m, segs=8):
    return tk.tube_path('tube', [tuple(p) for p in pts], r, m, C(), segs=segs)


def lathe(profile, pos, m, axis="z", segs=24, resample=0):
    return tk.lathe("lathe", profile, pos, m, C(), segs=segs, axis=axis, resample=resample)


def blob(loc, scale, m, segs=12, rings=8):
    return tk.blob('blob', loc, scale, m, C(), segs=segs, rings=rings)


def mirrored(fn, *a, **k):
    """Call fn with sign +1 and -1."""
    for s in (1, -1):
        fn(s, *a, **k)


def hull(name, length, beam, depth, sheer, thick, mat_out, mat_in, stations=18, rows=10, bow=2.0, stern=3.0, keel_lift=0.55, transom=0.0):
    """An open boat hull, hollow and watertight: stations along x (bow at +x), U sections, a skin `thick` thick.
    The deck line (gunwale) is at z = sheer at the middle and rises towards the ends; the keel is `depth` below z = 0."""
    bm = bmesh.new()
    L2 = length / 2.0

    def sec(i, inner):
        u = -1 + 2.0 * i / stations
        x = u * L2
        fall = (1 - abs(u) ** (bow if u > 0 else stern))
        w = max(beam / 2.0 * max(fall, 0.0) ** 0.6, 0.02 + (transom if u < 0 else 0.0) * (u < -0.97))
        if u < 0 and transom:
            w = max(w, transom * beam / 2.0 * min(1.0, (u + 1) * 12 + 0.2) * (1 if u > -1 else 1))
        zg = sheer + 0.16 * max(u, 0) ** 2.2 + 0.07 * max(-u, 0) ** 2.0
        zk = -depth * (1 - keel_lift * abs(u) ** 2.0) if abs(u) < 0.995 else -depth * (1 - keel_lift)
        pts = []
        for j in range(rows * 2 + 1):
            s = -1 + j / rows
            e = abs(s) ** 2.1
            if not inner:
                pts.append(V((x, s * w, zk + (zg - zk) * e)))
            else:
                wi = max(w - thick, 0.004)
                zi = zk + thick + (zg - zk - thick) * e
                pts.append(V((x, s * wi, zi)))
        return pts
    outer = [[bm.verts.new(p) for p in sec(i, False)] for i in range(stations + 1)]
    inner = [[bm.verts.new(p) for p in sec(i, True)] for i in range(stations + 1)]
    n = rows * 2
    for i in range(stations):
        for j in range(n):
            bm.faces.new((outer[i][j], outer[i + 1][j], outer[i + 1][j + 1], outer[i][j + 1]))
            bm.faces.new((inner[i][j + 1], inner[i + 1][j + 1], inner[i + 1][j], inner[i][j]))
        for j in (0, n):
            bm.faces.new((outer[i][j], outer[i + 1][j], inner[i + 1][j], inner[i][j]))
    for i in (0, stations):
        for j in range(n):
            bm.faces.new((outer[i][j], outer[i][j + 1], inner[i][j + 1], inner[i][j]))
    ob = mesh(name, bm, [mat_out, mat_in], 35)
    return ob


# ---------------------------------------------------------------- the tram
def city_tram(tk_):
    K.keep_origin()
    p = pal()
    body = p['cream']; low = p['sage']; trim = p['brass']; roofm = p['sky']
    HL, W2 = 7.0, 1.2                # half length, half width
    FL = 0.92                         # floor top
    DOORS = [(-5.3, 1.1), (-2.1, 1.1), (2.1, 1.1), (5.3, 1.1)]
    CARS = [(-7.0, -0.45), (0.45, 7.0)]
    # underframe, floor with wooden strips, skirts
    hbox('frame', -HL, -W2, 0.62, HL, W2, FL - 0.02, p['iron'])
    hbox('floor', -HL, -W2 + 0.06, FL - 0.02, HL, W2 - 0.06, FL, p['dark'])
    for k in range(-5, 6):
        hbox('duck', -HL + 0.1, k * 0.2 - 0.07, FL, HL - 0.1, k * 0.2 + 0.07, FL + 0.008, p['teak'])
    for s in (1, -1):
        hbox('skirt', -HL, s * (W2 - 0.04), 0.45, HL, s * W2, 0.72, low, bevel=0.015)
        hbox('skirtline', -HL, s * (W2 - 0.045), 0.7, HL, s * (W2 + 0.012), 0.73, trim)
    # side walls: lower panel, window posts, glass, upper band, door openings
    for s in (1, -1):
        yo, yi = s * W2, s * (W2 - 0.07)
        for (c0, c1) in CARS:
            m = 1 if c0 > 0 else -1
            cab = 6.45                              # cab's inside end
            segs = []
            edges = sorted([c0 + 0.0, c1] + [d[0] - d[1] / 2 for d in DOORS if c0 < d[0] < c1] + [d[0] + d[1] / 2 for d in DOORS if c0 < d[0] < c1])
            for a, b in zip(edges[0::2], edges[1::2]):
                segs.append((a, b))
            for a, b in segs:
                if b - a < 0.05:
                    continue
                hbox('panel', a, min(yo, yi), FL, b, max(yo, yi), 1.5, low, bevel=0.012)
                hbox('rail', a, s * (W2 - 0.075), 1.5, b, s * (W2 + 0.012), 1.56, trim)
                hbox('belt', a, min(yo, yi), 2.3, b, max(yo, yi), 2.62, body, bevel=0.012)
                hbox('beltl', a, s * (W2 - 0.075), 2.28, b, s * (W2 + 0.012), 2.32, trim)
                # window glass with posts every ~0.95 m
                nwin = max(1, int(round((b - a) / 0.95)))
                for q in range(nwin):
                    wa = a + (b - a) * q / nwin; wb = a + (b - a) * (q + 1) / nwin
                    hbox('glass', wa + 0.04, s * (W2 - 0.04), 1.56, wb - 0.04, s * (W2 - 0.03), 2.28, p['glass'])
                    hbox('sash', wa, s * (W2 - 0.07), 1.56, wa + 0.045, s * (W2 - 0.005), 2.28, body)
                    hbox('sashb', wa + 0.045, s * (W2 - 0.07), 2.19, wb - 0.045, s * (W2 - 0.005), 2.28 + 0.0, body)
                    hbox('sashl', wa + 0.045, s * (W2 - 0.07), 1.56, wb - 0.045, s * (W2 - 0.005), 1.64, body)
                hbox('sashe', b - 0.045, s * (W2 - 0.07), 1.56, b, s * (W2 - 0.005), 2.28, body)
            for dc, dw in DOORS:
                if not (c0 < dc < c1):
                    continue
                hbox('header', dc - dw / 2, min(yo, yi), 2.12, dc + dw / 2, max(yo, yi), 2.62, body, bevel=0.012)
                for e in (-1, 1):
                    hbox('jamb', dc + e * dw / 2 - 0.035, s * (W2 - 0.08), FL, dc + e * dw / 2 + 0.035, s * (W2 + 0.012), 2.12, trim)
                hbox('sill', dc - dw / 2, s * (W2 - 0.2), FL - 0.03, dc + dw / 2, s * (W2 + 0.0), FL, p['iron'])
                hbox('step', dc - dw / 2 + 0.05, s * (W2 - 0.34), 0.55, dc + dw / 2 - 0.05, s * (W2 - 0.02), 0.6, p['iron'])
                hbox('stepr', dc - dw / 2 + 0.05, s * (W2 - 0.34), 0.6, dc + dw / 2 - 0.05, s * (W2 - 0.3), 0.915, low)
                # folded door leaves pushed back to the posts, with small windows
                for e in (-1, 1):
                    hbox('leaf', dc + e * (dw / 2 - 0.06) - 0.03, s * (W2 - 0.16), FL + 0.04, dc + e * (dw / 2 - 0.06) + 0.03, s * (W2 - 0.1), 2.08, low)
                # vertical grab poles and a handle either side
                for e in (-1, 1):
                    rod(V((dc + e * (dw / 2 - 0.0), s * (W2 - 0.28), FL)), V((dc + e * dw / 2, s * (W2 - 0.28), 2.52)), 0.018, p['chrome'], 10)
    # ends of each car: the cab bulkhead with windscreen, and the gangway pass-through
    for m in (1, -1):
        xe = m * HL
        xi = m * (HL - 0.07)
        for sy in (1, -1):
            hbox('endpost', min(xe, xi), sy * (W2 - 0.2), FL, max(xe, xi), sy * W2, 2.62, body, bevel=0.012)
        hbox('endlow', min(xe, xi), -W2, FL, max(xe, xi), W2, 1.35, low, bevel=0.012)
        hbox('endtop', min(xe, xi), -W2, 2.35, max(xe, xi), W2, 2.62, body, bevel=0.012)
        hbox('endmid', min(xe, xi) + (0 if m > 0 else 0), -0.04, 1.35, max(xe, xi), 0.04, 2.35, body)
        for sy in (1, -1):
            a = sy * 0.04; b = sy * (W2 - 0.2)
            hbox('wind', min(xe, xi) + m * 0.0, min(a, b), 1.4, max(xe, xi) - 0.0 - (0.04 if m > 0 else -0.0), max(a, b), 2.32, p['glass'])
        hbox('bumper', min(xe, xe + m * 0.12), -W2 - 0.02, 0.5, max(xe, xe + m * 0.12), W2 + 0.02, 0.68, p['iron'], bevel=0.03)
        hbox('headband', min(xe, xe + m * 0.03), -W2 + 0.1, 0.9, max(xe, xe + m * 0.03), W2 - 0.1, 1.0, trim)
        for sy in (1, -1):
            blob(V((xe + m * 0.02, sy * 0.78, 1.18)), V(0.1, 0.1, 0.1), p['lamp'], 10, 5)
        hbox('dest', min(xe, xe + m * 0.03), -0.5, 2.38, max(xe, xe + m * 0.03), 0.5, 2.58, p['navy'], bevel=0.01)
        hbox('destg', min(xe, xe + m * 0.032), -0.44, 2.42, max(xe, xe + m * 0.032), 0.44, 2.54, p['butter'])
        # the car's rear/centre end: open frame
        xc = m * 0.45
        for sy in (1, -1):
            hbox('cpost', min(xc, xc + m * 0.07), sy * (W2 - 0.2), FL, max(xc, xc + m * 0.07), sy * W2, 2.62, body, bevel=0.012)
        hbox('chead', min(xc, xc + m * 0.07), -W2, 2.28, max(xc, xc + m * 0.07), W2, 2.62, body, bevel=0.012)
    # gangway bellows: ribs and walls round the joint
    for k in range(7):
        x = -0.45 + k * 0.15
        hbox('rib', x, -W2 + 0.2, FL, x + 0.05, W2 - 0.2, 2.29, p['iron'], bevel=0.01) if False else None
    for sy in (1, -1):
        hbox('bellw', -0.45, sy * (W2 - 0.2), FL, 0.45, sy * (W2 - 0.14), 2.3, p['iron'])
    hbox('bellt', -0.45, -W2 + 0.2, 2.24, 0.45, W2 - 0.2, 2.3, p['iron'])
    for k in range(7):
        x = -0.45 + k * 0.15
        for sy in (1, -1):
            hbox('ribs', x, sy * (W2 - 0.22), FL, x + 0.05, sy * (W2 - 0.12), 2.32, p['rubber'], bevel=0.01)
        hbox('ribt', x, -W2 + 0.2, 2.26, x + 0.05, W2 - 0.2, 2.34, p['rubber'], bevel=0.01)
    hbox('turntable', -0.45, -W2 + 0.2, FL, 0.45, W2 - 0.2, FL + 0.012, p['steel'])
    # roof: curved shell with a raised lantern strip, per car
    arch = []
    for i in range(13):
        a = math.pi * i / 12
        arch.append((-W2 - 0.02 + (2 * W2 + 0.04) * (1 - math.cos(a)) / 2, 2.6 + 0.34 * math.sin(a) ** 0.9))
    outer = arch
    inner = [(y * 0.96, z - 0.05) for y, z in reversed(arch)]
    for (c0, c1) in CARS:
        extrude('roof', outer + inner, 'x', c0 - 0.0, c1 + 0.0, roofm, 50)
        # lantern clerestory ridge
        lant = [(-0.55, 2.93), (-0.45, 3.04), (0.45, 3.04), (0.55, 2.93)]
        extrude('lantern', lant, 'x', c0 + 0.35, c1 - 0.35, body, 40)
        for k in range(int((c1 - c0) / 0.6) - 1):
            xx = c0 + 0.5 + k * 0.6
            hbox('lg', xx, -0.5, 2.97, xx + 0.4, -0.46, 3.02, p['glass'])
            hbox('lg', xx, 0.46, 2.97, xx + 0.4, 0.5, 3.02, p['glass'])
        hbox('eave', c0, -W2 - 0.04, 2.58, c1, W2 + 0.04, 2.63, trim)
    # interior ceiling panel and lamps
    for (c0, c1) in CARS:
        hbox('ceil', c0 + 0.07, -W2 + 0.08, 2.56, c1 - 0.07, W2 - 0.08, 2.6, p['white'])
        for k in range(2):
            xx = (c0 + c1) / 2 + (k - 0.5) * 2.4
            for yy in (-0.55, 0.55):
                blob(V((xx, yy, 2.5)), V(0.1, 0.1, 0.045), p['lamp'], 8, 4)
    # pantograph on the roof, folded
    px = -3.0
    for sy in (1, -1):
        rod(V((px - 0.45, sy * 0.45, 3.0)), V((px, sy * 0.3, 3.22)), 0.014, p['steel'])
        rod(V((px + 0.45, sy * 0.45, 3.0)), V((px, sy * 0.3, 3.22)), 0.014, p['steel'])
    rod(V((px - 0.3, 0, 3.26)), V((px + 0.3, 0, 3.26)), 0.016, p['steel'])
    hbox('pbase', px - 0.55, -0.55, 3.0, px + 0.55, 0.55, 3.03, p['iron'])
    # benches: long seats along the side walls between the doors, with slatted backs
    benches = [(-4.7, -2.7), (-1.5, -0.55), (0.55, 1.5), (2.7, 4.7), (-6.15, -5.9), (5.9, 6.15)]
    for s in (1, -1):
        for a, b in benches[:4]:
            hbox('seatbox', a, s * 0.72, FL, b, s * (W2 - 0.08), 0.5 + FL - 0.13, p['dark'], bevel=0.01)
            nsl = 6
            for q in range(nsl):
                y0 = (W2 - 0.1) - q * 0.085
                hbox('slat', a + 0.02, s * (y0 - 0.075), FL + 0.37, b - 0.02, s * y0, FL + 0.395, p['teak'], bevel=0.006)
            for q in range(4):
                z0 = FL + 0.44 + q * 0.105
                hbox('back', a + 0.02, s * (W2 - 0.1), z0, b - 0.02, s * (W2 - 0.085), z0 + 0.085, p['teak'], bevel=0.005)
            for xx in (a + 0.04, b - 0.04, (a + b) / 2):
                hbox('bsup', xx - 0.02, s * (W2 - 0.1), FL + 0.4, xx + 0.02, s * (W2 - 0.085), FL + 1.0, p['iron'])
            for xx in (a, b - 0.03):
                hbox('arm', xx, s * (0.7), FL + 0.38, xx + 0.03, s * (0.78), FL + 0.62, p['iron'], bevel=0.008)
            # lamp in the back of the bench's legs: an under-seat heater grille
            hbox('grille', a + 0.1, s * (0.71), FL + 0.05, b - 0.1, s * (0.725), FL + 0.2, p['brass'])
    # overhead grab rails with leather straps
    for s in (1, -1):
        rod(V((-6.6, s * 0.5, 2.4)), V((-0.7, s * 0.5, 2.4)), 0.013, p['chrome'], 10)
        rod(V((0.7, s * 0.5, 2.4)), V((6.6, s * 0.5, 2.4)), 0.013, p['chrome'], 10)
        for xx in (-4.2, -3.4, -1.0, 1.0, 3.4, 4.2):
            rod(V((xx, s * 0.5, 2.4)), V((xx, s * 0.5, 2.1)), 0.006, p['leather'], 6)
            tk.arc('loop', V(xx, s * 0.5, 2.0), 0.1, -30, 210, 0.009, p['leather'], C(), plane='xz', steps=6, segs=5) if False else None
            lo = tk.arc('loop', (xx, s * 0.5, 2.0), 0.1, 0, 360, 0.009, p['leather'], C(), plane='yz', steps=6, segs=4)
        for xx in (-6.58, 6.58):
            rod(V((xx, s * 0.5, 2.4)), V((xx, s * 0.5, 2.56)), 0.013, p['chrome'], 8)
    # centre poles between doors
    for xx in (-3.7, -0.9, 0.9, 3.7):
        rod(V((xx, 0, FL)), V((xx, 0, 2.58)), 0.019, p['chrome'], 8)
    # driver's stand at each end
    for m in (1, -1):
        hbox('dais', m * 6.0, -0.5, FL, m * 6.9, 0.6, FL + 0.06, p['dark'], bevel=0.01)
        hbox('console', m * 6.62, -0.55, FL, m * 6.9, 0.55, 1.35, p['sage'], bevel=0.015)
        hbox('consoletop', m * 6.6, -0.58, 1.35, m * 6.92, 0.58, 1.4, p['pale'], bevel=0.01)
        for k in range(3):
            lathe([(0.012, 0.0), (0.055, 0.0), (0.045, 0.012), (0.022, 0.03), (0.022, 0.12), (0.03, 0.14), (0.0, 0.15)], (m * 6.68, -0.3 + 0.3 * k, 1.4), p['brass'] if k != 2 else p['red'], segs=14) if False else None
        # the controller: a brass post with a long handle
        lathe([(0, 0), (0.07, 0), (0.07, 0.04), (0.035, 0.08), (0.035, 0.34), (0.05, 0.36), (0.0, 0.37)], (m * 6.72, 0.1, 1.4), p['brass'], segs=20)
        rod(V((m * 6.72, 0.1, 1.74)), V((m * 6.5, 0.2, 1.76)), 0.012, p['iron'])
        blob(V((m * 6.47, 0.21, 1.76)), V(0.032, 0.032, 0.032), p['red'], 10, 6)
        # brake wheel
        rod(V((m * 6.75, -0.3, 1.4)), V((m * 6.75, -0.3, 1.62)), 0.016, p['brass'])
        tk.arc('wheel', (m * 6.75, -0.3, 1.64), 0.1, 0, 360, 0.01, p['brass'], C(), plane='xy', steps=14, segs=5)
        for k in range(4):
            a = k * math.pi / 2
            rod(V((m * 6.75, -0.3, 1.64)), V((m * 6.75 + 0.1 * math.cos(a), -0.3 + 0.1 * math.sin(a), 1.64)), 0.007, p['brass'], 5)
        # gauges, bell, and a small lamp on the console
        for k in range(2):
            gx = m * 6.64
            lathe([(0, 0), (0.06, 0), (0.06, 0.014), (0.0, 0.014)], (m * 6.66, -0.38 + 0.0 + k * 0.14, 1.4), p['white'], segs=16) if False else None
        cyl(m * 6.7, -0.1, 1.4, 1.44, 0.06, p['white'], segs=16)
        cyl(m * 6.7, -0.42, 1.4, 1.44, 0.05, p['brass'], segs=16)
        cyl(m * 6.7, 0.42, 1.4, 1.46, 0.05, p['butter'], segs=16)
        blob(V((m * 6.7, -0.55 + 0.1, 1.5)), V(0.07, 0.07, 0.05), p['brass'], 8, 4)
        # the driver's folding seat, tucked up, and a safety rail
        hbox('dseat', m * 5.62, -0.6, FL + 0.55, m * 5.9, -0.3, FL + 0.6, p['teak'], bevel=0.01) if False else None
        rod(V((m * 6.05, -0.85, FL)), V((m * 6.05, -0.85, 1.45)), 0.014, p['chrome'], 8)
        rod(V((m * 6.05, -0.85, 1.45)), V((m * 6.62, -0.85, 1.45)), 0.014, p['chrome'], 8)
        hbox('cabglass', m * 6.0, 0.62, 1.35, m * 6.04, 1.12, 2.28, p['glass'])
        hbox('cabframe', m * 5.98, 0.62, 1.0, m * 6.06, 1.12, 1.35, p['sage'])
        hbox('cabglass2', m * 6.0, -1.12, 1.35, m * 6.04, -0.62, 2.28, p['glass'])
        hbox('cabframe2', m * 5.98, -1.12, 1.0, m * 6.06, -0.62, 1.35, p['sage'])
    K.mark('driver_front', (6.35, 0.0, FL))
    K.mark('driver_rear', (-6.35, 0.0, FL))
    for i, (sx, sy) in enumerate([(-3.7, 0.93), (-3.7, -0.93), (-1.0, 0.93), (-1.0, -0.93), (1.0, 0.93), (1.0, -0.93), (3.7, 0.93), (3.7, -0.93)]):
        K.mark('seat_%d' % i, (sx, sy, FL + 0.4))
    for i, dx in enumerate([-5.3, -2.1, 2.1, 5.3]):
        K.mark('door_%d' % i, (dx, 0, FL))
    # wheelsets: separate pieces, pivot on the axle
    for bi, bx in enumerate((-5.0, -2.2, 2.2, 5.0)):
        for ai, ax in enumerate((-0.6, 0.6)):
            x = bx + ax
            parts = [rod(V((x, -1.05, 0.36)), V((x, 1.05, 0.36)), 0.045, p['steel'], 10)]
            for sy in (1, -1):
                parts.append(lathe([(0.0, 0.0), (0.3, 0.0), (0.36, 0.03), (0.36, 0.08), (0.31, 0.1), (0.11, 0.1), (0.0, 0.1)], (x, sy * 0.78 - (0.0 if sy > 0 else 0.0) - 0.0 + (0 if sy > 0 else 0.0), 0.36), p['iron'], axis='y', segs=16) if False else
                              lathe([(0.0, 0.0), (0.3, 0.0), (0.36, 0.03), (0.36, 0.08), (0.31, 0.1), (0.1, 0.1), (0.0, 0.1)], (x, sy * 0.76 if sy > 0 else sy * 0.76 - 0.1, 0.36), p['iron'], axis='y', segs=16))
            K.piece('wheelset_%d_%d' % (bi, ai), parts, origin=(x, 0, 0.36))
        # bogie frame (static): side beams, springs
        for sy in (1, -1):
            hbox('bogie', bx - 0.8, sy * 0.92, 0.42, bx + 0.8, sy * 0.98, 0.6, p['iron'], bevel=0.01)
    K.mark('front', (6.8, 0, 0))


# ---------------------------------------------------------------- the canal boat
def city_canalboat(tk_):
    K.keep_origin()
    p = pal()
    L, B = 9.0, 2.2
    hull('hull', L, B, 0.45, 0.62, 0.05, p['coral'], p['pale'], stations=24, rows=8, bow=2.2, stern=3.4, keel_lift=0.6)
    # rubbing strake and a cream gunwale rail round the edge
    rail = []
    for i in range(25):
        u = -1 + 2 * i / 24
        fall = (1 - abs(u) ** (2.2 if u > 0 else 3.4))
        w = max(B / 2 * max(fall, 0) ** 0.6, 0.02)
        zg = 0.62 + 0.16 * max(u, 0) ** 2.2 + 0.07 * max(-u, 0) ** 2.0
        rail.append((u * L / 2, w, zg))
    for s in (1, -1):
        tube([V(x, s * (y + 0.005), z + 0.018) for x, y, z in rail[1:-1]], 0.028, p['cream'], 8)
        tube([V(x, s * (y + 0.012), 0.2) for x, y, z in rail[2:-2]], 0.022, p['navy'], 6)
    # floorboards
    hbox('sole', -3.9, -0.55, 0.06, 3.9, 0.55, 0.1, p['dark'])
    for k in range(-5, 6):
        hbox('board', -3.9, k * 0.1 - 0.047, 0.1, 3.9, k * 0.1 + 0.047, 0.115, p['teak'])
    # benches: cross benches with backs, both sides
    for xi, x in enumerate((-2.6, -1.2, 0.2, 1.6, 3.0)):
        wid = 0.9 - 0.0
        hbox('seat', x - 0.2, -wid, 0.36, x + 0.2, wid, 0.4, p['teak'], bevel=0.01)
        for sy in (1, -1):
            hbox('sup', x - 0.15, sy * (wid - 0.1) - 0.03, 0.115, x + 0.15, sy * (wid - 0.1) + 0.03, 0.36, p['dark'])
        hbox('seatb', x - 0.2, -wid + 0.04, 0.4, x - 0.17, wid - 0.04, 0.8, p['cream'], bevel=0.008) if False else None
        # backrest: top rail and slats, leaning back
        hbox('bkr', x - 0.24, -wid + 0.04, 0.78, x - 0.2, wid - 0.04, 0.84, p['teak'], bevel=0.008)
        for k in range(-3, 4):
            hbox('bks', x - 0.23, k * 0.22 - 0.045, 0.42, x - 0.2, k * 0.22 + 0.045, 0.78, p['teak'], bevel=0.005)
        hbox('bkb', x - 0.23, -wid + 0.04, 0.42, x - 0.2, wid - 0.04, 0.45, p['dark'])
        for sy in (1, -1):
            hbox('bkp', x - 0.25, sy * (wid - 0.06) - 0.025, 0.4, x - 0.2, sy * (wid - 0.06) + 0.025, 0.84, p['dark'])
    # cushions on the seats
    for x in (-2.6, -1.2, 0.2, 1.6, 3.0):
        tk.soft('cush', x - 0.18, -0.8, 0.4, x + 0.18, 0.8, 0.44, p['sky'], C(), r=0.02, puff=0.01, cuts=4)
    # awning on slim posts, scalloped valance
    posts = [-3.4, -1.9, -0.4, 1.1, 2.6, 3.4]
    for x in posts:
        for sy in (1, -1):
            rod(V((x, sy * 0.95, 0.5)), V((x, sy * 0.95, 2.05)), 0.022, p['cream'], 8)
    stripe = [p['butter'], p['canvas']]
    n = 14
    xs = [-3.7 + 7.7 * i / n for i in range(n + 1)]
    for i in range(n):
        m = stripe[i % 2]
        pts = [(-1.25, 1.95), (-0.7, 2.18), (0.0, 2.26), (0.7, 2.18), (1.25, 1.95)]
        extrude('awn', pts + [(y, z - 0.02) for y, z in reversed(pts)], 'x', xs[i], xs[i + 1], m, 50)
        # scallop valance
        for sy in (1, -1):
            bl = blob(V((xs[i] + 0.27, sy * 1.25, 1.9)), V(0.27, 0.01, 0.1), m, 10, 6)
    for sy in (1, -1):
        rod(V((-3.7, sy * 0.95, 2.05)), V((3.9, sy * 0.95, 2.05)), 0.018, p['cream'], 8)
    rod(V((-3.7, 0, 2.26)), V((3.9, 0, 2.26)), 0.02, p['cream'], 8)
    # bow: a little foredeck and a brass lantern post; stern: tiller, seat, a rudder
    hbox('foredeck', 3.6, -0.5, 0.52, 4.35, 0.5, 0.56, p['teak'], bevel=0.01) if False else None
    rod(V((4.2, 0, 0.62)), V((4.2, 0, 1.2)), 0.02, p['brass'], 8)
    lathe([(0.0, 0.0), (0.06, 0.0), (0.05, 0.1), (0.07, 0.16), (0.0, 0.18)], (4.2, 0, 1.2), p['lamp'], segs=14)
    hbox('capt', -4.15, -0.38, 0.06, -3.7, 0.38, 0.5, p['dark'], bevel=0.01)
    tk.soft('capc', -4.14, -0.34, 0.5, -3.72, 0.34, 0.54, p['coral'], C(), r=0.02, puff=0.01, cuts=4)
    rod(V((-4.3, 0.0, 0.5)), V((-3.4, 0.0, 0.4)), 0.025, p['dark'], 8)
    hbox('rudder', -4.5, -0.015, -0.25, -4.28, 0.015, 0.45, p['dark'], bevel=0.005)
    for sy in (1, -1):
        rod(V((3.0, sy * 0.63, 0.5)), V((3.0, sy * 0.63, 0.98)), 0.015, p['chrome'], 6)
        for z in (0.2, 0.7):
            pass
    # fenders: rope bumpers hung along the side
    for x in (-3.0, -1.0, 1.0, 3.0):
        for sy in (1, -1):
            lathe([(0, -0.14), (0.05, -0.12), (0.06, 0.0), (0.05, 0.12), (0, 0.14)], (x, sy * 1.14, 0.22), p['rope'], axis='z', segs=10) if False else blob(V((x, sy * 1.14, 0.4)), V(0.05, 0.05, 0.14), p['rope'], 10, 6)
    K.mark('front', (4.5, 0, 0.4))
    for i, x in enumerate((-2.6, -1.2, 0.2, 1.6, 3.0)):
        for sy in (1, -1):
            K.mark('seat_%d_%s' % (i, 'l' if sy > 0 else 'r'), (x + 0.0, sy * 0.45, 0.4))
    K.mark('helm', (-3.9, 0, 0.1))


# ---------------------------------------------------------------- rowing boat and oar
def city_rowboat(tk_):
    K.keep_origin()
    p = pal()
    L, B = 3.4, 1.28
    hull('hull', L, B, 0.28, 0.4, 0.025, p['sky'], p['pale'], stations=20, rows=8, bow=2.0, stern=4.5, keel_lift=0.55, transom=0.55)
    rail = []
    for i in range(21):
        u = -1 + 2 * i / 20
        fall = (1 - abs(u) ** (2.0 if u > 0 else 4.5))
        w = max(B / 2 * max(fall, 0) ** 0.6, 0.02)
        zg = 0.4 + 0.16 * max(u, 0) ** 2.2 + 0.07 * max(-u, 0) ** 2.0
        rail.append((u * L / 2, w, zg))
    for s in (1, -1):
        tube([V(x, s * (y + 0.003), z + 0.014) for x, y, z in rail[1:-1]], 0.02, p['dark'], 8)
    hbox('floor', -1.1, -0.28, -0.12, 1.2, 0.28, -0.1, p['teak'])
    for k in range(-2, 3):
        hbox('slat', -1.1, k * 0.11 - 0.05, -0.1, 1.2, k * 0.11 + 0.05, -0.085, p['teak'])
    for x, w in ((-0.9, 0.5), (0.0, 0.52), (0.85, 0.46)):
        hbox('thwart', x - 0.14, -w, 0.1, x + 0.14, w, 0.14, p['teak'], bevel=0.01)
        for sy in (1, -1):
            hbox('knee', x - 0.1, sy * (w - 0.06) - 0.02, 0.0, x + 0.1, sy * (w - 0.06) + 0.02, 0.1, p['dark'])
    hbox('bowseat', 1.35, -0.28, 0.2, 1.62, 0.28, 0.24, p['teak'], bevel=0.01)
    hbox('sternseat', -1.6, -0.3, 0.14, -1.38, 0.3, 0.18, p['teak'], bevel=0.01)
    # thole pins / rowlocks on both gunwales
    for s in (1, -1):
        x = 0.0
        w = B / 2 * (1 - 0.0) - 0.0
        tk.arc('lock', (x, s * 0.68, 0.45), 0.04, 0, 360, 0.008, p['brass'], C(), plane='xz', steps=10, segs=5)
        rod(V((x, s * 0.68, 0.38)), V((x, s * 0.68, 0.42)), 0.012, p['brass'], 6)
    # stem post and painted stripe, rope ring, painter coil
    hbox('stem', 1.7, -0.02, 0.0, 1.76, 0.02, 0.64, p['dark'], bevel=0.005)
    tk.arc('ring', (1.68, 0, 0.52), 0.035, 0, 360, 0.007, p['brass'], C(), plane='xz', steps=10, segs=5)
    for s in (1, -1):
        tube([V(x, s * (y + 0.004), z - 0.12) for x, y, z in rail[2:-2]], 0.012, p['cream'], 6)
    K.mark('seat', (0.0, 0, 0.14)); K.mark('oarlock_l', (0, 0.68, 0.45)); K.mark('oarlock_r', (0, -0.68, 0.45)); K.mark('front', (1.7, 0, 0.4))


def city_oar(tk_):
    K.keep_origin()
    p = pal()
    # lying along x, loom 2.1 m, blade at +x; origin at the button (the collar the oar rests in the lock by)
    rod(V((-0.7, 0, 0)), V((1.3, 0, 0)), 0.021, p['teak'], 10)
    lathe([(0.018, 0), (0.034, 0.01), (0.034, 0.1), (0.018, 0.11)], (-0.05, 0, 0), p['leather'], axis='x', segs=12)
    lathe([(0.0, 0), (0.026, 0.0), (0.028, 0.14), (0.02, 0.17), (0.0, 0.18)], (-0.74, 0, 0), p['pale'], axis='x', segs=10) if False else rod(V((-0.74, 0, 0)), V((-0.64, 0, 0)), 0.026, p['pale'], 10)
    # blade: a long spoon shape, thicker down the spine
    blade = [(1.3, 0.0), (1.38, 0.045), (1.55, 0.085), (1.75, 0.095), (1.95, 0.085), (2.08, 0.05), (2.12, 0.0), (2.08, -0.05), (1.95, -0.085), (1.75, -0.095), (1.55, -0.085), (1.38, -0.045)]
    extrude('blade', blade, 'z', -0.01, 0.01, p['pale'], 50)
    ex = []
    hbox('spine', 1.3, -0.012, -0.018, 2.1, 0.012, 0.018, p['teak'], bevel=0.004)
    hbox('tip', 2.08, -0.05, -0.012, 2.125, 0.05, 0.012, p['sky'], bevel=0.004) if False else None
    K.mark('hand', (-0.7, 0, 0)); K.mark('lock', (0, 0, 0))


# ---------------------------------------------------------------- the cable car cabin
def city_cablecar(tk_):
    K.keep_origin()
    p = pal()
    # origin at the grip on the cable; the cabin hangs below z = 0. 2.2 m wide (y), 2.6 long (x), 2.4 high
    top = -1.55; floor = -3.7
    LX, WY = 1.35, 1.1
    # grip, hanger arms and the carriage on the cable
    cyl(0, 0, -0.05, 0.3, 0.12, p['iron'], 0.12, segs=16)
    for sx in (1, -1):
        lathe([(0.0, 0), (0.16, 0.0), (0.2, 0.03), (0.2, 0.06), (0.14, 0.09), (0.0, 0.09)], (sx * 0.0, 0.0, 0.0), p['steel'], segs=18) if False else None
    for sx in (-0.18, 0.18):
        lathe([(0.0, 0), (0.14, 0.0), (0.16, 0.025), (0.16, 0.055), (0.0, 0.07)], (sx, 0, 0.22), p['steel'], axis='y', segs=18) if False else None
        lathe([(0.0, 0.0), (0.16, 0.0), (0.17, 0.03), (0.15, 0.06), (0.0, 0.06)], (sx, -0.03, 0.2), p['steel'], axis='y', segs=18)
    hbox('clamp', -0.2, -0.1, -0.35, 0.2, 0.1, -0.05, p['iron'], bevel=0.02)
    hbox('hanger', -0.05, -0.05, top, 0.05, 0.05, -0.35, p['steel'], bevel=0.01)
    for sx in (-1, 1):
        rod(V((0, 0, -0.5)), V((sx * 0.5, 0, top + 0.05)), 0.03, p['steel'], 10)
    # roof: a curved cap
    outer = [(-LX - 0.1, top), (-LX - 0.05, top + 0.12), (-LX * 0.7, top + 0.24), (0, top + 0.3), (LX * 0.7, top + 0.24), (LX + 0.05, top + 0.12), (LX + 0.1, top)]
    extrude('roof', outer, 'y', -WY - 0.1, WY + 0.1, p['coral'], 50)
    hbox('roofband', -LX - 0.1, -WY - 0.1, top - 0.05, LX + 0.1, WY + 0.1, top, p['cream'], bevel=0.015)
    # frame: corner posts, a belt rail, the skirt, the floor
    for sx in (1, -1):
        for sy in (1, -1):
            hbox('post', sx * LX - 0.04, sy * WY - 0.04, floor, sx * LX + 0.04, sy * WY + 0.04, top, p['cream'], bevel=0.01)
    # the walls: the long sides have glass above a panelled base; the ends are doors (open doorways)
    for sy in (1, -1):
        y = sy * WY
        hbox('skirt', -LX, y - 0.035, floor + 0.05, LX, y + 0.035, floor + 0.85, p['sage'], bevel=0.015)
        hbox('belt', -LX, y - 0.045, floor + 0.85, LX, y + 0.045, floor + 0.93, p['cream'], bevel=0.012)
        hbox('glass', -LX + 0.04, y - 0.008, floor + 0.93, LX - 0.04, y + 0.008, top - 0.02, p['glass'])
        for k in range(-1, 2):
            hbox('mull', k * 0.9 - 0.025, y - 0.035, floor + 0.93, k * 0.9 + 0.025, y + 0.035, top, p['cream'], bevel=0.008)
        hbox('head', -LX, y - 0.05, top - 0.12, LX, y + 0.05, top, p['cream'], bevel=0.012)
    for sx in (1, -1):
        x = sx * LX
        # end walls with a doorway 0.9 wide in the middle
        for sy in (1, -1):
            hbox('endp', x - 0.04, sy * 0.45, floor + 0.05, x + 0.04, sy * WY, floor + 0.85, p['sage'], bevel=0.015)
            hbox('endg', x - 0.01, sy * 0.45, floor + 0.93, x + 0.01, sy * (WY - 0.04), top - 0.1, p['glass'])
            hbox('endjamb', x - 0.045, sy * 0.45 - 0.03, floor + 0.05, x + 0.045, sy * 0.45 + 0.03, top - 0.1, p['cream'], bevel=0.01)
        hbox('endhead', x - 0.05, -WY, top - 0.38, x + 0.05, WY, top - 0.1, p['cream'], bevel=0.012)
        hbox('endhead2', x - 0.045, -0.45, floor + 0.05, x + 0.045, 0.45, floor + 0.08, p['iron'])
    hbox('floor', -LX, -WY, floor, LX, WY, floor + 0.05, p['dark'], bevel=0.01)
    hbox('floorline', -LX - 0.04, -WY - 0.04, floor - 0.12, LX + 0.04, WY + 0.04, floor, p['cream'], bevel=0.03)
    hbox('under', -LX * 0.7, -WY * 0.7, floor - 0.2, LX * 0.7, WY * 0.7, floor - 0.12, p['iron'], bevel=0.02)
    # benches: along both long sides, facing in, with cushions
    for sy in (1, -1):
        hbox('seat', -LX + 0.12, sy * (WY - 0.4), floor + 0.05, LX - 0.12, sy * (WY - 0.06), floor + 0.5, p['cream'], bevel=0.015)
        tk.soft('cush', -LX + 0.14, sy * (WY - 0.4), floor + 0.5, LX - 0.14, sy * (WY - 0.07), floor + 0.56, p['sky'], C(), r=0.03, puff=0.015, cuts=5)
        tk.soft('cushb', -LX + 0.2, sy * (WY - 0.1), floor + 0.55, LX - 0.2, sy * (WY - 0.06), floor + 0.9, p['sky'], C(), r=0.03, puff=0.015, cuts=5)
    # a grab pole and rails across the roof, a fine wooden hand rail in front of the glass
    for sx in (-0.6, 0.6):
        rod(V((sx, 0, floor + 0.05)), V((sx, 0, top - 0.02)), 0.02, p['chrome'], 10)
    for sy in (1, -1):
        rod(V((-LX + 0.15, sy * (WY - 0.05), floor + 1.2)), V((LX - 0.15, sy * (WY - 0.05), floor + 1.2)), 0.015, p['chrome'], 8)
    # ceiling lamp and the name board
    blob(V((0, 0, top - 0.05)), V(0.12, 0.12, 0.05), p['lamp'], 8, 4)
    hbox('plate', -0.4, -WY - 0.06, top - 0.3, 0.4, -WY - 0.02, top - 0.14, p['navy'], bevel=0.01)
    hbox('plate2', -0.4, WY + 0.02, top - 0.3, 0.4, WY + 0.06, top - 0.14, p['navy'], bevel=0.01)
    for i, (sx, sy) in enumerate([(-0.8, 1), (0.0, 1), (0.8, 1), (-0.8, -1), (0.0, -1), (0.8, -1)]):
        K.mark('seat_%d' % i, (sx, sy * (WY - 0.25), floor + 0.56))
    K.mark('door_a', (LX, 0, floor + 0.05)); K.mark('door_b', (-LX, 0, floor + 0.05)); K.mark('grip', (0, 0, 0))


# ---------------------------------------------------------------- far versions (under 150 triangles each, same silhouette and colours)
def city_tram_far(tk_):
    K.keep_origin()
    p = pal()
    hbox('f_low', -7.0, -1.2, 0.45, 7.0, 1.2, 1.5, p['sage'])
    hbox('f_win', -7.0, -1.18, 1.5, 7.0, 1.18, 2.3, p['glass'])
    hbox('f_belt', -7.0, -1.2, 2.3, 7.0, 1.2, 2.62, p['cream'])
    extrude('f_roof', [(-1.22, 2.6), (-1.0, 2.9), (-0.5, 3.04), (0.5, 3.04), (1.0, 2.9), (1.22, 2.6)], 'x', -7.0, 7.0, p['sky'], 0)
    hbox('f_frame', -7.0, -1.1, 0.62, 7.0, 1.1, 0.9, p['iron'])
    hbox('f_bump', -7.12, -1.0, 0.5, 7.12, 1.0, 0.68, p['iron'])
    hbox('f_pan', -3.5, -0.4, 3.0, -2.5, 0.4, 3.26, p['iron'])


def city_cablecar_far(tk_):
    K.keep_origin()
    p = pal()
    hbox('f_grip', -0.2, -0.1, -0.4, 0.2, 0.1, 0.3, p['iron'])
    hbox('f_hang', -0.05, -0.05, -1.6, 0.05, 0.05, -0.4, p['steel'])
    extrude('f_roof', [(-1.45, -1.55), (-1.4, -1.43), (-0.95, -1.31), (0, -1.25), (0.95, -1.31), (1.4, -1.43), (1.45, -1.55)], 'y', -1.2, 1.2, p['coral'], 0)
    hbox('f_glass', -1.35, -1.1, -2.8, 1.35, 1.1, -1.55, p['glass'])
    hbox('f_skirt', -1.35, -1.1, -3.7, 1.35, 1.1, -2.8, p['sage'])
    hbox('f_floor', -1.4, -1.15, -3.82, 1.4, 1.15, -3.7, p['cream'])


# ---------------------------------------------------------------- cable car pylon (cable runs along x; two ropes at y = +-1.8)
def city_pylon(tk_):
    p = pal()
    H = 12.0
    steel, sage, cream = p['steel'], p['sage'], p['cream']
    hbox('foot', -1.35, -1.35, 0.0, 1.35, 1.35, 0.3, p['stone2'], bevel=0.03)
    hbox('plinth', -1.1, -1.1, 0.3, 1.1, 1.1, 0.42, p['stone'], bevel=0.02)

    def at(z, f=None):
        r = 0.8 - (0.8 - 0.3) * (z - 0.42) / (H - 0.9 - 0.42)
        return r
    ztop = H - 0.9
    corners = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
    for sx, sy in corners:
        rod(V((sx * 0.8, sy * 0.8, 0.42)), V((sx * 0.3, sy * 0.3, ztop)), 0.055, sage, 8)
    levels = [0.42 + (ztop - 0.42) * k / 7.0 for k in range(8)]
    for a, b in zip(levels[:-1], levels[1:]):
        ra, rb = at(a), at(b)
        for k in range(4):
            (x0, y0), (x1, y1) = corners[k], corners[(k + 1) % 4]
            pa, pb = V((x0 * ra, y0 * ra, a)), V((x1 * ra, y1 * ra, a))
            qa, qb = V((x0 * rb, y0 * rb, b)), V((x1 * rb, y1 * rb, b))
            rod(pa, qb if k % 2 == 0 else qa, 0.016, steel, 5)
            rod(pb, qa if k % 2 == 0 else qb, 0.016, steel, 5)
    for z in levels:
        r = at(z)
        for k in range(4):
            (x0, y0), (x1, y1) = corners[k], corners[(k + 1) % 4]
            rod(V((x0 * r, y0 * r, z)), V((x1 * r, y1 * r, z)), 0.026, sage, 6)
    # maintenance platform with a rail, ladder up one face
    zp = 7.0
    r = at(zp) + 0.12
    hbox('plat', -r - 0.35, -r - 0.35, zp - 0.04, r + 0.35, r + 0.35, zp + 0.02, p['iron'])
    for k in range(4):
        (x0, y0), (x1, y1) = corners[k], corners[(k + 1) % 4]
        a = V((x0 * (r + 0.35), y0 * (r + 0.35), zp + 1.0)); b = V((x1 * (r + 0.35), y1 * (r + 0.35), zp + 1.0))
        rod(a, b, 0.015, p['chrome'], 6)
        for t in (0.0, 0.5):
            q = a.lerp(b, t)
            rod(V(q.x, q.y, zp + 0.02), q, 0.012, p['chrome'], 5)
    for sy in (-1, 1):
        rod(V((sy * 0.2, -at(1.0) - 0.06, 0.45)), V((sy * 0.2, -at(zp) - 0.06, zp)), 0.017, steel, 6)
    for k in range(18):
        z = 0.7 + k * 0.38
        rod(V((-0.2, -at(z) - 0.06, z)), V((0.2, -at(z) - 0.06, z)), 0.01, steel, 5)
    # head: the cross arm along y with a pulley train at each end, the ropes along x
    zt = ztop
    hbox('head', -0.45, -0.45, zt, 0.45, 0.45, zt + 0.35, sage, bevel=0.03)
    hbox('arm', -0.28, -2.4, zt + 0.35, 0.28, 2.4, zt + 0.6, sage, bevel=0.04)
    for sy in (1, -1):
        rod(V((0, sy * 0.45, zt + 0.2)), V((0, sy * 1.55, zt + 0.55)), 0.045, steel, 6)
        yy = sy * 1.8
        hbox('cheek', -0.9, yy - 0.2, zt + 0.5, 0.9, yy - 0.16, zt + 0.95, p['iron'], bevel=0.015)
        hbox('cheek', -0.9, yy + 0.16, zt + 0.5, 0.9, yy + 0.2, zt + 0.95, p['iron'], bevel=0.015)
        for xi in (-0.6, 0.0, 0.6):
            lathe([(0.0, -0.1), (0.16, -0.1), (0.17, -0.06), (0.12, -0.03), (0.12, 0.03), (0.17, 0.06), (0.16, 0.1), (0.0, 0.1)], (xi, yy - 0.0, zt + 0.74), p['rubber'], axis='y', segs=16)
            lathe([(0.0, -0.17), (0.03, -0.17), (0.03, 0.17), (0.0, 0.17)], (xi, yy, zt + 0.74), p['steel'], axis='y', segs=6)
        rod(V((-2.5, yy, zt + 0.92)), V((2.5, yy, zt + 0.92)), 0.028, p['iron'], 6)
        hbox('bal', -0.95, yy - 0.28, zt + 0.6, 0.95, yy + 0.28, zt + 0.62, p['iron'])
    # a lamp for aircraft, and a plate
    blob(V((0, 0, zt + 0.7)), V(0.08, 0.08, 0.08), p['red'], 8, 5)
    K.mark('rope_a', (0, 1.8, zt + 0.92)); K.mark('rope_b', (0, -1.8, zt + 0.92))


def city_pylon_far(tk_):
    p = pal()
    H = 12.0
    lathe([(0.0, 0.0), (1.4, 0.0), (1.3, 0.35), (0.7, 0.4), (0.4, 11.1), (0.0, 11.1)], (0, 0, 0), p['sage'], segs=4)
    hbox('f_head', -0.45, -0.45, 11.1, 0.45, 0.45, 11.45, p['sage'])
    hbox('f_arm', -0.28, -2.4, 11.45, 0.28, 2.4, 11.7, p['sage'])
    for sy in (1, -1):
        hbox('f_pul', -0.9, sy * 1.8 - 0.2, 11.5, 0.9, sy * 1.8 + 0.2, 11.95, p['iron'])


# ---------------------------------------------------------------- tram stop shelter, front towards -y
def city_tram_stop(tk_):
    p = pal()
    W, D = 4.0, 1.7
    hbox('apron', -W / 2 - 0.2, -D / 2 - 0.35, 0.0, W / 2 + 0.2, D / 2 + 0.1, 0.12, p['stone'], bevel=0.02)
    hbox('kerb', -W / 2 - 0.2, -D / 2 - 0.38, 0.0, W / 2 + 0.2, -D / 2 - 0.32, 0.14, p['stone2'], bevel=0.01)
    # tactile strip at the kerb
    for k in range(-9, 10):
        hbox('stud', k * 0.2 - 0.05, -D / 2 - 0.26, 0.12, k * 0.2 + 0.05, -D / 2 - 0.2, 0.135, p['butter'])
    # posts and roof
    for sx in (1, -1):
        for sy in (1, -1):
            lathe([(0.0, 0), (0.09, 0), (0.09, 0.04), (0.05, 0.08), (0.05, 2.5), (0.07, 2.55), (0.0, 2.55)], (sx * (W / 2 - 0.15), sy * (D / 2 - 0.12), 0.12), p['sage'], segs=12)
    arch = [(-D / 2 - 0.35, 2.62), (-D / 2 - 0.1, 2.8), (0, 2.95), (D / 2 + 0.1, 2.8), (D / 2 + 0.35, 2.62), (D / 2 + 0.3, 2.57), (D / 2 + 0.08, 2.74), (0, 2.88), (-D / 2 - 0.1, 2.74), (-D / 2 - 0.3, 2.57)]
    extrude('roof', arch, 'x', -W / 2 - 0.25, W / 2 + 0.25, p['coral'], 50)
    hbox('fascia', -W / 2 - 0.25, -D / 2 - 0.37, 2.55, W / 2 + 0.25, -D / 2 - 0.3, 2.63, p['cream'], bevel=0.01)
    for k in range(-9, 10):
        blob(V((k * 0.222, -D / 2 - 0.35, 2.52)), V(0.11, 0.025, 0.07), p['cream'], 8, 4)
    rod(V((-W / 2 - 0.2, 0, 2.57)), V((W / 2 + 0.2, 0, 2.57)), 0.02, p['brass'], 6)
    # glass back and sides, with frames
    hbox('backglass', -W / 2 + 0.2, D / 2 - 0.1, 0.5, W / 2 - 0.2, D / 2 - 0.08, 2.5, p['glass'])
    hbox('backsill', -W / 2 + 0.15, D / 2 - 0.14, 0.12, W / 2 - 0.15, D / 2 - 0.06, 0.5, p['sage'], bevel=0.01)
    for k in range(-2, 3):
        hbox('mull', k * 0.8 - 0.02, D / 2 - 0.13, 0.5, k * 0.8 + 0.02, D / 2 - 0.05, 2.5, p['cream'])
    for sx in (1, -1):
        hbox('sideglass', sx * (W / 2 - 0.2) - 0.01, -D / 2 + 0.3, 0.5, sx * (W / 2 - 0.2) + 0.01, D / 2 - 0.1, 2.5, p['glass'])
    # bench with slats, arm rests, tip-up seat
    for q in range(5):
        hbox('slat', -1.4, -0.1 + q * 0.09, 0.5, 1.2, -0.03 + q * 0.09, 0.53, p['teak'], bevel=0.005)
    for sx in (-1.35, -0.05, 1.15):
        hbox('bleg', sx - 0.03, -0.1, 0.12, sx + 0.03, 0.34, 0.5, p['iron'])
    for q in range(3):
        hbox('back', -1.4, D / 2 - 0.24, 0.78 + q * 0.12, 1.2, D / 2 - 0.2, 0.88 + q * 0.12, p['teak'], bevel=0.005)
    # timetable board and a name sign
    hbox('board', 1.55, D / 2 - 0.12, 1.1, 1.95, D / 2 - 0.08, 1.9, p['navy'], bevel=0.01)
    hbox('boardp', 1.6, D / 2 - 0.085, 1.2, 1.9, D / 2 - 0.075, 1.8, p['canvas'])
    hbox('sign', -0.6, -D / 2 - 0.365, 2.1, 0.6, -D / 2 - 0.335, 2.5, p['navy'], bevel=0.01)
    lathe([(0.0, 0), (0.12, 0), (0.12, 0.03), (0.0, 0.03)], (0.0, -D / 2 - 0.34, 2.3), p['butter'], axis='y', segs=14)
    # lamp on a hook under the roof
    rod(V((0, 0, 2.62)), V((0, 0, 2.38)), 0.008, p['iron'], 5)
    lathe([(0.0, 0.0), (0.12, 0.05), (0.14, 0.12), (0.1, 0.24), (0.0, 0.26)], (0, 0, 2.15), p['lamp'], segs=12)
    # a tall stop pole with a round sign at one end, and a bin
    lathe([(0.0, 0), (0.07, 0), (0.05, 0.1), (0.04, 3.2), (0.0, 3.25)], (W / 2 + 0.05, -D / 2 - 0.05, 0.12), p['iron'], segs=10)
    lathe([(0.0, 0.0), (0.3, 0.0), (0.3, 0.04), (0.0, 0.04)], (W / 2 + 0.05, -D / 2 - 0.05, 3.1), p['coral'], axis='y', segs=18) if False else None
    hbox('stopsign', W / 2 - 0.2, -D / 2 - 0.09, 2.95, W / 2 + 0.3, -D / 2 - 0.05, 3.45, p['coral'], bevel=0.03)
    lathe([(0.0, 0), (0.18, 0), (0.2, 0.9), (0.0, 0.9)], (-W / 2 + 0.1, D / 2 - 0.4, 0.12), p['mint'], segs=10)
    K.mark('seat_0', (-0.7, 0.2, 0.53)); K.mark('seat_1', (0.0, 0.2, 0.53)); K.mark('seat_2', (0.7, 0.2, 0.53)); K.mark('front', (0, -1.2, 0))


def city_tram_stop_far(tk_):
    p = pal()
    W, D = 4.0, 1.7
    hbox('f_apron', -2.2, -1.2, 0.0, 2.2, 0.95, 0.12, p['stone'])
    for sx in (1, -1):
        for sy in (1, -1):
            hbox('f_post', sx * 1.85 - 0.05, sy * 0.73 - 0.05, 0.12, sx * 1.85 + 0.05, sy * 0.73 + 0.05, 2.62, p['sage'])
    extrude('f_roof', [(-1.2, 2.62), (-0.95, 2.8), (0, 2.95), (0.95, 2.8), (1.2, 2.62), (0.95, 2.74), (0, 2.88), (-0.95, 2.74)], 'x', -2.25, 2.25, p['coral'], 0)
    hbox('f_glass', -1.8, 0.75, 0.5, 1.8, 0.77, 2.5, p['glass'])
    hbox('f_bench', -1.4, -0.1, 0.12, 1.2, 0.34, 0.53, p['teak'])


# ---------------------------------------------------------------- the wooden boat landing: deck at z = 0.4 above the waterline, piles below
def city_landing(tk_):
    K.keep_origin()
    p = pal()
    L, D = 6.0, 2.5
    zd = 0.4
    nb = int(D / 0.2)
    # deck boards running along x? across y: laid along y so the long edge shows ends
    for k in range(int(L / 0.18)):
        x = -L / 2 + 0.09 + k * 0.18
        hbox('plank', x - 0.082, -D / 2, zd - 0.05, x + 0.082, D / 2, zd, p['teak'] if k % 3 else p['pale'], bevel=0.01)
    # stringers and edge beams
    for y in (-D / 2 + 0.12, -0.4, 0.4, D / 2 - 0.12):
        hbox('string', -L / 2, y - 0.07, zd - 0.25, L / 2, y + 0.07, zd - 0.05, p['dark'], bevel=0.01)
    for sy in (1, -1):
        hbox('edge', -L / 2 - 0.05, sy * (D / 2 + 0.02) - 0.05, zd - 0.28, L / 2 + 0.05, sy * (D / 2 + 0.02) + 0.05, zd + 0.06, p['dark'], bevel=0.015)
    # piles with caps and rope wraps
    for x in (-2.7, -0.9, 0.9, 2.7):
        for sy in (1, -1):
            y = sy * (D / 2 - 0.08)
            lathe([(0.0, -1.4), (0.13, -1.4), (0.14, -0.9), (0.15, 0.0), (0.14, 0.45), (0.1, 0.52), (0.0, 0.54)], (x, y, 0.0), p['bark'], segs=12)
            lathe([(0.15, 0.0), (0.17, 0.0), (0.17, 0.06), (0.15, 0.06)], (x, y, 0.2), p['rope'], segs=12)
            lathe([(0.15, 0.0), (0.17, 0.0), (0.17, 0.06), (0.15, 0.06)], (x, y, 0.28), p['rope'], segs=12)
    # bollards at the corners, a ladder over the open (-y) edge, tyres as fenders, a lantern post
    for x in (-L / 2 + 0.3, L / 2 - 0.3):
        for sy in (1, -1):
            lathe([(0.0, 0), (0.11, 0), (0.1, 0.1), (0.075, 0.18), (0.11, 0.22), (0.11, 0.26), (0.0, 0.27)], (x, sy * (D / 2 - 0.25), zd), p['iron'], segs=12)
    for sx in (1, -1):
        rod(V((sx * 0.22, -D / 2 - 0.02, zd + 0.28)), V((sx * 0.22, -D / 2 - 0.02, zd - 0.9)), 0.022, p['chrome'], 6)
        tk.arc('rail', (sx * 0.22, -D / 2 - 0.1, zd + 0.28), 0.1, 0, 180, 0.022, p['chrome'], C(), plane='yz', steps=5, segs=5) if False else None
    for k in range(5):
        rod(V((-0.22, -D / 2 - 0.02, zd - 0.1 - k * 0.2)), V((0.22, -D / 2 - 0.02, zd - 0.1 - k * 0.2)), 0.015, p['chrome'], 5)
    for x in (-1.8, 0.0, 1.8):
        lathe([(0.12, 0.0), (0.2, 0.0), (0.2, 0.05), (0.12, 0.05)], (x, -D / 2 - 0.1, zd - 0.45), p['rubber'], segs=12, axis='y') if False else None
        blob(V((x, -D / 2 - 0.15, zd - 0.3)), V(0.2, 0.1, 0.1), p['rubber'], 10, 6)
    rod(V((L / 2 - 0.45, D / 2 - 0.3, zd)), V((L / 2 - 0.45, D / 2 - 0.3, zd + 2.2)), 0.04, p['iron'], 8)
    lathe([(0.0, 0.0), (0.1, 0.04), (0.14, 0.2), (0.0, 0.3)], (L / 2 - 0.45, D / 2 - 0.3, zd + 2.1), p['lamp'], segs=10)
    hbox('lcap', L / 2 - 0.62, D / 2 - 0.47, zd + 2.4, L / 2 - 0.28, D / 2 - 0.13, zd + 2.44, p['iron'])
    # coiled rope and a crate for the look of use
    lathe([(0.12, 0.0), (0.26, 0.0), (0.26, 0.12), (0.12, 0.12)], (-1.2, D / 2 - 0.5, zd), p['rope'], segs=14)
    hbox('crate', -2.4, D / 2 - 0.7, zd, -1.9, D / 2 - 0.2, zd + 0.4, p['pale'], bevel=0.015)
    # a rope handrail on posts along the land side
    for x in (-L / 2 + 0.2, -1.5, 1.5):
        rod(V((x, D / 2 - 0.1, zd)), V((x, D / 2 - 0.1, zd + 0.85)), 0.035, p['dark'], 8)
    K.mark('front', (0, -D / 2, zd)); K.mark('moor_l', (-L / 2 + 0.3, -D / 2 + 0.25, zd)); K.mark('moor_r', (L / 2 - 0.3, -D / 2 + 0.25, zd))
    K.mark('stand', (0, 0, zd))


# ---------------------------------------------------------------- the lighthouse, 24 m, door towards -y
def city_lighthouse(tk_):
    p = pal()
    # stone base and plinth (octagonal)
    lathe([(0.0, 0.0), (4.2, 0.0), (4.2, 0.6), (3.7, 1.0), (3.5, 1.4), (0.0, 1.4)], (0, 0, 0), p['stone2'], segs=16)
    for k in range(3):
        lathe([(3.5 - k * 0.0, 0), (3.78, 0.0), (3.78, 0.1), (3.5, 0.1)], (0, 0, 0.0 + 1.05 - 0.0), p['stone'], segs=16) if False else None
    # the tower: five painted stripes of a tapering cylinder, radius 2.7 at the foot to 1.7 at the gallery
    z0, z1 = 1.4, 20.6

    def rr(z):
        return 2.7 - (2.7 - 1.75) * (z - z0) / (z1 - z0)
    bands = [(z0, 5.5, p['cream']), (5.5, 9.5, p['coral']), (9.5, 13.5, p['cream']), (13.5, 17.5, p['coral']), (17.5, z1, p['cream'])]
    for a, b, m in bands:
        lathe([(0.0, a), (rr(a), a), (rr(b), b), (0.0, b)], (0, 0, 0), m, segs=20)
        # a slim moulding where each stripe starts
        lathe([(rr(a) - 0.02, a - 0.03), (rr(a) + 0.07, a - 0.03), (rr(a) + 0.07, a + 0.07), (rr(a) - 0.02, a + 0.07)], (0, 0, 0), p['white'], segs=20)
    # door and windows round the tower
    hbox('door', -0.55, -2.74, 1.4, 0.55, -2.6, 3.3, p['navy'], bevel=0.03)
    hbox('doorfr', -0.7, -2.78, 1.4, 0.7, -2.7, 3.45, p['stone'], bevel=0.03)
    hbox('step', -0.9, -3.2, 0.0, 0.9, -2.7, 1.4, p['stone'], bevel=0.02)
    for k, z in enumerate((6.0, 8.0, 10.5, 12.5, 15.0, 17.0, 19.0)):
        a = math.radians(-90 + 70 * (k % 3 - 1) + 40 * k)
        r = rr(z)
        x, y = math.cos(a) * r, math.sin(a) * r
        # built facing +x at the origin, then turned and moved to its place on the wall
        w = [hbox('win', r - 0.12, -0.18, 0.0, r + 0.02, 0.18, 0.9, p['glass']),
             hbox('wsill', r - 0.1, -0.28, -0.08, r + 0.12, 0.28, 0.0, p['white'], bevel=0.015),
             hbox('wtop', r - 0.1, -0.26, 0.9, r + 0.1, 0.26, 0.98, p['white'], bevel=0.015),
             hbox('wl', r - 0.1, -0.26, 0.0, r + 0.08, -0.18, 0.9, p['white']),
             hbox('wr', r - 0.1, 0.18, 0.0, r + 0.08, 0.26, 0.9, p['white'])]
        for o in w:
            tk.rot(o, 0, 0, math.degrees(a), pivot=(0, 0, 0))
            for v in o.data.vertices:
                v.co.z += z
    # gallery: slab, brackets, balustrade
    lathe([(0.0, z1), (2.7, z1), (2.7, z1 + 0.12), (2.55, z1 + 0.18), (0.0, z1 + 0.18)], (0, 0, 0), p['iron'], segs=24)
    lathe([(2.0, z1 - 0.5), (2.2, z1 - 0.5), (2.7, z1), (2.0, z1)], (0, 0, 0), p['stone'], segs=24)
    for k in range(24):
        a = 2 * math.pi * k / 24
        rod(V((math.cos(a) * 2.55, math.sin(a) * 2.55, z1 + 0.18)), V((math.cos(a) * 2.55, math.sin(a) * 2.55, z1 + 1.15)), 0.025, p['white'], 5)
    tk.arc('rail', (0, 0, z1 + 1.15), 2.55, 0, 360, 0.04, p['white'], C(), plane='xy', steps=36, segs=6)
    tk.arc('rail2', (0, 0, z1 + 0.6), 2.55, 0, 360, 0.02, p['white'], C(), plane='xy', steps=36, segs=5)
    # lantern room: glass drum with eight mullions, lamp inside, copper-green dome
    zl = z1 + 0.18
    lathe([(0.0, zl), (1.5, zl), (1.5, zl + 0.5), (1.4, zl + 0.5), (0.0, zl + 0.5)], (0, 0, 0), p['iron'], segs=16)
    lathe([(1.4, zl + 0.5), (1.4, zl + 2.7)], (0, 0, 0), p['glass'], segs=16) if False else None
    for k in range(16):
        a0, a1 = 2 * math.pi * k / 16, 2 * math.pi * (k + 1) / 16
        x0, y0, x1, y1 = math.cos(a0) * 1.4, math.sin(a0) * 1.4, math.cos(a1) * 1.4, math.sin(a1) * 1.4
        bm = bmesh.new()
        qs = ((x0, y0, zl + 0.5), (x1, y1, zl + 0.5), (x1, y1, zl + 2.7), (x0, y0, zl + 2.7))
        bm.faces.new([bm.verts.new(V(q)) for q in qs])
        bm.faces.new([bm.verts.new(V(q)) for q in reversed(qs)])
        mesh('pane', bm, p['glass'], 0)
    for k in range(8):
        a = 2 * math.pi * k / 8
        rod(V((math.cos(a) * 1.4, math.sin(a) * 1.4, zl + 0.5)), V((math.cos(a) * 1.4, math.sin(a) * 1.4, zl + 2.7)), 0.04, p['iron'], 6)
    lathe([(1.5, zl + 2.7), (1.5, zl + 2.85), (1.4, zl + 2.85), (1.4, zl + 2.7)], (0, 0, 0), p['iron'], segs=16)
    lathe([(0.0, zl + 0.5), (0.5, zl + 0.5), (0.5, zl + 0.8), (0.18, zl + 0.9), (0.18, zl + 2.0), (0.0, zl + 2.0)], (0, 0, 0), p['steel'], segs=12)
    lathe([(0.0, zl + 1.0), (0.4, zl + 1.0), (0.4, zl + 1.9), (0.0, zl + 1.9)], (0, 0, 0), p['lamp'], segs=12)
    lathe([(0.0, zl + 2.85), (1.55, zl + 2.85), (1.4, zl + 3.2), (0.9, zl + 3.75), (0.35, zl + 4.1), (0.12, zl + 4.2), (0.0, zl + 4.45)], (0, 0, 0), p['sage'], segs=16)
    rod(V((0, 0, zl + 4.3)), V((0, 0, zl + 5.2)), 0.04, p['brass'], 6)
    blob(V((0, 0, zl + 4.25)), V(0.15, 0.15, 0.15), p['brass'], 8, 5)
    # a keeper's hut at the foot (stone, pitched roof)
    hbox('hut', 2.6, -1.2, 0.0, 5.0, 1.2, 2.4, p['cream'], bevel=0.03)
    extrude('hutroof', [(-1.5, 2.35), (0, 3.4), (1.5, 2.35)], 'y', 2.5, 5.1, p['coral'], 40) if False else None
    extrude('hutroof', [(2.5, 2.35), (3.8, 3.5), (5.1, 2.35)], 'y', -1.35, 1.35, p['coral'], 40)
    hbox('hutdoor', 2.55, -0.4, 0.0, 2.62, 0.4, 1.7, p['navy'])
    hbox('hutwin', 3.2, -1.23, 1.0, 4.3, -1.19, 1.8, p['glass'])
    K.mark('lamp', (0, 0, zl + 1.45)); K.mark('front', (0, -3.2, 0)); K.mark('gallery', (0, 0, z1 + 0.18))


def city_lighthouse_far(tk_):
    p = pal()
    lathe([(4.2, 0.0), (4.2, 0.6), (3.5, 1.4), (0.0, 1.4)], (0, 0, 0), p['stone2'], segs=6)
    z0, z1 = 1.4, 20.6

    def rr(z):
        return 2.7 - 0.95 * (z - z0) / (z1 - z0)
    for a, b, m in [(z0, 5.5, p['cream']), (5.5, 9.5, p['coral']), (9.5, 13.5, p['cream']), (13.5, 17.5, p['coral']), (17.5, z1, p['cream'])]:
        lathe([(rr(a), a), (rr(b), b)], (0, 0, 0), m, segs=6)
    lathe([(2.7, z1), (2.7, z1 + 0.2), (0.0, z1 + 0.2)], (0, 0, 0), p['iron'], segs=6)
    lathe([(1.4, z1 + 0.2), (1.4, z1 + 2.9)], (0, 0, 0), p['glass'], segs=6)
    lathe([(1.55, z1 + 2.9), (0.0, z1 + 4.6)], (0, 0, 0), p['sage'], segs=6)
    hbox('f_hut', 2.6, -1.2, 0.0, 5.0, 1.2, 2.4, p['cream'])
