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
    zp = 6.0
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
    for k in range(14):
        z = 0.7 + k * 0.38
        rod(V((-0.2, -at(z) - 0.06, z)), V((0.2, -at(z) - 0.06, z)), 0.01, steel, 5)
    # head: the cross arm along y above the ropes, a pulley train hanging from each end, the ropes along x under the
    # pulleys (so a cabin's hanger goes by with nothing below the rope in its way)
    zt = ztop
    zr = zt + 0.92
    hbox('head', -0.4, -0.4, zt, 0.4, 0.4, zt + 0.3, sage, bevel=0.03)
    for sx, sy in corners:
        rod(V((sx * 0.3, sy * 0.3, zt + 0.25)), V((sx * 0.2, sy * 0.2, zr + 0.5)), 0.05, sage, 8)
    hbox('cap', -0.34, -0.34, zr + 0.42, 0.34, 0.34, zr + 0.78, sage, bevel=0.03)
    hbox('arm', -0.2, -2.15, zr + 0.48, 0.2, 2.15, zr + 0.7, sage, bevel=0.04)
    for sy in (1, -1):
        rod(V((0, sy * 0.3, zt + 0.35)), V((0, sy * 1.25, zr + 0.5)), 0.045, steel, 6)
        yy = sy * 1.8
        hbox('drop', -0.12, yy - 0.2, zr + 0.2, 0.12, yy - 0.15, zr + 0.5, p['iron'], bevel=0.01)
        hbox('drop', -0.12, yy + 0.15, zr + 0.2, 0.12, yy + 0.2, zr + 0.5, p['iron'], bevel=0.01)
        for e in (-0.17, 0.17):
            extrude('cheek', [(-0.95, zr + 0.1), (-0.8, zr + 0.05), (0.8, zr + 0.05), (0.95, zr + 0.1), (0.95, zr + 0.2), (0.3, zr + 0.34), (-0.3, zr + 0.34), (-0.95, zr + 0.2)], 'y', yy + e - 0.015, yy + e + 0.015, p['iron'], 30)
        for xi in (-0.75, -0.25, 0.25, 0.75):
            lathe([(0.0, -0.1), (0.16, -0.1), (0.17, -0.06), (0.12, -0.03), (0.12, 0.03), (0.17, 0.06), (0.16, 0.1), (0.0, 0.1)], (xi, yy, zr + 0.148), p['rubber'], axis='y', segs=14)
            lathe([(0.0, -0.18), (0.03, -0.18), (0.03, 0.18), (0.0, 0.18)], (xi, yy, zr + 0.148), p['steel'], axis='y', segs=6)
    # a lamp for aircraft, and a plate
    blob(V((0, 0, zr + 0.85)), V(0.08, 0.08, 0.08), p['red'], 8, 5)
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


# ---------------------------------------------------------------- trees
def leaf_strips(name, quads, mat):
    """quads: list of (a, b, c) or (a, b, c, d) point tuples; both sides are drawn."""
    bm = bmesh.new()
    for q in quads:
        pts = [V(x) for x in q]
        bm.faces.new([bm.verts.new(x) for x in pts])
        bm.faces.new([bm.verts.new(x) for x in reversed(pts)])
    return mesh(name, bm, mat, 0)


def frond(c, ang, length, rise, droop, mat, pairs=16, leaf=0.9, wide=0.07, hang=0.55, rach=0.025, deep=None):
    """A palm frond from c in the direction `ang` (degrees about z): an arching stalk with feathery leaflets either side."""
    d = V((math.cos(math.radians(ang)), math.sin(math.radians(ang)), 0))
    side = V((-d.y, d.x, 0))
    pts = [c + d * (length * t) + V((0, 0, rise * t - droop * t * t)) for t in [i / 5.0 for i in range(6)]]
    tube(pts, rach, deep or mat, 4)
    quads = []
    for i in range(pairs):
        t = 0.1 + 0.88 * i / (pairs - 1)
        b = c + d * (length * t) + V((0, 0, rise * t - droop * t * t))
        ll = leaf * (1.0 - 0.55 * abs(t - 0.45) ** 1.3)
        for sgn in (1, -1):
            tip = b + side * (sgn * ll) + d * (ll * 0.28) + V((0, 0, -ll * hang))
            quads.append((b, b + d * wide, tip))
    leaf_strips('frond', quads, mat)


def trunk(path, w0, w1, mat, ridges=0, ring=0.1):
    pts = []
    n = len(path)
    ws = []
    for i, q in enumerate(path):
        t = i / (n - 1)
        w = w0 + (w1 - w0) * t
        if ridges:
            w *= 1.0 + ring * (1 if i % 2 == 0 else -0.4)
        if i == 0:
            w *= 1.5
        ws.append(w)
    return K.sweep('trunk', path, ws, ws, mat, C(), n=14, resample=0, p=2.0)


def city_palm_a(tk_):
    p = pal()
    H = 8.6
    path = [V(0.5 * (z / H) ** 2.0 * 1.6, 0.18 * math.sin(z / H * 3.0), z) for z in [H * i / 34.0 for i in range(35)]]
    trunk(path, 0.2, 0.12, p['bark'], ridges=1, ring=0.07)
    c = path[-1]
    for k in range(12):
        ang = k * 30 + (7 if k % 2 else 0)
        frond(c + V(0, 0, -0.05 * (k % 2)), ang, 2.9 + 0.3 * (k % 3), 0.9 + 0.5 * (k % 2), 1.8 + 1.0 * (k % 2), p['palm'] if k % 2 else p['leaf'], pairs=11, leaf=0.95, deep=p['leaf2'])
    for k in range(6):
        a = k * 60
        blob(c + V(0.14 * math.cos(math.radians(a)), 0.14 * math.sin(math.radians(a)), -0.35), V(0.14, 0.14, 0.16), p['sand'], 8, 5)
    for k in range(4):
        a = k * 90 + 20
        frond(c + V(0, 0, 0.08), a, 1.3, 1.2, 0.2, p['leaf2'], pairs=5, leaf=0.4, hang=0.1)
    K.mark('crown', tuple(c))


def city_palm_b(tk_):
    p = pal()
    H = 4.6
    path = [V(0.1 * math.sin(z / H * 2.0), 0.0, z) for z in [H * i / 20.0 for i in range(21)]]
    trunk(path, 0.17, 0.12, p['bark'], ridges=1, ring=0.1)
    c = path[-1]
    # skirt of old leaf bases below the crown
    for k in range(8):
        a = math.radians(k * 45)
        rod(c + V(0.1 * math.cos(a), 0.1 * math.sin(a), -0.55), c + V(0.2 * math.cos(a), 0.2 * math.sin(a), -0.9), 0.025, p['dark'], 5)
    # fan leaves: a stalk and a hand of blades
    for k in range(14):
        ang = math.radians(k * 360 / 14 + (10 if k % 2 else 0))
        d = V((math.cos(ang), math.sin(ang), 0))
        side = V((-d.y, d.x, 0))
        lift = 0.55 + 0.45 * (k % 2)
        base = c + V(0, 0, -0.05)
        tipc = base + d * 0.95 + V(0, 0, lift)
        rod(base, tipc, 0.02, p['leaf2'], 5)
        quads = []
        nb = 9
        for b in range(nb):
            f = (b - (nb - 1) / 2) / ((nb - 1) / 2)
            ln = 1.5 - 0.3 * abs(f)
            tip = tipc + d * (ln * (1 - 0.35 * abs(f))) + side * (f * 0.75) + V(0, 0, -ln * 0.35 + 0.2 * (1 - abs(f)))
            quads.append((tipc + side * (f * 0.04) - side * 0.05, tipc + side * (f * 0.04) + side * 0.05, tip))
        leaf_strips('fan', quads, p['palm'] if k % 2 else p['leaf'])
    K.mark('crown', tuple(c))


def city_pine(tk_):
    p = pal()
    H = 6.4
    path = [V(0.35 * math.sin(z / H * 2.4) * (z / H), 0.2 * (z / H) ** 2, z) for z in [H * i / 24.0 for i in range(25)]]
    trunk(path, 0.26, 0.16, p['bark'], ridges=1, ring=0.05)
    top = path[-1]
    # limbs to the clumps of the umbrella
    spots = [(1.9, 0.4, 7.2, 2.1), (-1.6, 1.3, 7.5, 1.9), (0.3, -2.0, 7.4, 2.0), (0.2, 0.5, 8.4, 1.7), (-2.2, -1.1, 7.0, 1.6), (2.0, -1.6, 6.9, 1.5)]
    for x, y, z, r in spots:
        a = V(top.x, top.y, 5.0 + 0.2 * len(spots) * 0.0)
        rod(V(top.x, top.y, 5.6), V(x * 0.5, y * 0.5 + 0.1, z - 0.8), 0.08, p['bark'], 6)
        rod(V(x * 0.5, y * 0.5 + 0.1, z - 0.8), V(x, y, z - 0.35), 0.05, p['bark'], 6)
        for k in range(3):
            bx, by = x + (k - 1) * r * 0.35, y + ((k % 2) - 0.5) * r * 0.4
            blob(V(bx, by, z + 0.05 * k), V(r * 0.62, r * 0.62, r * 0.28), p['pine'] if k != 1 else p['leaf2'], 10, 5)
    for k in range(5):
        a = k * 72
        blob(V(1.4 * math.cos(math.radians(a)), 1.4 * math.sin(math.radians(a)), 6.7), V(0.1, 0.1, 0.13), p['dark'], 6, 4)
    K.mark('crown', (0, 0, 8.0))


def city_cypress(tk_):
    p = pal()
    lathe([(0.0, 0.0), (0.14, 0.0), (0.16, 0.12), (0.12, 0.5), (0.1, 1.0), (0.45, 1.4), (0.72, 2.6), (0.78, 4.2), (0.7, 6.2), (0.5, 8.0), (0.28, 9.2), (0.1, 9.9), (0.0, 10.1)], (0, 0, 0), p['pine'], segs=28, ).data  # trunk and body in one turn
    ob = C().objects[-1]
    # flutes: push every other column of vertices in a little
    for v in ob.data.vertices:
        if v.co.z > 1.3:
            a = math.atan2(v.co.y, v.co.x)
            k = 1.0 - 0.07 * (0.5 + 0.5 * math.cos(a * 7))
            v.co.x *= k; v.co.y *= k
    # a second, deeper green flame inside, off a little for a leafy look
    lathe([(0.0, 1.2), (0.5, 1.8), (0.74, 3.0), (0.62, 5.0), (0.4, 6.8), (0.2, 8.2), (0.0, 9.2)], (0.0, 0.0, 0), p['leaf2'], segs=14)
    for k in range(3):
        blob(V(0.0, 0.0, 2.2 + k * 2.3), V(0.78 - 0.1 * k, 0.78 - 0.1 * k, 0.5), p['pine'], 10, 5)
    K.mark('crown', (0, 0, 9.5))


def tree_far(tk_, trunk_h, trunk_r, crown_z0, crown_z1, crown_r, shape, m_crown=None, fronds=False):
    p = pal()
    cyl(0, 0, 0, trunk_h, trunk_r, p['bark'], trunk_r * 0.7, segs=6)
    if fronds:
        for k in range(3):
            a = math.radians(k * 60)
            c, s = math.cos(a), math.sin(a)
            for sx in (1, -1):
                pass
            bm = bmesh.new()
            pts = [V(-crown_r * c, -crown_r * s, trunk_h - 1.0), V(crown_r * c, crown_r * s, trunk_h - 1.0), V(0.4 * c, 0.4 * s, trunk_h + 0.5), V(-0.4 * c, -0.4 * s, trunk_h + 0.5)]
            leaf_strips('f_fr', [(pts[0], pts[1], pts[2], pts[3])], p['palm'])
    else:
        lathe(shape, (0, 0, 0), m_crown or p['pine'], segs=7)


def city_palm_a_far(tk_):
    tree_far(tk_, 8.6, 0.16, 0, 0, 3.4, None, fronds=True)


def city_palm_b_far(tk_):
    tree_far(tk_, 4.6, 0.14, 0, 0, 2.2, None, fronds=True)


def city_pine_far(tk_):
    tree_far(tk_, 6.2, 0.2, 0, 0, 0, [(0.0, 6.6), (2.6, 7.0), (2.4, 7.9), (0.0, 8.3)], p_leaf(1))


def city_cypress_far(tk_):
    p = pal()
    lathe([(0.0, 0.0), (0.15, 0.0), (0.15, 0.9), (0.72, 2.6), (0.78, 4.2), (0.5, 8.0), (0.0, 10.1)], (0, 0, 0), p['pine'], segs=6)


def p_leaf(i):
    return pal()['pine']


# ---------------------------------------------------------------- lamps and railing
def city_lamp_prom(tk_):
    p = pal()
    iron, brass = p['iron'], p['brass']
    lathe([(0.0, 0.0), (0.26, 0.0), (0.26, 0.06), (0.2, 0.12), (0.2, 0.3), (0.15, 0.44), (0.12, 0.56), (0.12, 0.64), (0.0, 0.64)], (0, 0, 0), p['sage'], segs=16)
    lathe([(0.0, 0.6), (0.1, 0.6), (0.075, 0.9), (0.07, 3.5), (0.09, 3.6), (0.0, 3.62)], (0, 0, 0), p['sage'], segs=16)
    for z, r in ((0.95, 0.105), (1.0, 0.09), (3.3, 0.1), (3.37, 0.11)):
        lathe([(r - 0.03, 0.0), (r, 0.0), (r, 0.04), (r - 0.03, 0.04)], (0, 0, z), brass, segs=14)
    # fluting: slim ribs up the base of the post
    for k in range(8):
        a = k * math.pi / 4
        rod(V(math.cos(a) * 0.1, math.sin(a) * 0.1, 1.1), V(math.cos(a) * 0.082, math.sin(a) * 0.082, 3.1), 0.008, brass, 4) if False else None
    # two scrolled arms each end carrying a frosted globe, a centre lantern on top
    for sgn in (1, -1):
        pts = [V(0, 0, 3.4), V(0.0, sgn * 0.2, 3.52), V(0.0, sgn * 0.5, 3.52), V(0.0, sgn * 0.72, 3.38), V(0.0, sgn * 0.8, 3.26)]
        tube(pts, 0.022, p['sage'], 6)
        tk.arc('scroll', (0.0, sgn * 0.28, 3.43), 0.09, 90 if sgn > 0 else 90, 360 if sgn > 0 else 360, 0.014, brass, C(), plane='yz', steps=7, segs=4)
        lathe([(0.0, 0.0), (0.08, 0.0), (0.07, 0.05), (0.0, 0.05)], (0.0, sgn * 0.8, 3.22), brass, segs=12)
        blob(V(0.0, sgn * 0.8, 3.06), V(0.17, 0.17, 0.17), p['lamp'], 12, 8)
        lathe([(0.0, 0.0), (0.1, 0.0), (0.12, 0.05), (0.0, 0.1)], (0.0, sgn * 0.8, 3.2), p['sage'], segs=12) if False else None
    lathe([(0.0, 3.6), (0.14, 3.62), (0.16, 3.68), (0.12, 3.78), (0.1, 4.0), (0.0, 4.02)], (0, 0, 0), p['lamp'], segs=8)
    lathe([(0.0, 4.0), (0.19, 4.0), (0.1, 4.12), (0.0, 4.22)], (0, 0, 0), p['sage'], segs=8)
    for k in range(4):
        a = k * math.pi / 2 + 0.78
        rod(V(math.cos(a) * 0.14, math.sin(a) * 0.14, 3.65), V(math.cos(a) * 0.1, math.sin(a) * 0.1, 3.98), 0.012, p['sage'], 4)
    K.mark('light', (0, 0, 3.06)); K.mark('front', (0, -0.5, 0))


def city_lamp_prom_far(tk_):
    p = pal()
    lathe([(0.0, 0.0), (0.26, 0.0), (0.2, 0.3), (0.08, 0.6), (0.07, 3.6), (0.0, 3.62)], (0, 0, 0), p['sage'], segs=6)
    hbox('f_arm', -0.02, -0.8, 3.38, 0.02, 0.8, 3.45, p['sage'])
    for sgn in (1, -1):
        blob(V(0.0, sgn * 0.8, 3.06), V(0.17, 0.17, 0.17), p['lamp'], 6, 4)
    lathe([(0.0, 3.62), (0.15, 3.7), (0.1, 4.0), (0.0, 4.2)], (0, 0, 0), p['lamp'], segs=6)


def city_lamp_old(tk_):
    p = pal()
    iron = p['iron']
    lathe([(0.0, 0.0), (0.16, 0.0), (0.16, 0.05), (0.12, 0.1), (0.1, 0.25), (0.06, 0.4), (0.05, 1.7), (0.07, 1.78), (0.0, 1.8)], (0, 0, 0), p['sage'], segs=14)
    lathe([(0.075, 0.0), (0.09, 0.0), (0.09, 0.05), (0.075, 0.05)], (0, 0, 0.85), p['brass'], segs=12)
    # bracket: an S-scroll out from the top and a diagonal strut
    tube([V(0, 0, 1.75), V(0, -0.1, 1.9), V(0, -0.35, 1.92), V(0, -0.55, 1.84)], 0.02, iron, 6)
    tk.arc('scroll', (0, -0.22, 1.8), 0.09, 180, 450, 0.013, iron, C(), plane='yz', steps=8, segs=4)
    rod(V(0, 0, 1.3), V(0, -0.45, 1.8), 0.014, iron, 5)
    # the lantern: a six-sided cage, glass, flame, cap and ring
    cx, cy, cz = 0.0, -0.55, 1.45
    lathe([(0.0, 0.0), (0.1, 0.0), (0.12, 0.04), (0.0, 0.04)], (cx, cy, cz), iron, segs=6)
    lathe([(0.1, 0.04), (0.14, 0.38)], (cx, cy, cz), p['glass'], segs=6)
    for k in range(6):
        a = k * math.pi / 3
        rod(V(cx + math.cos(a) * 0.1, cy + math.sin(a) * 0.1, cz + 0.04), V(cx + math.cos(a) * 0.14, cy + math.sin(a) * 0.14, cz + 0.38), 0.009, iron, 4)
    lathe([(0.0, 0.0), (0.045, 0.02), (0.04, 0.2), (0.0, 0.24)], (cx, cy, cz + 0.06), p['lamp'], segs=8)
    lathe([(0.0, 0.0), (0.17, 0.0), (0.12, 0.08), (0.04, 0.14), (0.0, 0.16)], (cx, cy, cz + 0.38), iron, segs=6)
    tk.arc('ring', (cx, cy, cz + 0.58), 0.045, 0, 360, 0.008, iron, C(), plane='yz', steps=8, segs=4)
    K.mark('light', (cx, cy, cz + 0.2)); K.mark('front', (0, -0.8, 0))


def city_railing(tk_):
    p = pal()
    st = p['stone']
    hbox('base', -1.5, -0.14, 0.0, 1.5, 0.14, 0.16, st, bevel=0.015)
    hbox('plinth', -1.5, -0.1, 0.16, 1.5, 0.1, 0.24, st, bevel=0.01)
    hbox('rail', -1.5, -0.12, 0.88, 1.5, 0.12, 0.98, st, bevel=0.025)
    hbox('railmid', -1.5, -0.085, 0.84, 1.5, 0.085, 0.88, st, bevel=0.01)
    prof = [(0.0, 0.0), (0.035, 0.0), (0.04, 0.03), (0.032, 0.05), (0.055, 0.12), (0.062, 0.2), (0.035, 0.3), (0.028, 0.4), (0.04, 0.46), (0.05, 0.54), (0.035, 0.6), (0.0, 0.6)]
    n = 13
    for k in range(n):
        x = -1.26 + k * 0.21
        lathe(prof, (x, 0, 0.24), st, segs=8)
    for sx in (-1.5, 1.5):
        # end piers: shaft, cap and a ball finial (half a pier each end so lengths join)
        hbox('pier', sx - 0.0 - 0.12 if sx > 0 else sx, -0.12, 0.24, sx if sx > 0 else sx + 0.12, 0.12, 0.88, st, bevel=0.015)
    K.mark('front', (0, -0.3, 0))


def city_lamp_prom_dummy():
    pass


# ---------------------------------------------------------------- street furniture and small buildings
def striped_cone(cx, cy, prof, n, mats, sag=0.05, cols=4, tilt=None, name='cone'):
    """A fabric cone (parasol, kiosk roof) of n wedges, alternately painted `mats`, with the cloth sagging between ribs. prof: (r, z) points from rim to tip.
    Both sides are drawn."""
    bms = [bmesh.new() for _ in mats]
    for i in range(n):
        bm = bms[i % len(mats)]
        grid = []
        for c in range(cols + 1):
            a = 2 * math.pi * (i + c / cols) / n
            f = 4 * (c / cols) * (1 - c / cols)          # 0 at the ribs, 1 mid-wedge
            row = []
            for j, (r, z) in enumerate(prof):
                rr = r * (1 - sag * f * (1 if j < len(prof) - 1 else 0))
                row.append(V((cx + math.cos(a) * rr, cy + math.sin(a) * rr, z - sag * f * 0.5 * (r / max(prof[0][0], 1e-6)))))
            grid.append(row)
        for c in range(cols):
            for j in range(len(prof) - 1):
                q = [grid[c][j], grid[c + 1][j], grid[c + 1][j + 1], grid[c][j + 1]]
                if q[2] == q[3]:
                    q = q[:3]
                bm.faces.new([bm.verts.new(v) for v in q])
                bm.faces.new([bm.verts.new(v) for v in reversed(q)])
    return [mesh(name, bm, m, 0) for bm, m in zip(bms, mats)]


def city_fountain(tk_):
    p = pal()
    st, st2 = p['stone'], p['stone2']
    water = M('glass_city_water', '#BFE3EA', rough=0.1, paint=0.0)
    # basin: a moulded rim, a thick wall, and the water just below the lip
    lathe([(1.15, 0.0), (1.6, 0.0), (1.66, 0.08), (1.62, 0.2), (1.7, 0.3), (1.78, 0.4), (1.78, 0.62), (1.66, 0.68), (1.6, 0.62), (1.58, 0.38), (1.4, 0.3), (0.0, 0.3)], (0, 0, 0), st, segs=32)
    lathe([(0.0, 0.54), (1.58, 0.54), (1.58, 0.56), (0.0, 0.56)], (0, 0, 0), water, segs=32)
    # first pedestal, the big bowl, second stem, the small bowl, a finial with the spout
    lathe([(0.0, 0.3), (0.38, 0.3), (0.3, 0.45), (0.22, 0.6), (0.2, 1.0), (0.26, 1.1), (0.0, 1.1)], (0, 0, 0), st, segs=20)
    lathe([(0.0, 1.05), (0.25, 1.05), (0.7, 1.2), (1.0, 1.4), (1.05, 1.52), (0.98, 1.54), (0.92, 1.42), (0.55, 1.34), (0.0, 1.34)], (0, 0, 0), st, segs=28)
    lathe([(0.0, 1.46), (0.82, 1.46), (0.82, 1.5), (0.0, 1.5)], (0, 0, 0), water, segs=28)
    lathe([(0.0, 1.34), (0.14, 1.34), (0.1, 1.6), (0.12, 1.9), (0.2, 2.0), (0.0, 2.0)], (0, 0, 0), st, segs=14)
    lathe([(0.0, 1.95), (0.18, 1.95), (0.46, 2.1), (0.62, 2.3), (0.64, 2.38), (0.58, 2.38), (0.54, 2.28), (0.3, 2.18), (0.0, 2.15)], (0, 0, 0), st, segs=22)
    lathe([(0.0, 2.25), (0.5, 2.25), (0.5, 2.28), (0.0, 2.28)], (0, 0, 0), water, segs=22)
    lathe([(0.0, 2.15), (0.09, 2.15), (0.07, 2.5), (0.12, 2.7), (0.09, 2.9), (0.0, 3.0)], (0, 0, 0), st, segs=12)
    lathe([(0.0, 2.55), (0.17, 2.6), (0.12, 2.7), (0.0, 2.72)], (0, 0, 0), st2, segs=12) if False else None
    blob(V(0, 0, 3.08), V(0.1, 0.1, 0.13), st, 10, 6)
    # eight lion-mask spouts on the rim of the big bowl with arcs of water down to the basin, and the plumes of the middle
    for k in range(8):
        a = 2 * math.pi * k / 8
        ca, sa = math.cos(a), math.sin(a)
        blob(V(ca * 1.02, sa * 1.02, 1.42), V(0.08, 0.08, 0.08), st2, 8, 5)
        pts = [V(ca * 1.05, sa * 1.05, 1.42), V(ca * 1.25, sa * 1.25, 1.35), V(ca * 1.45, sa * 1.45, 1.0), V(ca * 1.55, sa * 1.55, 0.58)]
        tube(pts, 0.018, water, 4)
        pts = [V(ca * 0.58, sa * 0.58, 2.22), V(ca * 0.62, sa * 0.62, 2.1), V(ca * 0.74, sa * 0.74, 1.85), V(ca * 0.88, sa * 0.88, 1.5)] if k % 2 else None
        if pts:
            tube(pts, 0.014, water, 4)
    for k in range(5):
        a = 2 * math.pi * k / 5
        pts = [V(0, 0, 3.0), V(math.cos(a) * 0.12, math.sin(a) * 0.12, 3.25), V(math.cos(a) * 0.3, math.sin(a) * 0.3, 3.2), V(math.cos(a) * 0.4, math.sin(a) * 0.4, 2.9)]
        tube(pts, 0.012, water, 4)
    # putti-less decoration: egg and dart bands round the rim
    for k in range(24):
        a = 2 * math.pi * k / 24
        blob(V(math.cos(a) * 1.78, math.sin(a) * 1.78, 0.52), V(0.05, 0.05, 0.07), st2, 6, 4)
    K.mark('front', (0, -2.0, 0))


def city_fountain_far(tk_):
    p = pal()
    lathe([(1.15, 0.0), (1.8, 0.0), (1.8, 0.65), (1.55, 0.6), (0.0, 0.3)], (0, 0, 0), p['stone'], segs=8)
    lathe([(0.2, 0.3), (0.2, 1.1), (1.05, 1.4), (0.0, 1.34)], (0, 0, 0), p['stone'], segs=8)
    lathe([(0.1, 1.34), (0.1, 2.0), (0.64, 2.38), (0.0, 2.15)], (0, 0, 0), p['stone'], segs=8)
    lathe([(0.09, 2.15), (0.07, 3.0)], (0, 0, 0), p['stone'], segs=6)


def city_kiosk(tk_):
    p = pal()
    R = 1.45
    hbox('plinth', -R * 0.95, -R * 0.95, 0.0, R * 0.95, R * 0.95, 0.0001, p['stone']) if False else None
    lathe([(0.0, 0.0), (1.62, 0.0), (1.62, 0.1), (1.52, 0.18), (0.0, 0.18)], (0, 0, 0), p['stone'], segs=8)
    lathe([(0.0, 0.17), (1.46, 0.17), (1.46, 0.19), (0.0, 0.19)], (0, 0, 0), p['dark'], segs=8)
    apo = R * math.cos(math.pi / 8)            # apothem of the octagon
    side = 2 * R * math.sin(math.pi / 8)
    zc = 2.35
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8       # centre of side k
        deg = math.degrees(a)
        front = abs(((deg + 90) % 360)) < 1 or abs(((deg + 90) % 360) - 360) < 1
        # build facing +x (the side at the apothem), then turn
        parts = []
        if front:
            # the serving window: counter, a header, two jambs, a hinged shutter propped up
            parts.append(hbox('fl', apo - 0.06, -side / 2, 0.19, apo + 0.06, side / 2, 1.0, p['sage'], bevel=0.01))
            parts.append(hbox('fh', apo - 0.06, -side / 2, 1.95, apo + 0.06, side / 2, zc, p['cream'], bevel=0.01))
            for sg in (1, -1):
                parts.append(hbox('fj', apo - 0.06, sg * (side / 2 - 0.11) - 0.11 * 0 - 0.11 * (sg < 0) + 0.0, 1.0, apo + 0.06, sg * (side / 2 - 0.11) + 0.11 * (sg > 0) * 0, 1.95, p['cream'], bevel=0.01)) if False else None
                parts.append(hbox('fj', apo - 0.06, min(sg * side / 2, sg * (side / 2 - 0.12)), 1.0, apo + 0.06, max(sg * side / 2, sg * (side / 2 - 0.12)), 1.95, p['cream'], bevel=0.01))
            parts.append(hbox('ct', apo - 0.05, -side / 2 - 0.02, 1.0, apo + 0.4, side / 2 + 0.02, 1.06, p['pale'], bevel=0.015))
            parts.append(hbox('shut', apo + 0.1, -side / 2 + 0.1, 2.0, apo + 0.62, side / 2 - 0.1, 2.05, p['coral'], bevel=0.01))
            for sg in (1, -1):
                parts.append(rod(V((apo + 0.1, sg * (side / 2 - 0.1), 1.96)), V((apo + 0.56, sg * (side / 2 - 0.1), 2.0)), 0.01, p['brass'], 4))
        else:
            parts.append(hbox('wl', apo - 0.06, -side / 2, 0.19, apo + 0.06, side / 2, 1.0, p['sage'], bevel=0.01))
            parts.append(hbox('wh', apo - 0.06, -side / 2, 1.95, apo + 0.06, side / 2, zc, p['cream'], bevel=0.01))
            parts.append(hbox('wm', apo - 0.06, -side / 2, 1.0, apo + 0.06, side / 2, 1.95, p['cream'], bevel=0.01))
            if deg % 360 > 200 and deg % 360 < 340:
                pass
            if k in (1, 5):
                parts.append(hbox('win', apo + 0.0, -0.33, 1.2, apo + 0.065, 0.33, 1.8, p['glass']))
                parts.append(hbox('winf', apo + 0.06, -0.42, 1.12, apo + 0.1, 0.42, 1.88, p['butter'], bevel=0.015))
                parts.append(hbox('wins', apo + 0.06, -0.48, 1.04, apo + 0.18, 0.48, 1.1, p['butter'], bevel=0.01))
            if k == 3:     # the back door
                parts.append(hbox('door', apo + 0.0, -0.36, 0.19, apo + 0.09, 0.36, 1.85, p['navy'], bevel=0.015))
                parts.append(hbox('knob', apo + 0.09, 0.25, 0.95, apo + 0.12, 0.28, 0.98, p['brass']))
        for o in parts:
            if o is not None:
                tk.rot(o, 0, 0, deg, pivot=(0, 0, 0))
    # roof: eight painted wedges with a scalloped edge, a lantern knob and a weather vane
    prof = [(1.78, 2.38), (1.5, 2.62), (0.9, 3.0), (0.4, 3.3), (0.0, 3.45)]
    striped_cone(0, 0, prof, 8, [p['coral'], p['cream']], sag=0.04, cols=3, name='roof')
    for k in range(32):
        a = 2 * math.pi * k / 32
        blob(V(math.cos(a) * 1.72, math.sin(a) * 1.72, 2.36), V(0.12, 0.12, 0.1), p['coral'] if (k // 4) % 2 == 0 else p['cream'], 6, 4)
    lathe([(0.0, 3.4), (0.1, 3.42), (0.06, 3.6), (0.0, 3.7)], (0, 0, 0), p['brass'], segs=8)
    # interior: shelf, jars, till, stool
    lathe([(0.0, 0.0), (0.14, 0.0), (0.14, 0.03), (0.0, 0.03)], (0, 0, 0.2), p['dark'], segs=10) if False else None
    hbox('shelf', -0.7, 0.55, 1.35, 0.7, 0.8, 1.4, p['teak'], bevel=0.01)
    hbox('shelf2', -0.7, 0.55, 1.75, 0.7, 0.8, 1.8, p['teak'], bevel=0.01)
    for k in range(5):
        lathe([(0.0, 0.0), (0.06, 0.0), (0.06, 0.15), (0.04, 0.17), (0.04, 0.2), (0.05, 0.22), (0.0, 0.22)], (-0.55 + k * 0.28, 0.68, 1.4), [p['sky'], p['pink'], p['butter'], p['mint'], p['coral']][k], segs=8)
        lathe([(0.0, 0.0), (0.05, 0.0), (0.05, 0.1), (0.0, 0.1)], (-0.5 + k * 0.25, 0.68, 1.8), [p['mint'], p['butter'], p['pink'], p['sky'], p['cream']][k], segs=8)
    hbox('till', -0.2, -0.42, 1.06, 0.2, -0.05, 1.3, p['brass'], bevel=0.02) if False else None
    hbox('till', apo - 0.9, -0.18, 1.06, apo - 0.55, 0.2, 1.28, p['iron'], bevel=0.02)
    lathe([(0.0, 0.0), (0.18, 0.0), (0.15, 0.0), (0.0, 0.0)], (0, 0, 0), p['dark'], segs=6) if False else None
    cyl(0.1, 0.1, 0.19, 0.62, 0.17, p['pale'], 0.2, segs=12)
    cyl(0.1, 0.1, 0.62, 0.68, 0.22, p['coral'], 0.22, segs=12)
    # sign board over the window, a menu board, flower pots and a little bunting
    hbox('sign', -0.55, -apo - 0.08, 2.35, 0.55, -apo - 0.02, 2.7, p['navy'], bevel=0.02) if False else None
    hbox('sign', -0.7, -apo - 0.12, 2.42, 0.7, -apo - 0.04, 2.62, p['navy'], bevel=0.02)
    hbox('signc', -0.62, -apo - 0.125, 2.46, 0.62, -apo - 0.115, 2.58, p['butter'])
    hbox('menu', 0.85, -apo - 0.1, 1.15, 1.25, -apo - 0.05, 1.75, p['dark'], bevel=0.015)
    hbox('menup', 0.88, -apo - 0.11, 1.2, 1.22, -apo - 0.1, 1.7, p['canvas'])
    for sg in (1, -1):
        cyl(sg * 0.95, -apo - 0.4, 0.19, 0.5, 0.12, p['coral'], 0.16, segs=10)
        for k in range(5):
            blob(V(sg * 0.95 + (k - 2) * 0.05, -apo - 0.4 + ((k % 2) - 0.5) * 0.06, 0.58 + 0.04 * (k % 3)), V(0.07, 0.07, 0.07), [p['pink'], p['butter'], p['cream']][k % 3], 6, 4)
        blob(V(sg * 0.95, -apo - 0.4, 0.55), V(0.14, 0.14, 0.1), p['leaf'], 8, 5)
    K.mark('serve', (0, -apo - 0.4, 0.19)); K.mark('stand', (0, 0.0, 0.19)); K.mark('front', (0, -2.2, 0))


def city_kiosk_far(tk_):
    p = pal()
    lathe([(0.0, 0.0), (1.62, 0.0), (1.62, 0.18), (0.0, 0.18)], (0, 0, 0), p['stone'], segs=8)
    lathe([(1.45, 0.19), (1.45, 1.95)], (0, 0, 0), p['sage'], segs=8)
    lathe([(1.45, 1.95), (1.45, 2.35)], (0, 0, 0), p['cream'], segs=8)
    striped_cone(0, 0, [(1.78, 2.38), (0.9, 3.0), (0.0, 3.45)], 4, [p['coral'], p['cream']], sag=0.0, cols=1)


def city_stall(tk_):
    p = pal()
    W, D = 2.5, 1.4
    # posts, back frame, table
    for sx in (1, -1):
        for sy, h in ((1, 2.45), (-1, 2.05)):
            lathe([(0.0, 0.0), (0.04, 0.0), (0.035, 0.1), (0.035, h), (0.04, h), (0.0, h + 0.02)], (sx * (W / 2 - 0.05), sy * (D / 2 - 0.05), 0.0), p['dark'], segs=8)
    hbox('back', -W / 2 + 0.05, D / 2 - 0.07, 0.0, W / 2 - 0.05, D / 2 - 0.04, 1.15, p['pale'], bevel=0.01)
    for k in range(-5, 6):
        hbox('plank', k * 0.21 - 0.095, D / 2 - 0.095, 0.0, k * 0.21 + 0.095, D / 2 - 0.07, 1.15, p['teak'], bevel=0.004)
    hbox('table', -W / 2, -0.55, 0.78, W / 2, 0.45, 0.84, p['teak'], bevel=0.015)
    hbox('apron', -W / 2 + 0.04, -0.55, 0.0, W / 2 - 0.04, -0.5, 0.78, p['coral'], bevel=0.01)
    for sx in (1, -1):
        hbox('tleg', sx * (W / 2 - 0.1) - 0.04, -0.5, 0.0, sx * (W / 2 - 0.1) + 0.04, 0.4, 0.78, p['dark'], bevel=0.008)
    hbox('shelf', -W / 2 + 0.06, 0.45, 0.0, W / 2 - 0.06, D / 2 - 0.07, 0.12, p['dark']) if False else None
    hbox('lowshelf', -W / 2 + 0.1, -0.45, 0.3, W / 2 - 0.1, 0.4, 0.34, p['pale'])
    # striped awning: sloped, with a scalloped front valance, an eave bar and hanging lamp
    n = 14
    xs = [-W / 2 - 0.12 + (W + 0.24) * i / n for i in range(n + 1)]
    for i in range(n):
        m = [p['coral'], p['cream']][i % 2]
        pts = [(D / 2 + 0.1, 2.5), (0.0, 2.38), (-D / 2 - 0.3, 2.06), (-D / 2 - 0.3, 2.02), (0.0, 2.34), (D / 2 + 0.1, 2.46)]
        extrude('awn', pts, 'x', xs[i], xs[i + 1], m, 50)
        blob(V((xs[i] + xs[i + 1]) / 2, -D / 2 - 0.3, 1.97), V((xs[i + 1] - xs[i]) / 2, 0.015, 0.09), m, 8, 4)
    rod(V((-W / 2 - 0.12, -D / 2 - 0.3, 2.04)), V((W / 2 + 0.12, -D / 2 - 0.3, 2.04)), 0.014, p['dark'], 5)
    rod(V((0, 0, 2.37)), V((0, 0, 2.15)), 0.007, p['iron'], 4)
    lathe([(0.0, 0.0), (0.08, 0.04), (0.07, 0.14), (0.0, 0.16)], (0, 0, 1.98), p['lamp'], segs=8)
    # goods: three crates of produce, a scale, jars and a price board
    cols = [p['coral'], p['butter'], p['leaf'], p['pink'], p['mint'], p['sky']]
    for ci, (cx, cc) in enumerate(((-0.8, 0), (0.0, 1), (0.8, 2))):
        x0, x1, y0, y1, z0 = cx - 0.34, cx + 0.34, -0.4, 0.05, 0.84
        hbox('cb', x0, y0, z0, x1, y1, z0 + 0.03, p['pale'])
        for k in range(3):
            z = z0 + 0.03 + k * 0.05
            hbox('cs', x0, y0, z, x1, y0 + 0.02, z + 0.04, p['pale']); hbox('cs', x0, y1 - 0.02, z, x1, y1, z + 0.04, p['pale'])
            hbox('cs', x0, y0, z, x0 + 0.02, y1, z + 0.04, p['pale']); hbox('cs', x1 - 0.02, y0, z, x1, y1, z + 0.04, p['pale'])
        for q in range(9):
            fx = x0 + 0.1 + (q % 3) * 0.14
            fy = y0 + 0.09 + (q // 3) * 0.13
            blob(V(fx, fy, z0 + 0.12 + 0.02 * (q % 2)), V(0.062, 0.062, 0.058), [cols[(cc * 2) % 6], cols[(cc * 2 + 1) % 6]][q % 2], 8, 4)
    # a big pumpkin and a basket on the low shelf
    blob(V(-0.7, 0.0, 0.42), V(0.17, 0.17, 0.12), p['coral'], 8, 5)
    cyl(0.6, 0.0, 0.34, 0.5, 0.14, p['pale'], 0.18, segs=10)
    for k in range(4):
        blob(V(0.58 + (k % 2) * 0.1, (k // 2) * 0.1 - 0.05, 0.54), V(0.06, 0.06, 0.06), p['butter'], 6, 4)
    hbox('board', 0.4, 0.38, 0.88, 0.95, 0.42, 1.18, p['navy'], bevel=0.01)
    hbox('boardp', 0.43, 0.375, 0.92, 0.92, 0.38, 1.14, p['canvas'])
    for k in range(3):
        lathe([(0.0, 0.0), (0.05, 0.0), (0.05, 0.12), (0.03, 0.14), (0.0, 0.14)], (-1.05 + k * 0.1, 0.25, 0.84), [p['pink'], p['sky'], p['butter']][k], segs=8)
    # little balance scale
    rod(V((0.1, 0.3, 0.84)), V((0.1, 0.3, 1.1)), 0.012, p['brass'], 5)
    rod(V((-0.05, 0.3, 1.1)), V((0.25, 0.3, 1.1)), 0.008, p['brass'], 4)
    for sx in (-0.05, 0.25):
        lathe([(0.0, 0.0), (0.06, 0.03), (0.0, 0.03)], (sx, 0.3, 0.98), p['brass'], segs=8)
    K.mark('serve', (0, -0.9, 0)); K.mark('stand', (0, 0.0, 0)); K.mark('front', (0, -1.2, 0))


def city_cafe_set(tk_):
    p = pal()
    iron = p['iron']
    # round table: marble top on a cast pedestal; the pole of the parasol goes through its middle
    lathe([(0.0, 0.0), (0.23, 0.0), (0.24, 0.03), (0.16, 0.08), (0.05, 0.18), (0.04, 0.68), (0.07, 0.72), (0.0, 0.72)], (0, 0, 0), iron, segs=14)
    lathe([(0.0, 0.72), (0.34, 0.72), (0.36, 0.745), (0.35, 0.765), (0.0, 0.765)], (0, 0, 0), p['sage'], segs=24)
    lathe([(0.0, 0.76), (0.34, 0.76), (0.34, 0.785), (0.0, 0.785)], (0, 0, 0), p['stone'], segs=24)
    lathe([(0.02, 0.0), (0.02, 2.4)], (0, 0, 0), p['dark'], segs=6) if False else None
    rod(V((0, 0, 0.7)), V((0, 0, 2.38)), 0.017, p['dark'], 8)
    # the parasol canopy: eight wedges
    prof = [(1.3, 2.0), (1.1, 2.2), (0.6, 2.38), (0.2, 2.47), (0.0, 2.5)]
    striped_cone(0, 0, prof, 8, [p['sky'], p['cream']], sag=0.05, cols=3, name='para')
    for k in range(16):
        a = 2 * math.pi * k / 16
        blob(V(math.cos(a) * 1.28, math.sin(a) * 1.28, 1.98), V(0.12, 0.12, 0.07), p['sky'] if (k // 2) % 2 == 0 else p['cream'], 6, 4)
    lathe([(0.0, 2.45), (0.05, 2.48), (0.0, 2.6)], (0, 0, 0), p['brass'], segs=6)
    for k in range(8):
        a = 2 * math.pi * k / 8
        rod(V((0, 0, 2.38)), V((math.cos(a) * 1.15, math.sin(a) * 1.15, 2.05)), 0.007, p['iron'], 4)
    # two bistro chairs: bentwood back loop, round seat, four legs, crossed ring
    for ang in (-90 - 40, -90 + 40) if False else (-35, 215):
        a = math.radians(ang)
        cx, cy = math.cos(a) * 0.74, math.sin(a) * 0.74
        fx, fy = -math.cos(a), -math.sin(a)      # facing the table
        sx, sy = -fy, fx
        sc = V(cx, cy, 0.0)

        def L(f, s, z):
            return V(cx + fx * f + sx * s, cy + fy * f + sy * s, z)
        lathe([(0.0, 0.0), (0.2, 0.0), (0.21, 0.025), (0.0, 0.025)], (cx, cy, 0.44), p['pale'], segs=16)
        tk.soft('seat', cx - 0.15, cy - 0.15, 0.465, cx + 0.15, cy + 0.15, 0.495, p['coral'], C(), r=0.03, puff=0.012, cuts=4)
        for f, s in ((0.15, 0.15), (0.15, -0.15), (-0.15, 0.15), (-0.15, -0.15)):
            top = L(f, s, 0.44)
            bot = L(f * 1.5, s * 1.5, 0.0)
            rod(bot, top, 0.014, iron, 6)
        tk.arc('ring', (cx, cy, 0.22), 0.2, 0, 360, 0.008, iron, C(), plane='xy', steps=12, segs=4)
        # back: a bent loop through two rear posts
        back = [L(-0.16, 0.16, 0.45), L(-0.18, 0.16, 0.7), L(-0.2, 0.1, 0.88), L(-0.21, 0.0, 0.92), L(-0.2, -0.1, 0.88), L(-0.18, -0.16, 0.7), L(-0.16, -0.16, 0.45)]
        tube(back, 0.014, iron, 6)
        tube([L(-0.18, -0.15, 0.62), L(-0.2, 0.0, 0.66), L(-0.18, 0.15, 0.62)], 0.012, iron, 5)
        tube([L(-0.19, -0.09, 0.78), L(-0.2, 0.0, 0.8), L(-0.19, 0.09, 0.78)], 0.012, iron, 5)
    K.mark('seat_0', (math.cos(math.radians(-35)) * 0.74, math.sin(math.radians(-35)) * 0.74, 0.5)); K.mark('seat_1', (math.cos(math.radians(215)) * 0.74, math.sin(math.radians(215)) * 0.74, 0.5)); K.mark('front', (0, -1.4, 0))


def city_cafe_set_far(tk_):
    p = pal()
    lathe([(0.24, 0.0), (0.05, 0.2), (0.04, 0.72), (0.36, 0.72), (0.0, 0.78)], (0, 0, 0), p['sage'], segs=6)
    rod(V((0, 0, 0.7)), V((0, 0, 2.4)), 0.02, p['dark'], 4)
    striped_cone(0, 0, [(1.3, 2.0), (0.6, 2.38), (0.0, 2.5)], 4, [p['sky'], p['cream']], sag=0.0, cols=1)
    for ang in (-35, 215):
        a = math.radians(ang)
        hbox('f_ch', math.cos(a) * 0.74 - 0.17, math.sin(a) * 0.74 - 0.17, 0.0, math.cos(a) * 0.74 + 0.17, math.sin(a) * 0.74 + 0.17, 0.5, p['coral'])


def city_parasol_beach(tk_):
    p = pal()
    # a sand mound, the pole, a big striped canopy tilted a little, and two loungers either side
    lathe([(0.0, 0.0), (1.6, 0.0), (1.5, 0.05), (0.6, 0.12), (0.0, 0.14)], (0, 0, 0), p['sand'], segs=20)
    rod(V((0, 0, 0.1)), V((0.0, 0.0, 2.55)), 0.028, p['pale'], 8)
    rod(V((0, 0, 1.0)), V((0, 0, 1.06)), 0.04, p['brass'], 8)
    prof = [(1.35, 2.05), (1.15, 2.28), (0.65, 2.48), (0.22, 2.6), (0.0, 2.63)]
    striped_cone(0, 0, prof, 8, [p['coral'], p['cream']], sag=0.06, cols=3, name='para')
    for k in range(16):
        a = 2 * math.pi * k / 16
        blob(V(math.cos(a) * 1.32, math.sin(a) * 1.32, 2.03), V(0.13, 0.13, 0.07), p['coral'] if (k // 2) % 2 == 0 else p['cream'], 6, 4)
    lathe([(0.0, 2.6), (0.06, 2.63), (0.0, 2.78)], (0, 0, 0), p['brass'], segs=6)
    for k in range(8):
        a = 2 * math.pi * k / 8
        rod(V((0, 0, 2.5)), V((math.cos(a) * 1.25, math.sin(a) * 1.25, 2.1)), 0.006, p['iron'], 4)
    for sx in (-1, 1):
        x = sx * 0.62
        # lounger: frame on four legs, a sling of cloth, the back raised, a pillow
        hbox('sling', x - 0.28, -0.9, 0.3, x + 0.28, 0.35, 0.34, p['sky'], bevel=0.012)
        for sg in (1, -1):
            rod(V((x + sg * 0.3, -0.9, 0.32)), V((x + sg * 0.3, 0.35, 0.32)), 0.017, p['pale'], 6)
            rod(V((x + sg * 0.3, -0.9, 0.32)), V((x + sg * 0.3, -0.9, 0.0)), 0.017, p['pale'], 6)
            rod(V((x + sg * 0.3, 0.35, 0.32)), V((x + sg * 0.3, 0.35, 0.0)), 0.017, p['pale'], 6)
            rod(V((x + sg * 0.3, 0.35, 0.32)), V((x + sg * 0.3, 0.75, 0.62)), 0.017, p['pale'], 6)
        tk.soft('back', x - 0.28, 0.33, 0.3, x + 0.28, 0.78, 0.66, p['sky'], C(), r=0.02, puff=0.01, cuts=3) if False else None
        bk = hbox('backs', x - 0.28, 0.35, 0.32, x + 0.28, 0.375, 0.7, p['sky'], bevel=0.01)
        tk.rot(bk, -35, 0, 0, pivot=(x, 0.35, 0.32))
        tk.soft('pillow', x - 0.2, 0.52, 0.5, x + 0.2, 0.7, 0.62, p['cream'], C(), r=0.04, puff=0.025, cuts=4)
        # a towel stripe along the sling
        for q in range(3):
            hbox('str', x - 0.28, -0.7 + q * 0.2, 0.34, x + 0.28, -0.65 + q * 0.2, 0.343, p['cream'])
    C().objects[:] if False else None
    K.mark('seat_0', (-0.62, -0.1, 0.34)); K.mark('seat_1', (0.62, -0.1, 0.34)); K.mark('front', (0, -1.6, 0))


def city_parasol_beach_far(tk_):
    p = pal()
    rod(V((0, 0, 0.1)), V((0, 0, 2.6)), 0.03, p['pale'], 4)
    striped_cone(0, 0, [(1.35, 2.05), (0.65, 2.48), (0.0, 2.63)], 4, [p['coral'], p['cream']], sag=0.0, cols=1)
    for sx in (-1, 1):
        hbox('f_lng', sx * 0.62 - 0.3, -0.9, 0.0, sx * 0.62 + 0.3, 0.75, 0.34, p['sky'])
    lathe([(0.0, 0.0), (1.6, 0.0), (0.0, 0.14)], (0, 0, 0), p['sand'], segs=6)


def city_lifeguard(tk_):
    p = pal()
    pink, cream, mint, wood = p['pink'], p['cream'], p['mint'], p['pale']
    ZD = 1.3          # deck height
    # stilts and braces
    for sx in (1, -1):
        for sy in (1, -1):
            lathe([(0.0, -0.3), (0.09, -0.3), (0.1, 0.0), (0.095, ZD), (0.0, ZD + 0.02)], (sx * 1.0, sy * 0.9, 0.0), p['dark'], segs=10)
    for z0, z1 in ((0.2, 1.1), (1.1, 0.2)):
        for sy in (1, -1):
            rod(V((-1.0, sy * 0.9, z0)), V((1.0, sy * 0.9, z1)), 0.028, wood, 6)
        for sx in (1, -1):
            rod(V((sx * 1.0, -0.9, z0)), V((sx * 1.0, 0.9, z1)), 0.028, wood, 6)
    # deck, with planks, an edge board and a railing round three sides
    hbox('deck', -1.2, -1.1, ZD - 0.08, 1.2, 1.1, ZD, p['teak'], bevel=0.01)
    for k in range(-5, 6):
        hbox('pl', -1.2, k * 0.2 - 0.002, ZD, 1.2, k * 0.2 + 0.002, ZD + 0.004, p['dark'])
    for sx in (-1.2, 1.2):
        hbox('edge', sx - 0.03, -1.1, ZD - 0.2, sx + 0.03, 1.1, ZD - 0.08, cream)
    hbox('edgef', -1.2, -1.13, ZD - 0.2, 1.2, -1.07, ZD - 0.08, cream)
    hbox('edgeb', -1.2, 1.07, ZD - 0.2, 1.2, 1.13, ZD - 0.08, cream)
    # cabin: walls with the front open as a serving window, door on the right wall, pitched roof
    X0, X1, Y0, Y1 = -0.85, 0.85, -0.2, 0.9
    zc = ZD + 1.45
    hbox('floor', X0, Y0, ZD, X1, Y1, ZD + 0.03, p['dark'])
    hbox('back', X0, Y1 - 0.06, ZD, X1, Y1, zc, pink, bevel=0.008)
    for sx in (X0, X1 - 0.06):
        hbox('side', sx, Y0, ZD, sx + 0.06, Y1, zc, pink, bevel=0.008)
    hbox('fl', X0, Y0, ZD, X1, Y0 + 0.06, ZD + 0.85, pink, bevel=0.008)
    hbox('fh', X0, Y0, ZD + 1.25, X1, Y0 + 0.06, zc, pink, bevel=0.008)
    for sx in (X0, X1 - 0.14):
        hbox('fp', sx, Y0, ZD + 0.85, sx + 0.14, Y0 + 0.06, ZD + 1.25, pink, bevel=0.008)
    hbox('sill', X0 + 0.14, Y0 - 0.18, ZD + 0.85, X1 - 0.14, Y0 + 0.06, ZD + 0.9, cream, bevel=0.01)
    # white boards over the pink, as stripes
    for k in range(6):
        z = ZD + 0.15 + k * 0.2
        if z + 0.06 < ZD + 0.85 or z > ZD + 1.25:
            hbox('band', X0 - 0.01, Y1 - 0.065, z, X1 + 0.01, Y1 + 0.005, z + 0.07, cream) if k % 2 == 0 else None
    for z in (ZD + 0.1, ZD + 1.38):
        hbox('trim', X0 - 0.02, Y0 - 0.02, z, X1 + 0.02, Y0 + 0.07, z + 0.07, cream, bevel=0.008)
    # shutter flap held up on two stays, a window in each side
    hbox('shutter', X0 + 0.1, Y0 - 0.55, ZD + 1.38, X1 - 0.1, Y0 - 0.5, ZD + 1.43, mint, bevel=0.01)
    for sx in (X0 + 0.14, X1 - 0.14):
        rod(V((sx, Y0 - 0.52, ZD + 1.4)), V((sx, Y0 - 0.02, ZD + 1.1)), 0.01, p['iron'], 4)
    for sx in (X0 - 0.0, X1 - 0.07):
        hbox('sw', sx, 0.1, ZD + 0.85, sx + 0.07, 0.6, ZD + 1.3, p['glass'])
        hbox('swf', sx - 0.01, 0.06, ZD + 0.82, sx + 0.08, 0.64, ZD + 0.88, cream)
    # roof: two sloping boards, with an eave overhang and a ridge cap
    extrude('roof', [(-1.1, zc), (0.0, zc + 0.7), (1.1, zc), (1.1, zc - 0.07), (0.0, zc + 0.62), (-1.1, zc - 0.07)], 'y', -0.0 - 0.0, 0.0, mint, 0) if False else None
    extrude('roof', [(Y0 - 0.55, zc), (0.35, zc + 0.62), (Y1 + 0.35, zc), (Y1 + 0.35, zc - 0.07), (0.35, zc + 0.55), (Y0 - 0.55, zc - 0.07)], 'x', X0 - 0.3, X1 + 0.3, mint, 40) if False else None
    extrude('roof', [(Y0 - 0.6, zc - 0.02), (0.35, zc + 0.62), (Y1 + 0.4, zc - 0.02), (Y1 + 0.4, zc - 0.09), (0.35, zc + 0.54), (Y0 - 0.6, zc - 0.09)], 'x', X0 - 0.3, X1 + 0.3, mint, 40)
    extrude('gable', [(Y0, zc), (0.35, zc + 0.52), (Y1, zc)], 'x', X0 - 0.0, X0 + 0.06, pink, 0)
    extrude('gable', [(Y0, zc), (0.35, zc + 0.52), (Y1, zc)], 'x', X1 - 0.06, X1, pink, 0)
    for k in range(7):
        blob(V(X0 - 0.3 + (X1 - X0 + 0.6) * k / 6, Y0 - 0.6, zc - 0.09), V(0.1, 0.02, 0.07), cream, 6, 3) if False else None
    # the cross sign, a lifebuoy and a flag pole with a flag
    hbox('crs', -0.12, Y0 - 0.1, zc + 0.05, 0.12, Y0 - 0.04, zc + 0.5, cream, bevel=0.01) if False else None
    hbox('cross1', -0.05, Y0 - 0.08, zc - 0.28, 0.05, Y0 - 0.02, zc - 0.05, p['red'])
    hbox('cross2', -0.12, Y0 - 0.08, zc - 0.2, 0.12, Y0 - 0.02, zc - 0.13, p['red'])
    lathe([(0.0, 0.0), (0.2, 0.0), (0.2, 0.06), (0.0, 0.06)], (X1 + 0.09, 0.45, ZD + 1.1), p['red'], axis='x', segs=14) if False else None
    tk.arc('buoy', (X1 + 0.1, 0.5, ZD + 0.6), 0.2, 0, 360, 0.055, p['red'], C(), plane='yz', steps=16, segs=8)
    for q in range(4):
        a = q * math.pi / 2 + 0.4
        tk.arc('bandb', (X1 + 0.1, 0.5 + 0.2 * math.cos(a), ZD + 0.6 + 0.2 * math.sin(a)), 0.01, 0, 360, 0.0, cream, C(), plane='yz', steps=2, segs=3) if False else None
    rod(V((0.75, 0.82, zc)), V((0.75, 0.82, zc + 1.05)), 0.02, p['iron'], 6)
    flag = bmesh.new()
    fq = ((0.75, 0.82, zc + 1.0), (0.75, 0.82, zc + 0.62), (0.75, 1.32, zc + 0.68), (0.75, 1.3, zc + 0.98))
    flag.faces.new([flag.verts.new(V(q)) for q in fq]); flag.faces.new([flag.verts.new(V(q)) for q in reversed(fq)])
    mesh('flag', flag, p['red'], 0)
    # stairs up the +x side: six steps, stringers, handrail
    for k in range(6):
        hbox('step', 1.2 + (5 - k) * 0.17, -0.45, 0.0 + k * 0.215 + 0.0, 1.2 + (6 - k) * 0.17 + 0.0, 0.45, 0.04 + k * 0.215 + 0.05, p['teak'], bevel=0.008) if False else None
    for k in range(6):
        z = 0.2 + k * 0.185
        hbox('step', 1.2 + (5 - k) * 0.28, -0.45, z, 1.2 + (6 - k) * 0.28, 0.45, z + 0.045, p['teak'], bevel=0.008)
    for sg in (1, -1):
        rod(V((2.88, sg * 0.46, 0.1)), V((1.2, sg * 0.46, ZD - 0.05)), 0.03, wood, 6)
        rod(V((2.75, sg * 0.46, 0.5)), V((1.25, sg * 0.46, ZD + 0.85)), 0.022, wood, 6)
        rod(V((2.75, sg * 0.46, 0.0)), V((2.75, sg * 0.46, 0.5)), 0.022, wood, 6)
        rod(V((1.25, sg * 0.46, ZD)), V((1.25, sg * 0.46, ZD + 0.85)), 0.022, wood, 6)
    # deck railing across the front and the back corner, a bench in front of the cabin
    for sx in (-1.2, 1.2):
        for sy in (-1.1, 1.1):
            rod(V((sx, sy, ZD)), V((sx, sy, ZD + 0.9)), 0.028, wood, 6)
    for z in (ZD + 0.9, ZD + 0.5):
        rod(V((-1.2, -1.1, z)), V((1.2, -1.1, z)), 0.022, wood, 6)
        rod(V((-1.2, 1.1, z)), V((1.2, 1.1, z)), 0.022, wood, 6)
        rod(V((-1.2, -1.1, z)), V((-1.2, 1.1, z)), 0.022, wood, 6)
    hbox('bseat', -0.7, -0.78, ZD + 0.4, 0.7, -0.45, ZD + 0.44, wood, bevel=0.01)
    for sx in (-0.6, 0.6):
        hbox('bleg', sx - 0.03, -0.75, ZD, sx + 0.03, -0.48, ZD + 0.4, wood)
    # surfboards stood against the back
    for k, c in enumerate((p['sky'], p['butter'], p['coral'])):
        blob(V(-0.65 + k * 0.2, 1.0, ZD + 0.9), V(0.075, 0.03, 0.85), c, 8, 5)
    K.mark('stand', (0, 0.3, ZD + 0.03)); K.mark('watch', (0, -0.8, ZD)); K.mark('front', (0, -1.6, 0))


def city_lifeguard_far(tk_):
    p = pal()
    for sx in (1, -1):
        for sy in (1, -1):
            cyl(sx * 1.0, sy * 0.9, -0.3, 1.3, 0.09, p['dark'], segs=4)
    hbox('f_deck', -1.2, -1.1, 1.22, 1.2, 1.1, 1.3, p['teak'])
    hbox('f_cab', -0.85, -0.2, 1.3, 0.85, 0.9, 2.75, p['pink'])
    extrude('f_roof', [(-0.8, 2.73), (0.35, 3.37), (1.3, 2.73)], 'x', -1.15, 1.15, p['mint'], 0)
    rod(V((0.75, 0.82, 2.75)), V((0.75, 0.82, 3.8)), 0.03, p['iron'], 4)
    hbox('f_st', 1.2, -0.45, 0.2, 2.8, 0.45, 1.3, p['teak'])


def city_bench_prom(tk_):
    p = pal()
    iron, teak = p['sage'], p['teak']
    # the cast ends: legs and arms drawn in the y-z plane at x = +-0.8 as swept tubes, with a rosette in each back
    for sx in (-0.78, 0.78):
        tube([V(sx, -0.26, 0.0), V(sx, -0.24, 0.12), V(sx, -0.25, 0.3), V(sx, -0.24, 0.44)], 0.024, iron, 8)
        tube([V(sx, 0.3, 0.0), V(sx, 0.27, 0.2), V(sx, 0.26, 0.44), V(sx, 0.3, 0.7), V(sx, 0.34, 0.92)], 0.024, iron, 8)
        tube([V(sx, -0.24, 0.44), V(sx, -0.1, 0.43), V(sx, 0.12, 0.42), V(sx, 0.26, 0.44)], 0.022, iron, 6)
        tube([V(sx, -0.24, 0.44), V(sx, -0.27, 0.58), V(sx, -0.22, 0.68), V(sx, -0.1, 0.66), V(sx, 0.15, 0.62), V(sx, 0.28, 0.62)], 0.02, iron, 6)
        tk.arc('scroll', (sx, -0.2, 0.74), 0.06, 100, 380, 0.014, iron, C(), plane='yz', steps=8, segs=4) if False else None
        lathe([(0.0, 0.0), (0.12, 0.0), (0.14, 0.015), (0.0, 0.025)], (sx - 0.0125, 0.29, 0.62), iron, axis='x', segs=14)
        for z in (0.0, 0.0):
            lathe([(0.0, 0.0), (0.05, 0.0), (0.06, 0.02), (0.0, 0.02)], (sx - 0.01, -0.26, 0.0), iron, axis='x', segs=8) if False else None
        blob(V(sx, -0.26, 0.015), V(0.05, 0.05, 0.02), iron, 8, 4)
        blob(V(sx, 0.3, 0.015), V(0.05, 0.05, 0.02), iron, 8, 4)
    for k in range(5):
        y = -0.24 + k * 0.1
        hbox('sl', -0.88, y, 0.43 - 0.0, 0.88, y + 0.085, 0.475, teak, bevel=0.01)
    for k in range(4):
        z = 0.54 + k * 0.1
        hbox('bk', -0.88, 0.285 + 0.02 * k, z, 0.88, 0.31 + 0.02 * k, z + 0.08, teak, bevel=0.006)
    rod(V((-0.78, -0.2, 0.3)), V((0.78, -0.2, 0.3)), 0.014, iron, 6)
    rod(V((-0.78, 0.26, 0.3)), V((0.78, 0.26, 0.3)), 0.014, iron, 6)
    for sx in (-0.84, 0.84):
        hbox('endcap', sx - 0.02, -0.12, 0.62, sx + 0.02, 0.0, 0.7, iron, bevel=0.01)
    K.mark('seat_0', (-0.45, 0.0, 0.475)); K.mark('seat_1', (0.0, 0.0, 0.475)); K.mark('seat_2', (0.45, 0.0, 0.475)); K.mark('front', (0, -0.6, 0))


def city_planter(tk_):
    p = pal()
    st, st2 = p['stone'], p['stone2']
    hbox('foot', -0.6, -0.27, 0.0, 0.6, 0.27, 0.07, st2, bevel=0.015)
    hbox('plinth', -0.58, -0.25, 0.07, 0.58, 0.25, 0.14, st, bevel=0.012)
    hbox('body', -0.55, -0.22, 0.14, 0.55, 0.22, 0.46, st, bevel=0.01)
    # recessed panels on the faces
    for k in range(3):
        x = -0.36 + k * 0.36
        hbox('pan', x - 0.13, -0.232, 0.2, x + 0.13, -0.215, 0.4, st2, bevel=0.01)
        hbox('pan', x - 0.13, 0.215, 0.2, x + 0.13, 0.232, 0.4, st2, bevel=0.01)
    for sx in (-1, 1):
        hbox('pan', sx * 0.55, -0.12, 0.2, sx * 0.55 + sx * 0.012, 0.12, 0.4, st2, bevel=0.01)
    hbox('cap', -0.6, -0.27, 0.46, 0.6, 0.27, 0.53, st, bevel=0.02)
    hbox('capin', -0.5, -0.17, 0.5, 0.5, 0.17, 0.54, p['soil'])
    # planting: a mound of leaves and many flowers on stalks
    for k in range(7):
        blob(V(-0.42 + k * 0.14, ((k % 2) - 0.5) * 0.1, 0.62), V(0.15, 0.15, 0.13), p['leaf'] if k % 2 else p['leaf2'], 8, 5)
    cols = [p['pink'], p['butter'], p['coral'], p['cream'], p['sky']]
    random.seed(7)
    for k in range(26):
        x = -0.46 + 0.92 * random.random()
        y = -0.12 + 0.24 * random.random()
        z = 0.7 + 0.2 * random.random()
        rod(V((x * 0.9, y * 0.9, 0.55)), V((x, y, z)), 0.007, p['leaf2'], 4)
        blob(V((x, y, z + 0.015)), V(0.045, 0.045, 0.035), cols[k % 5], 6, 4)
        blob(V((x, y, z + 0.035)), V(0.02, 0.02, 0.012), p['butter'], 4, 3)
    K.mark('front', (0, -0.5, 0))


def ring_panels(r, z0, z1, a0, a1, mat, n=12, name='panel'):
    """A curved panel of a cylinder (angles in degrees), both sides drawn."""
    bm = bmesh.new()
    for i in range(n):
        u0 = math.radians(a0 + (a1 - a0) * i / n); u1 = math.radians(a0 + (a1 - a0) * (i + 1) / n)
        q = [V(math.cos(u0) * r, math.sin(u0) * r, z0), V(math.cos(u1) * r, math.sin(u1) * r, z0), V(math.cos(u1) * r, math.sin(u1) * r, z1), V(math.cos(u0) * r, math.sin(u0) * r, z1)]
        bm.faces.new([bm.verts.new(v) for v in q]); bm.faces.new([bm.verts.new(v) for v in reversed(q)])
    return mesh(name, bm, mat, 0)


def crate(x, y, z, w, d, h, rot, wood, light, plate):
    """A slatted shipping crate with corner posts, rope handles and a painted stencil plate. (x, y, z) is the middle of its foot."""
    obs = []
    hx, hy = w / 2, d / 2
    obs.append(hbox('cb', -hx, -hy, 0.0, hx, hy, 0.04, wood))
    for k in range(4):
        z0 = 0.04 + k * (h - 0.04) / 4
        z1 = z0 + (h - 0.04) / 4 - 0.012
        obs.append(hbox('sl', -hx, -hy, z0, hx, -hy + 0.025, z1, light, bevel=0.004))
        obs.append(hbox('sl', -hx, hy - 0.025, z0, hx, hy, z1, light, bevel=0.004))
        obs.append(hbox('sl', -hx, -hy, z0, -hx + 0.025, hy, z1, light, bevel=0.004))
        obs.append(hbox('sl', hx - 0.025, -hy, z0, hx, hy, z1, light, bevel=0.004))
    for sx in (-1, 1):
        for sy in (-1, 1):
            obs.append(hbox('post', sx * hx - 0.03 if sx > 0 else -hx, sy * hy - 0.03 if sy > 0 else -hy, 0.0, hx if sx > 0 else -hx + 0.03, hy if sy > 0 else -hy + 0.03, h, wood, bevel=0.004))
    obs.append(hbox('top', -hx - 0.01, -hy - 0.01, h - 0.025, hx + 0.01, hy + 0.01, h, wood, bevel=0.004))
    obs.append(hbox('plate', -w * 0.2, -hy - 0.006, h * 0.3, w * 0.2, -hy, h * 0.7, plate))
    for o in obs:
        tk.rot(o, 0, 0, rot, pivot=(0, 0, 0))
        for v in o.data.vertices:
            v.co.x += x; v.co.y += y; v.co.z += z
    return obs


def city_crates(tk_):
    p = pal()
    wood, light = p['teak'], p['pale']
    plates = [p['coral'], p['sky'], p['butter'], p['mint'], p['pink'], p['navy']]
    layout = [(-0.4, 0.0, 0.0, 0.8, 0.55, 0.5, 2, 0), (0.45, 0.05, 0.0, 0.7, 0.55, 0.5, -3, 1), (0.0, 0.0, 0.5, 0.75, 0.52, 0.45, 4, 2), (-0.7, 0.55, 0.0, 0.5, 0.45, 0.4, 14, 3), (0.5, 0.0, 0.5, 0.55, 0.42, 0.38, -9, 4)]
    for (x, y, z, w, d, h, r, k) in layout:
        crate(x, y, z, w, d, h, r, wood, light, plates[k])
    # a coiled rope and a tied sack on top
    lathe([(0.12, 0.0), (0.26, 0.0), (0.27, 0.06), (0.26, 0.14), (0.12, 0.14)], (-0.55, -0.1, 0.5), p['rope'], segs=12) if False else None
    blob(V(0.1, -0.2, 0.98), V(0.2, 0.15, 0.13), p['canvas'], 10, 6)
    lathe([(0.0, 0.0), (0.2, 0.0), (0.26, 0.08), (0.2, 0.2), (0.07, 0.3), (0.0, 0.3)], (-0.62, 0.52, 0.4), p['canvas'], segs=10)
    lathe([(0.04, 0.0), (0.05, 0.0), (0.05, 0.04), (0.04, 0.04)], (-0.62, 0.52, 0.65), p['rope'], segs=8)
    K.mark('front', (0, -0.7, 0))


def city_bollard(tk_):
    p = pal()
    iron = p['iron']
    lathe([(0.0, 0.0), (0.2, 0.0), (0.2, 0.025), (0.0, 0.025)], (0, 0, 0), iron, segs=16)
    lathe([(0.0, 0.025), (0.17, 0.03), (0.15, 0.08), (0.12, 0.2), (0.115, 0.34), (0.13, 0.4), (0.14, 0.48), (0.15, 0.54), (0.13, 0.58), (0.06, 0.6), (0.0, 0.6)], (0, 0, 0), iron, segs=16)
    lathe([(0.115, 0.0), (0.135, 0.0), (0.135, 0.025), (0.115, 0.025)], (0, 0, 0.3), p['brass'], segs=16)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        lathe([(0.0, 0.0), (0.016, 0.0), (0.016, 0.012), (0.0, 0.012)], (math.cos(a) * 0.17, math.sin(a) * 0.17, 0.025), p['brass'], segs=6)
    # two turns of mooring rope round the neck
    for z in (0.06, 0.12):
        pass
    for k in range(2):
        tk.arc('turn', (0, 0, 0.24 + k * 0.07), 0.13, 0, 360, 0.02, p['rope'], C(), plane='xy', steps=14, segs=5)
    K.mark('front', (0, -0.4, 0))


def city_statue(tk_):
    p = pal()
    st, st2, bronze, dark = p['stone'], p['stone2'], p['mint'], p['sage']
    # stepped plinth with a moulded cap and a plaque on the front
    hbox('s1', -1.3, -1.3, 0.0, 1.3, 1.3, 0.22, st2, bevel=0.03)
    hbox('s2', -1.1, -1.1, 0.22, 1.1, 1.1, 0.44, st, bevel=0.03)
    hbox('dado', -0.8, -0.8, 0.44, 0.8, 0.8, 1.7, st, bevel=0.025)
    hbox('dadop', -0.7, -0.815, 0.65, 0.7, -0.8, 1.45, st2, bevel=0.01)
    hbox('plaque', -0.45, -0.83, 0.95, 0.45, -0.815, 1.2, p['butter'], bevel=0.008)
    hbox('cornice', -0.95, -0.95, 1.7, 0.95, 0.95, 1.82, st, bevel=0.03)
    hbox('cap', -0.88, -0.88, 1.82, 0.88, 0.88, 1.92, st2, bevel=0.025)
    z0 = 1.92
    # the figure: a robed lantern-bearer, 2.55 m, looking out to sea (-y)
    lathe([(0.0, 0.0), (0.46, 0.0), (0.44, 0.1), (0.36, 0.5), (0.27, 0.95), (0.23, 1.25), (0.22, 1.45), (0.0, 1.45)], (0, 0, z0), bronze, segs=24, resample=0, ) if False else None
    robe = K.sweep('robe', [V(0, 0, z0), V(0, 0, z0 + 0.5), V(0, 0.0, z0 + 1.0), V(0.0, 0.0, z0 + 1.45)], [0.44, 0.36, 0.26, 0.22], [0.4, 0.32, 0.22, 0.18], bronze, C(), n=24, resample=4, p=2.0)
    # pleats: push alternate columns of the robe's lower half in
    for v in robe.data.vertices:
        if v.co.z < z0 + 1.1:
            a = math.atan2(v.co.y, v.co.x)
            k = 1.0 - 0.06 * (0.5 + 0.5 * math.cos(a * 9))
            v.co.x *= k; v.co.y *= k
    blob(V(0, 0, z0 + 1.55), V(0.27, 0.19, 0.17), bronze, 14, 8)           # shoulders
    lathe([(0.0, 0.0), (0.075, 0.0), (0.07, 0.1), (0.0, 0.1)], (0, 0, z0 + 1.68), bronze, segs=10)     # neck
    blob(V(0, 0, z0 + 1.82), V(0.1, 0.11, 0.125), bronze, 14, 9)                       # head
    blob(V(0, 0.07, z0 + 1.93), V(0.11, 0.1, 0.07), dark, 10, 6)                     # hair
    blob(V(0, 0.13, z0 + 1.84), V(0.05, 0.05, 0.05), dark, 8, 5)                     # knot
    # cloak hanging from the shoulders at the back
    cl = K.sweep('cloak', [V(0, 0.1, z0 + 1.62), V(0, 0.2, z0 + 1.1), V(0, 0.26, z0 + 0.55), V(0, 0.3, z0 + 0.1)], [0.2, 0.26, 0.31, 0.34], [0.03, 0.04, 0.05, 0.05], dark, C(), n=14, resample=4, p=2.0)
    # right arm raised with a lantern, left arm bent holding a scroll
    tube([V(-0.25, 0, z0 + 1.55), V(-0.38, -0.08, z0 + 1.75), V(-0.38, -0.2, z0 + 2.05), V(-0.36, -0.24, z0 + 2.25)], 0.055, bronze, 8)
    blob(V(-0.36, -0.25, z0 + 2.3), V(0.055, 0.055, 0.055), bronze, 8, 5)
    rod(V((-0.36, -0.25, z0 + 2.32)), V((-0.36, -0.25, z0 + 2.45)), 0.012, p['brass'], 5)
    lathe([(0.0, 0.0), (0.06, 0.03), (0.075, 0.1), (0.06, 0.2), (0.0, 0.22)], (-0.36, -0.25, z0 + 2.42) if False else (-0.36, -0.25, z0 + 2.48), p['lamp'], segs=10)
    lathe([(0.0, 0.0), (0.09, 0.0), (0.0, 0.08)], (-0.36, -0.25, z0 + 2.7), p['brass'], segs=10) if False else None
    tube([V(0.25, 0, z0 + 1.55), V(0.34, -0.1, z0 + 1.35), V(0.2, -0.28, z0 + 1.3)], 0.052, bronze, 8)
    lathe([(0.0, 0.0), (0.045, 0.0), (0.045, 0.3), (0.0, 0.3)], (0.15, -0.3, z0 + 1.2) , p['cream'], axis='x', segs=8)
    # a rope coiled at the feet and a small anchor leaning on the plinth
    tk.arc('c1', (0.0, -0.1, z0 + 0.05), 0.5, 0, 360, 0.02, p['rope'], C(), plane='xy', steps=20, segs=5) if False else None
    for r_, z_ in ((0.3, 0.04), (0.27, 0.09)):
        tk.arc('coil', (0.45, -0.2, z0 + z_), r_ * 0.4, 0, 360, 0.022, p['rope'], C(), plane='xy', steps=12, segs=5)
    rod(V((-0.6, -0.4, z0 + 0.02)), V((-0.6, -0.4, z0 + 0.62)), 0.03, bronze, 6)
    tk.arc('fluke', (-0.6, -0.4, z0 + 0.22), 0.18, 180, 360, 0.028, bronze, C(), plane='xz', steps=8, segs=6)
    rod(V((-0.74, -0.4, z0 + 0.5)), V((-0.46, -0.4, z0 + 0.5)), 0.026, bronze, 6)
    K.mark('light', (-0.36, -0.25, z0 + 2.58)); K.mark('front', (0, -1.6, 0))


def city_statue_far(tk_):
    p = pal()
    hbox('f_pl1', -1.3, -1.3, 0.0, 1.3, 1.3, 0.44, p['stone2'])
    hbox('f_pl2', -0.88, -0.88, 0.44, 0.88, 0.88, 1.92, p['stone'])
    lathe([(0.0, 1.92), (0.45, 1.92), (0.25, 3.4), (0.0, 3.45)], (0, 0, 0), p['mint'], segs=6)
    hbox('f_arm', -0.42, -0.3, 3.7, -0.3, -0.2, 4.1, p['mint'])
    lathe([(0.0, 3.5), (0.2, 3.6), (0.0, 3.85)], (0, 0, 0), p['mint'], segs=6)


def city_crane(tk_):
    p = pal()
    paint, rail, stone = p['sage'], p['iron'], p['stone2']
    # stone footing (12-sided drum with a step) and the slewing ring
    lathe([(0.0, 0.0), (1.55, 0.0), (1.5, 0.12), (1.38, 0.2), (1.35, 1.0), (1.42, 1.08), (1.42, 1.2), (0.0, 1.2)], (0, 0, 0), stone, segs=16)
    lathe([(0.0, 1.2), (1.1, 1.2), (1.1, 1.3), (0.0, 1.3)], (0, 0, 0), rail, segs=16)
    for k in range(12):
        a = k * math.pi / 6
        lathe([(0.0, 0.0), (0.035, 0.0), (0.035, 0.03), (0.0, 0.03)], (math.cos(a) * 1.25, math.sin(a) * 1.25, 1.2), p['brass'], segs=6)
    # the post: tapering four-leg lattice up to the head at z = 7
    top = 7.0
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        rod(V((sx * 0.75, sy * 0.75, 1.3)), V((sx * 0.3, sy * 0.3, top)), 0.06, paint, 8)
    zs = [1.3 + (top - 1.3) * k / 6 for k in range(7)]
    rr = lambda z: 0.75 - 0.45 * (z - 1.3) / (top - 1.3)
    for a, b in zip(zs[:-1], zs[1:]):
        for k in range(4):
            c = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
            (x0, y0), (x1, y1) = c[k], c[(k + 1) % 4]
            rod(V((x0 * rr(a), y0 * rr(a), a)), V((x1 * rr(b), y1 * rr(b), b)), 0.02, rail, 5)
            rod(V((x1 * rr(a), y1 * rr(a), a)), V((x0 * rr(b), y0 * rr(b), b)), 0.02, rail, 5)
    for z in zs:
        r = rr(z)
        for k in range(4):
            c = [(1, 1), (-1, 1), (-1, -1), (1, -1)]
            (x0, y0), (x1, y1) = c[k], c[(k + 1) % 4]
            rod(V((x0 * r, y0 * r, z)), V((x1 * r, y1 * r, z)), 0.03, paint, 6)
    # the operator's hut on the post: wood, glazed front, pitched roof, wheel and a stove pipe
    hbox('hut', -0.7, -0.15, 2.6, 0.7, 1.35, 4.0, p['coral'], bevel=0.02)
    hbox('hutfloor', -0.8, -0.25, 2.5, 0.8, 1.45, 2.6, p['dark'], bevel=0.015)
    hbox('hutwin', -0.4, -0.17, 3.1, 0.4, -0.14, 3.7, p['glass'])
    hbox('hutwinf', -0.46, -0.19, 3.05, 0.46, -0.15, 3.75, p['cream'], bevel=0.01) if False else None
    for sx in (-1, 1):
        hbox('hutwf', sx * 0.43 - 0.03 if sx > 0 else -0.46, -0.19, 3.05, 0.46 if sx > 0 else sx * 0.43 + 0.03, -0.15, 3.75, p['cream'])
    hbox('hutwt', -0.46, -0.19, 3.7, 0.46, -0.15, 3.76, p['cream'])
    hbox('hutwb', -0.46, -0.19, 3.05, 0.46, -0.15, 3.1, p['cream'])
    extrude('hutroof', [(-0.3, 4.0), (0.6, 4.4), (1.5, 4.0), (1.5, 3.95), (0.6, 4.33), (-0.3, 3.95)], 'x', -0.85, 0.85, p['navy'], 40)
    rod(V((0.4, 1.0, 4.2)), V((0.4, 1.0, 4.9)), 0.05, p['iron'], 8)
    # the jib: two chords and lacing, from the head at z = 6.8 out to -y and up
    base = V(0, -0.1, 6.0); tip = V(0, -5.6, 8.9)
    d = (tip - base).normalized()
    for sx in (-0.22, 0.22):
        rod(base + V(sx, 0, 0), tip + V(sx * 0.4, 0, 0), 0.05, paint, 8)
    n = 12
    for k in range(n):
        t0, t1 = k / n, (k + 1) / n
        a = base + (tip - base) * t0; b = base + (tip - base) * t1
        w0, w1 = 0.22 * (1 - 0.6 * t0), 0.22 * (1 - 0.6 * t1)
        rod(a + V(-w0, 0, 0), b + V(w1, 0, 0), 0.016, rail, 5)
        rod(a + V(w0, 0, 0), b + V(-w1, 0, 0), 0.016, rail, 5)
        rod(a + V(-w0, 0, 0), a + V(w0, 0, 0), 0.02, paint, 5)
    # A-frame head and back tie to the counterweight box
    rod(V((-0.3, 0, top)), V((0, 0.0, 7.9)), 0.05, paint, 8)
    rod(V((0.3, 0, top)), V((0, 0.0, 7.9)), 0.05, paint, 8)
    rod(V((0, 0.0, 7.9)), tip + V(0, 0, 0.0), 0.022, rail, 6)
    rod(V((0, 0.0, 7.9)), V((0, 2.4, 4.5)), 0.024, rail, 6)
    hbox('cw', -0.6, 1.9, 2.4, 0.6, 2.9, 3.7, p['stone2'], bevel=0.04)
    hbox('cwb', -0.52, 1.95, 2.55, 0.52, 2.85, 3.0, p['iron'], bevel=0.02) if False else None
    rod(V((0, 1.4, 3.0)), V((0, 1.9, 3.0)), 0.07, paint, 8)
    # tip: sheave, the rope down to a block and hook, with a chain sling of crates... (the hook only)
    lathe([(0.0, -0.1), (0.2, -0.1), (0.22, -0.05), (0.16, 0.0), (0.16, 0.0), (0.22, 0.05), (0.2, 0.1), (0.0, 0.1)], (tip.x, tip.y, tip.z + 0.0), p['iron'], axis='x', segs=14)
    hbox('cheek', tip.x - 0.12, tip.y - 0.18, tip.z - 0.22, tip.x - 0.1, tip.y + 0.18, tip.z + 0.22, paint, bevel=0.008) if False else None
    zb = 4.2
    rod(V((0.03, tip.y - 0.2, tip.z)), V((0.03, tip.y - 0.2, zb + 0.32)), 0.014, p['rope'], 5)
    rod(V((-0.03, tip.y - 0.2, tip.z)), V((-0.03, tip.y - 0.2, zb + 0.32)), 0.014, p['rope'], 5)
    hbox('block', -0.13, tip.y - 0.3, zb + 0.18, 0.13, tip.y - 0.1, zb + 0.34, p['red'], bevel=0.02)
    lathe([(0.0, 0), (0.06, 0.0), (0.05, 0.02), (0.0, 0.02)], (0.0, tip.y - 0.2, zb + 0.18), p['iron'], segs=8)
    tk.arc('hook', (0.0, tip.y - 0.2, zb + 0.02), 0.12, -140, 180, 0.026, p['iron'], C(), plane='yz', steps=10, segs=6)
    rod(V((0, tip.y - 0.2, zb + 0.18)), V((0, tip.y - 0.2, zb + 0.14)), 0.028, p['iron'], 6)
    # winch drum, handle wheel on the post, and a ladder up the post
    cyl(0, 0.9, 1.45, 1.46, 0.0001, p['iron']) if False else None
    for k in range(10):
        z = 1.5 + k * 0.5
        rod(V((-0.17, rr(z) + 0.0 + 0.02 if False else -rr(z) - 0.03, z)), V((0.17, -rr(z) - 0.03, z)), 0.012, rail, 4)
    for sx in (-0.17, 0.17):
        rod(V((sx, -0.75 - 0.03, 1.35)), V((sx, -rr(6.5) - 0.03, 6.5)), 0.014, rail, 4)
    lathe([(0.0, 0.0), (0.06, 0.0), (0.06, 0.4), (0.0, 0.4)], (0.5, 1.5, 2.6), p['iron'], axis='y', segs=10) if False else None
    K.mark('hook', (0.0, tip.y - 0.2, zb)); K.mark('front', (0, -3.0, 0)); K.mark('operator', (0, 0.6, 2.62))


def city_crane_far(tk_):
    p = pal()
    lathe([(0.0, 0.0), (1.55, 0.0), (1.4, 1.2), (0.0, 1.2)], (0, 0, 0), p['stone2'], segs=6)
    lathe([(0.75, 1.3), (0.3, 7.0)], (0, 0, 0), p['sage'], segs=4)
    hbox('f_hut', -0.7, -0.15, 2.6, 0.7, 1.35, 4.0, p['coral'])
    hbox('f_cw', -0.6, 1.9, 2.4, 0.6, 2.9, 3.7, p['stone2'])
    rod(V((0, -0.1, 6.0)), V((0, -5.6, 8.9)), 0.12, p['sage'], 4)
    rod(V((0, -5.8, 8.9)), V((0, -5.8, 4.4)), 0.03, p['rope'], 3)
    rod(V((0, 0, 7.9)), V((0, 2.4, 4.5)), 0.04, p['iron'], 3)


def city_footbridge_span(tk_):
    p = pal()
    white, wood = p['white'], p['pale']
    L, W = 6.0, 1.9
    zd = 0.42         # deck top
    # deck: planks across, on two deep side beams with a camber-less underside, cross joists
    for k in range(40):
        x = -L / 2 + 0.075 + k * 0.15
        hbox('pl', x - 0.068, -W / 2 + 0.1, zd - 0.05, x + 0.068, W / 2 - 0.1, zd, wood, bevel=0.006)
    for sy in (1, -1):
        hbox('beam', -L / 2, min(sy * (W / 2 - 0.02), sy * (W / 2 - 0.16)), 0.0, L / 2, max(sy * (W / 2 - 0.02), sy * (W / 2 - 0.16)), zd, white, bevel=0.02)
        hbox('beamb', -L / 2, min(sy * (W / 2 - 0.0), sy * (W / 2 - 0.19)), 0.0, L / 2, max(sy * (W / 2), sy * (W / 2 - 0.19)), 0.07, white, bevel=0.015)
    for k in range(7):
        x = -L / 2 + 0.3 + k * 0.9
        hbox('joist', x - 0.05, -W / 2 + 0.15, 0.1, x + 0.05, W / 2 - 0.15, zd - 0.05, p['stone2'])
    # railing: posts, rails, a diamond lattice, and a handrail of wood on each side
    zr = zd + 1.0
    for sy in (1, -1):
        y = sy * (W / 2 - 0.08)
        for x in (-L / 2 + 0.06, -L / 2 + 1.5, 0.0, L / 2 - 1.5, L / 2 - 0.06):
            lathe([(0.0, 0.0), (0.045, 0.0), (0.04, 0.05), (0.035, 1.0), (0.05, 1.03), (0.04, 1.07), (0.0, 1.1)], (x, y, zd), white, segs=8)
            blob(V((x, y, zd + 1.12)), V(0.045, 0.045, 0.045), p['brass'], 6, 4)
        hbox('hand', -L / 2, y - 0.045, zr, L / 2, y + 0.045, zr + 0.06, wood, bevel=0.015)
        rod(V((-L / 2, y, zd + 0.12)), V((L / 2, y, zd + 0.12)), 0.02, white, 6)
        rod(V((-L / 2, y, zd + 0.88)), V((L / 2, y, zd + 0.88)), 0.016, white, 6)
        # diamond lattice
        for seg in range(int(L / 0.5)):
            x0 = -L / 2 + seg * 0.5
            rod(V((x0, y, zd + 0.14)), V((x0 + 0.25, y, zd + 0.86)), 0.01, white, 4)
            rod(V((x0 + 0.25, y, zd + 0.14)), V((x0, y, zd + 0.86)), 0.01, white, 4) if False else None
            rod(V((x0 + 0.25, y, zd + 0.86)), V((x0 + 0.5, y, zd + 0.14)), 0.01, white, 4)
    K.mark('front', (0, -1.2, 0)); K.mark('end_a', (-L / 2, 0, zd)); K.mark('end_b', (L / 2, 0, zd))


# the humpback bridge: fifteen metres over an eight metre canal, smooth enough to ride over, flush with the ground at
# both ends. The game walks and measures by the same curve (TownPlan.ArchHeight).
ARCH_HALF, ARCH_RISE = 7.6, 1.72


def arch_deck(x):
    """Height of the roadway at x metres from the middle: rounded at the foot and the crest, 15.5 degrees between."""
    s, d = ARCH_RISE / 6.2, ARCH_HALF - abs(x)
    if d <= 0:
        return 0.0
    if d < 1.2:
        return s * d * d / 2.4
    if d < 6.0:
        return s * (d - 0.6)
    e = d - 6.0
    return s * (5.4 + e - e * e / 3.2)


def arch_under(x):
    """The underside: a full, nearly square-shouldered arch, so a boat's roof clears it at the edges too."""
    q = min(1.0, abs(x) / 4.0)
    return -1.15 + 2.65 * max(0.0, 1 - q ** 2.6) ** (1 / 2.6)


def city_bridge_arch(tk_):
    K.keep_origin()
    p = pal()
    st, st2, iron = p['stone'], p['stone2'], p['iron']
    brick = M('stone_city_brick', '#A8593F', rough=0.9, scale=6)
    sett = M('stone_city_setts', '#9C948F', rough=0.9, scale=5)
    X0, WI, WO = ARCH_HALF, 1.48, 1.72      # half length; the roadway's half width; to the outside of the walls
    under = [4.0 * math.sin(math.radians(a)) for a in range(-90, 91, 6)]
    cuts = sorted(set([round(-X0 + X0 * 2 * i / 44, 4) for i in range(45)] + [round(x, 4) for x in under]))
    # the walls, the filling and the underside: upright slices across the whole width
    for xa, xb in zip(cuts[:-1], cuts[1:]):
        inside = abs((xa + xb) / 2) < 4.0
        ua, ub = (arch_under(xa), arch_under(xb)) if inside else (-0.35, -0.35)
        ha, hb = arch_deck(xa) - 0.02, arch_deck(xb) - 0.02
        if min(ha - ua, hb - ub) < 0.02:
            continue
        extrude('body', [(xa, ua), (xb, ub), (xb, hb), (xa, ha)], 'y', -WO + 0.04, WO - 0.04, brick, 60)
    # the roadway: one smooth skin, with a gutter course of smooth stone along each side
    bm = bmesh.new()
    n = 60
    rows = []
    for i in range(n + 1):
        x = -X0 + 2 * X0 * i / n
        z = arch_deck(x) + 0.012
        rows.append([bm.verts.new((x, y, z + 0.025 * (1 - (y / 1.2) ** 2) * min(1.0, (X0 - abs(x)) / 1.5))) for y in (-1.2, -0.6, 0.0, 0.6, 1.2)])
    for r0, r1 in zip(rows[:-1], rows[1:]):
        for k in range(4):
            bm.faces.new((r0[k], r1[k], r1[k + 1], r0[k + 1]))
    mesh('road', bm, sett, 80)
    bm = bmesh.new()
    for sy in (1, -1):
        rows = []
        for i in range(n + 1):
            x = -X0 + 2 * X0 * i / n
            z = arch_deck(x) + 0.012
            rows.append([bm.verts.new((x, sy * y, z)) for y in (1.2, WI)])
        for r0, r1 in zip(rows[:-1], rows[1:]):
            bm.faces.new((r0[0], r1[0], r1[1], r0[1]) if sy < 0 else (r0[0], r0[1], r1[1], r1[0]))
    mesh('gutter', bm, st2, 80)
    # a stone kerb each side that carries the railing, in lengths with fine joints
    m = 20
    for sy in (1, -1):
        for i in range(m):
            xa, xb = -X0 + 2 * X0 * i / m + 0.004, -X0 + 2 * X0 * (i + 1) / m - 0.004
            za, zb = arch_deck(xa), arch_deck(xb)
            lo = -0.06
            extrude('kerb', [(xa, za + lo), (xb, zb + lo), (xb, zb + 0.17), (xa, za + 0.17)], 'y', min(sy * WI, sy * (WO + 0.02)), max(sy * WI, sy * (WO + 0.02)), st, 40)
        # a string course under it, standing proud of the brick
        for i in range(m):
            xa, xb = -X0 + 2 * X0 * i / m, -X0 + 2 * X0 * (i + 1) / m
            za, zb = arch_deck(xa), arch_deck(xb)
            if min(za, zb) < 0.28:
                continue
            extrude('string', [(xa, za - 0.15), (xb, zb - 0.15), (xb, zb - 0.06), (xa, za - 0.06)], 'y', min(sy * (WO - 0.05), sy * (WO + 0.05)), max(sy * (WO - 0.05), sy * (WO + 0.05)), st2, 40)
    # the ring of cut stones round the arch, on both faces, with a taller keystone
    q = [(x, arch_under(x)) for x in [4.0 * math.sin(math.radians(a)) for a in range(-90, 91, 2)]]
    run = [0.0]
    for (xa, za), (xb, zb) in zip(q[:-1], q[1:]):
        run.append(run[-1] + math.hypot(xb - xa, zb - za))

    def along(s):
        for k in range(len(run) - 1):
            if s <= run[k + 1] or k == len(run) - 2:
                f = (s - run[k]) / max(1e-6, run[k + 1] - run[k])
                (xa, za), (xb, zb) = q[k], q[k + 1]
                dx, dz = xb - xa, zb - za
                l = math.hypot(dx, dz)
                return xa + dx * f, za + dz * f, -dz / l, dx / l
    count = 27
    for sy in (1, -1):
        for k in range(count):
            s0, s1 = run[-1] * k / count + 0.006, run[-1] * (k + 1) / count - 0.006
            key = k == count // 2
            deep = 0.36 if key else 0.27 if k % 2 else 0.23
            xa, za, nxa, nza = along(s0)
            xb, zb, nxb, nzb = along(s1)
            if max(za, zb) < -1.02:
                continue
            o = WO + (0.06 if key else 0.03)
            poly = [(xa, za), (xb, zb), (xb + nxb * deep, zb + nzb * deep), (xa + nxa * deep, za + nza * deep)]
            extrude('ring', poly, 'y', min(sy * (WO - 0.06), sy * o), max(sy * (WO - 0.06), sy * o), st if k % 2 or key else st2, 20)
    # iron railings following the rise: standards with balls, two rails, bars with a ring in every other space
    yr = (WI + WO) / 2 + 0.01
    for sy in (1, -1):
        y = sy * yr
        pts = [-X0 + 0.3 + (2 * X0 - 0.6) * i / 48 for i in range(49)]
        tube([V((x, y, arch_deck(x) + 1.12)) for x in pts], 0.026, iron, 8)
        tube([V((x, y, arch_deck(x) + 0.96)) for x in pts], 0.012, iron, 6)
        tube([V((x, y, arch_deck(x) + 0.28)) for x in pts], 0.014, iron, 6)
        for i in range(11):
            x = -X0 + 0.3 + (2 * X0 - 0.6) * i / 10
            if i in (0, 5, 10):
                continue
            lathe([(0.0, 0.0), (0.045, 0.0), (0.045, 0.03), (0.026, 0.07), (0.022, 0.5), (0.032, 0.53), (0.022, 0.56), (0.022, 0.93), (0.036, 0.97), (0.0, 1.0)], (x, y, arch_deck(x) + 0.17), iron, segs=10)
            blob(V((x, y, arch_deck(x) + 1.2)), V(0.042, 0.042, 0.042), p['brass'], 10, 7)
        bars = 112
        for i in range(bars):
            x = -X0 + 0.42 + (2 * X0 - 0.84) * i / (bars - 1)
            rod(V((x, y, arch_deck(x) + 0.17)), V((x, y, arch_deck(x) + 0.96)), 0.0075, iron, 6)
            if i % 2 == 0 and i < bars - 1:
                xm = x + (2 * X0 - 0.84) / (bars - 1) / 2
                ring = [V((xm + 0.05 * math.cos(math.radians(a)), y, arch_deck(xm) + 1.035 + 0.05 * math.sin(math.radians(a)))) for a in range(0, 361, 45)]
                tube(ring, 0.006, iron, 5)
    # stone posts at the four feet
    for sx in (-1, 1):
        for sy in (1, -1):
            x, y = sx * (X0 - 0.12), sy * yr
            hbox('post', x - 0.2, y - 0.2, -0.05, x + 0.2, y + 0.2, 0.92, st, bevel=0.018)
            hbox('plinth', x - 0.24, y - 0.24, -0.05, x + 0.24, y + 0.24, 0.2, st2, bevel=0.015)
            hbox('cap', x - 0.25, y - 0.25, 0.92, x + 0.25, y + 0.25, 1.0, st2, bevel=0.018)
            lathe([(0.0, 0.0), (0.12, 0.0), (0.1, 0.03), (0.06, 0.05), (0.07, 0.08), (0.15, 0.15), (0.17, 0.24), (0.14, 0.33), (0.07, 0.39), (0.03, 0.42), (0.0, 0.43)], (x, y, 1.0), st, segs=20)
    # a lantern on a post at the crest, both sides
    for sy in (1, -1):
        y = sy * yr
        z = arch_deck(0) + 0.17
        lathe([(0.0, 0.0), (0.1, 0.0), (0.1, 0.06), (0.06, 0.12), (0.045, 0.3), (0.055, 0.34), (0.035, 0.4), (0.03, 2.1), (0.05, 2.14), (0.03, 2.2), (0.06, 2.3), (0.0, 2.32)], (0.0, y, z), iron, segs=14)
        lathe([(0.0, 0.0), (0.075, 0.0), (0.12, 0.3), (0.0, 0.3)], (0.0, y, z + 2.32), p['lamp'], segs=6)
        for k in range(6):
            a = math.radians(60 * k)
            rod(V((0.077 * math.cos(a), y + 0.077 * math.sin(a), z + 2.32)), V((0.123 * math.cos(a), y + 0.123 * math.sin(a), z + 2.62)), 0.007, iron, 5)
        lathe([(0.0, 0.0), (0.15, 0.0), (0.13, 0.03), (0.06, 0.12), (0.03, 0.15), (0.035, 0.18), (0.0, 0.22)], (0.0, y, z + 2.62), iron, segs=12)
    K.mark('crest', (0, 0, ARCH_RISE)); K.mark('front', (0, -2.4, 0)); K.mark('end_a', (-X0, 0, 0)); K.mark('end_b', (X0, 0, 0))


def city_bridge_arch_far(tk_):
    K.keep_origin()
    p = pal()
    brick = M('stone_city_brick', '#A8593F', rough=0.9, scale=6)
    sett = M('stone_city_setts', '#9C948F', rough=0.9, scale=5)
    xs = [-7.6, -6.4, -5.2, -4.0, -3.8, -3.2, -2.2, -1.1, 0.0, 1.1, 2.2, 3.2, 3.8, 4.0, 5.2, 6.4, 7.6]
    for xa, xb in zip(xs[:-1], xs[1:]):
        inside = abs((xa + xb) / 2) < 4.0
        ua, ub = (arch_under(xa), arch_under(xb)) if inside else (-0.35, -0.35)
        ha, hb = arch_deck(xa), arch_deck(xb)
        extrude('body', [(xa, ua), (xb, ub), (xb, hb), (xa, ha)], 'y', -1.68, 1.68, brick, 30)
        extrude('road', [(xa, ha), (xb, hb), (xb, hb + 0.03), (xa, ha + 0.03)], 'y', -1.48, 1.48, sett, 30)
        for sy in (1, -1):
            extrude('kerb', [(xa, ha - 0.06), (xb, hb - 0.06), (xb, hb + 0.17), (xa, ha + 0.17)], 'y', min(sy * 1.48, sy * 1.74), max(sy * 1.48, sy * 1.74), p['stone'], 30)
            extrude('rail', [(xa, ha + 1.09), (xb, hb + 1.09), (xb, hb + 1.15), (xa, ha + 1.15)], 'y', sy * 1.61 - 0.025, sy * 1.61 + 0.025, p['iron'], 0)
            hbox('bar', xa - 0.02, sy * 1.61 - 0.02, ha + 0.1, xa + 0.02, sy * 1.61 + 0.02, ha + 1.1, p['iron'])


def city_ferris(tk_):
    p = pal()
    paint, iron, stone = p['white'], p['iron'], p['stone2']
    za = FERRIS_ZA
    # two A-frames either side of the wheel (the wheel's plane is x-z, they stand at y = +-1.7), legs splayed 6.4 m
    for sy in (1, -1):
        y = sy * 1.7
        for sx in (1, -1):
            rod(V((sx * 6.4, y + sy * 0.35, 0.3)), V((sx * 0.35, y, za - 0.3)), 0.2, p['sage'], 10)
            rod(V((sx * 6.4, y - sy * 0.35, 0.3)), V((sx * 0.35, y, za - 0.3)), 0.2, p['sage'], 10) if False else None
            hbox('foot', sx * 6.4 - 0.6, y - 0.6 + 0.0, 0.0, sx * 6.4 + 0.6, y + 0.6, 0.3, stone, bevel=0.04)
            lathe([(0.0, 0.0), (0.26, 0.0), (0.2, 0.2), (0.0, 0.2)], (sx * 6.4, y, 0.3), p['iron'], segs=10)
        # cross-bracing: three levels of X lacing and ties between the legs
        for t in (0.25, 0.5, 0.75):
            xa = 6.4 * (1 - t) + 0.35 * t
            za_ = 0.3 + (za - 0.6) * t
            rod(V((-xa, y, za_)), V((xa, y, za_)), 0.07, p['sage'], 6)
        for t0, t1 in ((0.0, 0.25), (0.25, 0.5), (0.5, 0.75), (0.75, 1.0)):
            x0 = 6.4 * (1 - t0) + 0.35 * t0; z0 = 0.3 + (za - 0.6) * t0
            x1 = 6.4 * (1 - t1) + 0.35 * t1; z1 = 0.3 + (za - 0.6) * t1
            rod(V((-x0, y, z0)), V((x1, y, z1)), 0.04, iron, 5)
            rod(V((x0, y, z0)), V((-x1, y, z1)), 0.04, iron, 5)
        # bearing block at the top
        hbox('bearing', -0.6, y - 0.4, za - 0.55, 0.6, y + 0.4, za + 0.45, p['iron'], bevel=0.05)
        lathe([(0.0, -0.45), (0.38, -0.45), (0.38, 0.45), (0.0, 0.45)], (0, y, za), p['brass'], axis='y', segs=14) if False else None
    # ties between the two frames and the axle housing
    for t in (0.35, 0.65):
        xa = 6.4 * (1 - t) + 0.35 * t; z = 0.3 + (za - 0.6) * t
        for sx in (1, -1):
            rod(V((sx * xa, -1.7, z)), V((sx * xa, 1.7, z)), 0.06, p['sage'], 6)
    rod(V((0, -1.8, za)), V((0, 1.8, za)), 0.09, p['iron'], 8)
    # the boarding platform on the -y side, level with the lowest cabin, with steps, rails, a ticket booth and a sign
    hbox('plat', -3.2, -6.2, 0.0, 3.2, -2.6, 0.7, p['stone'], bevel=0.04)
    hbox('platt', -3.25, -6.25, 0.7, 3.25, -2.55, 0.78, p['teak'], bevel=0.02)
    for k in range(5):
        hbox('stp', -1.2, -6.2 - (k + 1) * 0.32, 0.0, 1.2, -6.2 - k * 0.32, 0.7 - k * 0.14, p['stone'], bevel=0.01)
    for sx in (-3.2, 3.2):
        for y in (-6.2, -2.6):
            rod(V((sx, y, 0.78)), V((sx, y, 1.6)), 0.04, paint, 6)
    for z in (1.6, 1.15):
        rod(V((-3.2, -6.2, z)), V((3.2, -6.2, z)), 0.03, paint, 6) if False else None
        rod(V((-3.2, -2.6, z)), V((-3.2, -6.2, z)), 0.03, paint, 6)
        rod(V((3.2, -2.6, z)), V((3.2, -6.2, z)), 0.03, paint, 6)
    for sx in (-1, 1):
        rod(V((sx * 1.3, -6.2, 0.78)), V((sx * 1.3, -6.2, 1.6)), 0.04, paint, 6) if False else None
        rod(V((sx * 1.3, -6.3, 0.7)), V((sx * 1.3, -7.7, 0.0)), 0.04, paint, 6) if False else None
    hbox('booth', 1.6, -5.9, 0.78, 3.0, -4.5, 3.0, p['pink'], bevel=0.03)
    hbox('boothw', 1.62, -5.92, 1.7, 2.98, -5.88, 2.5, p['glass'])
    hbox('boothc', 1.5, -6.2, 1.55, 3.1, -5.88, 1.65, p['pale'], bevel=0.01)
    extrude('boothr', [(-5.9 - 0.4, 3.0), (-5.2, 3.5), (-4.5 + 0.3, 3.0)], 'x', 1.4, 3.2, p['coral'], 40)
    hbox('sign', -2.2, -4.4, 3.0, 2.2, -4.3, 4.2, p['navy'], bevel=0.02) if False else None
    hbox('signb', -2.6, -4.4, 3.8, 2.6, -4.34, 4.9, p['navy'], bevel=0.03)
    hbox('signc', -2.4, -4.395, 3.95, 2.4, -4.385, 4.75, p['butter'])
    rod(V((-2.0, -4.37, 0.78)), V((-2.0, -4.37, 3.8)), 0.05, paint, 6)
    rod(V((2.0, -4.37, 0.78)), V((2.0, -4.37, 3.8)), 0.05, paint, 6)
    # lamps round the stand and a flag on top of each bearing
    for sx in (-3.0, 3.0):
        lathe([(0.0, 0.0), (0.05, 0.0), (0.04, 2.2), (0.0, 2.2)], (sx, -6.2, 0.78), p['iron'], segs=6)
        blob(V((sx, -6.2, 3.1)), V(0.16, 0.16, 0.16), p['lamp'], 8, 5)
    K.mark('axle', (0, 0, za)); K.mark('board', (0, -4.0, 0.78)); K.mark('front', (0, -8.0, 0))


def city_ferris_far(tk_):
    p = pal()
    za = FERRIS_ZA
    for sy in (1, -1):
        for sx in (1, -1):
            rod(V((sx * 6.4, sy * 1.7, 0.3)), V((sx * 0.35, sy * 1.7, za - 0.3)), 0.25, p['sage'], 3)
    rod(V((0, -1.8, za)), V((0, 1.8, za)), 0.2, p['iron'], 3)
    hbox('f_plat', -3.2, -6.2, 0.0, 3.2, -2.6, 0.78, p['stone'])
    hbox('f_booth', 1.6, -5.9, 0.78, 3.0, -4.5, 3.0, p['pink'])


def city_ferris_wheel(tk_):
    K.keep_origin()
    p = pal()
    R, n = FERRIS_R, FERRIS_N
    white, sage = p['white'], p['sage']
    yw = 0.7                      # the two rims at y = +-yw
    # hub: a drum with flanges and a cap, along y
    lathe([(0.0, -1.0), (0.3, -1.0), (0.36, -0.9), (0.5, -0.7), (0.5, 0.7), (0.36, 0.9), (0.3, 1.0), (0.0, 1.0)], (0, 0, 0), p['iron'], axis='y', segs=18)
    for sy in (1, -1):
        lathe([(0.0, 0.0), (0.9, 0.0), (0.9, 0.06), (0.0, 0.06)], (0, sy * yw - 0.03 if sy > 0 else sy * yw - 0.03, 0), sage, axis='y', segs=20)
    # rims: two circles of tube with eight-sided section
    for sy in (1, -1):
        pts = [V(math.cos(2 * math.pi * i / 72) * R, sy * yw, math.sin(2 * math.pi * i / 72) * R) for i in range(72)]
        tk.tube_path('rim', pts, 0.15, white, C(), segs=6, closed=True)
        pts2 = [V(math.cos(2 * math.pi * i / 72) * (R - 0.65), sy * yw, math.sin(2 * math.pi * i / 72) * (R - 0.65)) for i in range(72)]
        tk.tube_path('rim2', pts2, 0.07, sage, C(), segs=5, closed=True)
        # spokes: rods hub to rim, and tension wires crossing in pairs
        for k in range(n):
            a = 2 * math.pi * k / n
            ca, sa = math.cos(a), math.sin(a)
            rod(V((ca * 0.9, sy * yw, sa * 0.9)), V((ca * (R - 0.1), sy * yw, sa * (R - 0.1))), 0.05, white, 6)
            b = a + math.pi / n * 2.0
            rod(V((math.cos(b) * 0.9, sy * (yw - 0.1), math.sin(b) * 0.9)), V((ca * (R - 0.65), sy * yw, sa * (R - 0.65))), 0.014, p['steel'], 4)
        for k in range(n):
            a = 2 * math.pi * k / n + math.pi / n
            c1 = 2 * math.pi * k / n
            c2 = 2 * math.pi * (k + 1) / n
            rod(V((math.cos(c1) * (R - 0.65), sy * yw, math.sin(c1) * (R - 0.65))), V((math.cos(c2) * (R - 0.65), sy * yw, math.sin(c2) * (R - 0.65))), 0.03, sage, 4) if False else None
    # lights on the outer rim, many small bulbs
    for sy in (1, -1):
        for i in range(48):
            a = 2 * math.pi * (i + 0.5) / 48
            blob(V((math.cos(a) * (R + 0.18), sy * yw, math.sin(a) * (R + 0.18))), V(0.075, 0.075, 0.075), p['lamp'], 5, 3)
    # cross struts and the cabin pins: at each of the n stations a bar between the rims and an axle pin out to each side
    for k in range(n):
        a = 2 * math.pi * k / n
        ca, sa = math.cos(a), math.sin(a)
        rod(V((ca * R, -yw, sa * R)), V((ca * R, yw, sa * R)), 0.07, p['sage'], 6)
        rod(V((ca * (R - 0.65), -yw, sa * (R - 0.65))), V((ca * (R - 0.65), yw, sa * (R - 0.65))), 0.035, white, 4)
        # a pivot housing where each cabin hangs (between the rims)
        lathe([(0.0, -0.3), (0.13, -0.3), (0.13, 0.3), (0.0, 0.3)], (ca * R, 0, sa * R), p['brass'], axis='y', segs=8)
        K.mark('cabin_%02d' % k, (ca * R, 0, sa * R))
    # lattice between the two rims: X bracing in each bay
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        for ra in (R,):
            rod(V((math.cos(a0) * R, -yw, math.sin(a0) * R)), V((math.cos(a1) * R, yw, math.sin(a1) * R)), 0.018, sage, 4)
            rod(V((math.cos(a0) * R, yw, math.sin(a0) * R)), V((math.cos(a1) * R, -yw, math.sin(a1) * R)), 0.018, sage, 4)
    K.mark('axle', (0, 0, 0))


def city_ferris_wheel_far(tk_):
    K.keep_origin()
    p = pal()
    R = FERRIS_R
    for sy in (1, -1):
        pts = [V(math.cos(2 * math.pi * i / 8) * R, sy * 0.7, math.sin(2 * math.pi * i / 8) * R) for i in range(8)]
        tk.tube_path('rim', pts, 0.2, p['white'], C(), segs=3, closed=True)
    for k in range(2):
        a = math.pi * k / 4 + math.pi / 8
        rod(V((math.cos(a) * R, 0, math.sin(a) * R)), V((-math.cos(a) * R, 0, -math.sin(a) * R)), 0.1, p['white'], 3)
    lathe([(0.0, -1.0), (0.5, -1.0), (0.5, 1.0), (0.0, 1.0)], (0, 0, 0), p['iron'], axis='y', segs=4)


def city_ferris_cabin(tk_):
    K.keep_origin()
    p = pal()
    # origin at the pivot (the hanger's top); the gondola hangs below it, round, 2.2 m wide, with a striped roof
    zf = -2.55          # floor
    lathe([(0.0, zf - 0.12), (1.0, zf - 0.12), (1.1, zf - 0.04), (1.1, zf), (0.0, zf)], (0, 0, 0), p['sage'], segs=20)
    lathe([(0.0, zf), (1.05, zf), (1.05, zf + 0.04), (0.0, zf + 0.04)], (0, 0, 0), p['teak'], segs=20)
    # lower skirt: a solid panel with an opening for the door facing -y (angles 245..295 degrees left out)
    ring_panels(1.07, zf + 0.04, zf + 0.85, 300, 600 - 0.0 - 60, p['coral'], n=16, name='skirt')
    ring_panels(1.06, zf + 0.85, zf + 1.7, 300, 600 - 60, p['glass'], n=16, name='glass')
    tk.arc('beltr', (0, 0, zf + 0.86), 1.08, 300 - 360 if False else 0, 360, 0.04, p['cream'], C(), plane='xy', steps=30, segs=5) if False else None
    for k in range(13):
        a = math.radians(300 + 240 * k / 12)
        rod(V((math.cos(a) * 1.08, math.sin(a) * 1.08, zf + 0.04)), V((math.cos(a) * 1.08, math.sin(a) * 1.08, zf + 1.78)), 0.03, p['cream'], 6)
    tk.tube_path('belt', [V(math.cos(math.radians(300 + 240 * k / 24)) * 1.09, math.sin(math.radians(300 + 240 * k / 24)) * 1.09, zf + 0.86) for k in range(25)], 0.035, p['cream'], C(), segs=5)
    tk.tube_path('eaves', [V(math.cos(math.radians(300 + 240 * k / 24)) * 1.09, math.sin(math.radians(300 + 240 * k / 24)) * 1.09, zf + 1.78) for k in range(25)], 0.04, p['cream'], C(), segs=5)
    # the door posts and a safety bar across the doorway
    for a in (300, 240):
        r = math.radians(a)
        rod(V((math.cos(r) * 1.08, math.sin(r) * 1.08, zf + 0.04)), V((math.cos(r) * 1.08, math.sin(r) * 1.08, zf + 1.8)), 0.04, p['cream'], 6)
    pa, pb = V((math.cos(math.radians(300)) * 1.08, math.sin(math.radians(300)) * 1.08, zf + 0.9)), V((math.cos(math.radians(240)) * 1.08, math.sin(math.radians(240)) * 1.08, zf + 0.9))
    rod(pa, pb, 0.025, p['chrome'], 6)
    # a bench round the back (180-degree), cushioned, and a lamp
    for k in range(3):
        a0 = math.radians(-40 + 0.0 + 85 * k)
    bench = [V(math.cos(math.radians(a)) * 0.78, math.sin(math.radians(a)) * 0.78, zf + 0.42) for a in range(-20, 201, 20)]
    ring_panels(0.9, zf + 0.04, zf + 0.42, -25, 205, p['cream'], n=12, name='benchbase')
    for k in range(4):
        a0, a1 = -25 + 58 * k, -25 + 58 * (k + 1)
        bm = bmesh.new()
        for u in range(6):
            t0, t1 = math.radians(a0 + (a1 - a0 - 4) * u / 6 + 2), math.radians(a0 + (a1 - a0 - 4) * (u + 1) / 6 + 2)
            q = [V(math.cos(t0) * 0.5, math.sin(t0) * 0.5, zf + 0.42), V(math.cos(t1) * 0.5, math.sin(t1) * 0.5, zf + 0.42), V(math.cos(t1) * 0.9, math.sin(t1) * 0.9, zf + 0.42), V(math.cos(t0) * 0.9, math.sin(t0) * 0.9, zf + 0.42)]
            bm.faces.new([bm.verts.new(v) for v in q])
            q2 = [v + V(0, 0, 0.07) for v in q]
            bm.faces.new([bm.verts.new(v) for v in reversed(q2)])
        mesh('cush', bm, p['sky'], 0)
    # roof: eight wedges of coral and cream, a ring and finial; the hanger from the pivot
    striped_cone(0, 0, [(1.3, zf + 1.78), (1.1, zf + 2.05), (0.6, zf + 2.3), (0.15, zf + 2.4), (0.0, zf + 2.42)], 8, [p['coral'], p['cream']], sag=0.04, cols=3, name='roof')
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        rod(V((math.cos(a) * 0.35, math.sin(a) * 0.35, zf + 2.38)), V((0.0, 0.0, -0.2)), 0.03, p['iron'], 6)
    rod(V((0, 0, -0.2)), V((0, 0, 0.0)), 0.06, p['iron'], 8)
    lathe([(0.0, -0.12), (0.12, -0.12), (0.12, 0.12), (0.0, 0.12)], (0, 0, 0.0), p['brass'], axis='y', segs=10)
    blob(V(0, 0, zf + 1.62), V(0.12, 0.12, 0.06), p['lamp'], 8, 4)
    for i, a in enumerate((20, 70, 120, 170)):
        r = math.radians(a)
        K.mark('seat_%d' % i, (math.cos(r) * 0.72, math.sin(r) * 0.72, zf + 0.5))
    K.mark('pivot', (0, 0, 0)); K.mark('door', (0, -1.08, zf + 0.04))


# ---------------------------------------------------------------- the cable car's station
def city_cable_station(tk_):
    """One end of a cable car line. The line leaves towards +x; the cable turns round a bullwheel at x = y = 0, z = 4.15,
    so ropes are at y = +-1.8. Platform top z = 0.5 (level with a cabin's floor), on three sides of the cabins' lane."""
    K.keep_origin()
    p = pal()
    st, st2 = p['stone'], p['stone2']
    # the body: a horseshoe of stone, deep footings so it can stand on a slope, the lane lower between its arms
    def rounded(x0, y0, x1, y1, r):
        q = []
        for cx, cy, a in ((x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180), (x1 - r, y0 + r, 270)):
            for k in range(6):
                t = math.radians(a + 18 * k)
                q.append((cx + r * math.cos(t), cy + r * math.sin(t)))
        return q
    arc = [(-3.25 * math.cos(math.radians(a)), 3.25 * math.sin(math.radians(a))) for a in range(-90, 91, 10)]
    shoe = [(4.4, -5.0), (4.4, -3.25)] + arc + [(4.4, 3.25), (4.4, 5.0), (-6.2, 5.0), (-6.6, 4.6), (-6.6, -4.6), (-6.2, -5.0)]
    extrude('body', shoe, 'z', -2.6, 0.42, st, 30)
    extrude('deck', [(x * 1.004, y * 1.004) if abs(y) < 3.3 and x > -3.4 else (x + (0.06 if x > 4 else -0.06), y * 1.012) for x, y in shoe], 'z', 0.42, 0.5, st2, 30)
    extrude('lane', rounded(-3.3, -3.3, 4.4, 3.3, 0.5), 'z', -2.6, 0.04, st2, 30)
    # a band of studs along the lane's edge
    for a in range(-84, 85, 6):
        t = math.radians(a)
        blob(V((-3.5 * math.cos(t), 3.5 * math.sin(t), 0.5)), V(0.07, 0.07, 0.02), p['butter'], 8, 3)
    for s in (1, -1):
        for k in range(12):
            blob(V((0.3 + k * 0.35, s * 3.5, 0.5)), V(0.07, 0.07, 0.02), p['butter'], 8, 3)
    # steps up at the back, with cheeks and a hand rail
    for k in range(3):
        hbox('step', -6.6 - 0.34 * (3 - k), -1.5, -1.2, -6.5, 1.5, 0.5 - 0.17 * (3 - k) + 0.17 - 0.17 + 0.0 + 0.0, st2, bevel=0.015)
    for s in (1, -1):
        hbox('cheek', -7.75, s * 1.66 - 0.16, -1.2, -6.6, s * 1.66 + 0.16, 0.62, st, bevel=0.03)
        tube([V(-7.65, s * 1.66, 0.62), V(-7.65, s * 1.66, 1.3), V(-7.45, s * 1.66, 1.42), V(-6.7, s * 1.66, 1.55), V(-6.55, s * 1.66, 1.45), V(-6.55, s * 1.66, 0.5)], 0.028, p['brass'], 8)
    # six turned columns, brackets, and the roof they carry: a long vault with ribs and a scalloped edge
    cols = [(-5.9, 4.5), (-1.0, 4.6), (3.9, 4.6)]
    for x, y in cols:
        for s in (1, -1):
            lathe([(0.0, 0), (0.2, 0), (0.2, 0.12), (0.14, 0.18), (0.11, 0.5), (0.095, 2.2), (0.085, 4.35), (0.13, 4.45), (0.16, 4.6), (0.0, 4.6)], (x, s * y, 0.5), p['sage'], segs=14)
            for d in (1, -1):
                pts = [V(x + d * 0.08, s * y, 4.0)] + [V(x + d * (0.08 + 0.75 * math.sin(math.radians(a))), s * y, 4.0 + 0.95 * (1 - math.cos(math.radians(a)))) for a in range(15, 91, 15)]
                tube(pts, 0.028, p['sage'], 6)
    for s in (1, -1):
        hbox('plate', -6.5, s * 4.6 - 0.09, 5.05, 4.6, s * 4.6 + 0.09, 5.25, p['cream'], bevel=0.02)
    R0 = [(5.25 * math.sin(math.radians(a)) / math.sin(math.radians(60)), 5.2 + 2.1 * (math.cos(math.radians(a)) - 0.5) / 0.5) for a in range(-60, 61, 6)]
    vault = R0 + [(y * 0.985, z - 0.09) for y, z in reversed(R0)]
    extrude('roof', vault, 'x', -6.9, 5.0, p['coral'], 60)
    for x in (-6.9, -4.5, -2.1, 0.3, 2.7, 5.0):
        rib = [(y * 1.006, z + 0.035) for y, z in R0] + [(y * 0.97, z - 0.16) for y, z in reversed(R0)]
        extrude('rib', rib, 'x', x - 0.06, x + 0.06, p['cream'], 60)
    for s in (1, -1):
        for k in range(40):
            blob(V((-6.75 + k * 0.298, s * 5.26, 5.12)), V(0.15, 0.03, 0.1), p['cream'], 8, 4)
    # the ends of the vault: a fan of glass with glazing bars (the line's end is open below it)
    for x, sg in ((-6.75, 1), (4.85, 1)):
        fan = [(y * 0.95, z - 0.12) for y, z in R0] + [(4.6, 5.22), (-4.6, 5.22)][:0]
        extrude('fan', fan, 'x', x - 0.012, x + 0.012, p['glass'], 0)
        for a in range(-48, 49, 16):
            y = 5.25 * math.sin(math.radians(a)) / math.sin(math.radians(60)); z = 5.2 + 2.1 * (math.cos(math.radians(a)) - 0.5) / 0.5
            rod(V((x, y * 0.25, 5.2)), V((x, y * 0.96, z - 0.1)), 0.022, p['cream'], 6)
        hbox('tie', x - 0.06, -4.6, 5.1, x + 0.06, 4.6, 5.24, p['cream'], bevel=0.02)
    # the bullwheel: grooved rim, eight spokes, hub, shaft, and the beam and motor that hold it
    zc = 4.15
    lathe([(1.5, -0.1), (1.82, -0.13), (1.86, -0.1), (1.76, -0.02), (1.76, 0.02), (1.86, 0.1), (1.82, 0.13), (1.5, 0.1), (1.5, -0.1)], (0, 0, zc), p['butter'], segs=48)
    for k in range(8):
        a = k * math.pi / 4
        extrude('spoke', [(0.2 * math.cos(a) - 0.09 * math.sin(a), 0.2 * math.sin(a) + 0.09 * math.cos(a)), (1.54 * math.cos(a) - 0.05 * math.sin(a), 1.54 * math.sin(a) + 0.05 * math.cos(a)), (1.54 * math.cos(a) + 0.05 * math.sin(a), 1.54 * math.sin(a) - 0.05 * math.cos(a)), (0.2 * math.cos(a) + 0.09 * math.sin(a), 0.2 * math.sin(a) - 0.09 * math.cos(a))], 'z', zc - 0.05, zc + 0.05, p['butter'], 30)
    lathe([(0.0, -0.2), (0.26, -0.2), (0.3, -0.12), (0.3, 0.12), (0.2, 0.2), (0.11, 0.25), (0.11, 1.0), (0.0, 1.0)], (0, 0, zc), p['iron'], segs=20)
    hbox('beam', -0.2, -4.6, 5.0, 0.2, 4.6, 5.3, p['iron'], bevel=0.03)
    hbox('beam2', -5.9, -0.14, 5.04, 3.9, 0.14, 5.26, p['iron'], bevel=0.02)
    hbox('motor', -1.5, -0.42, 5.28, -0.3, 0.42, 5.95, p['sky'], bevel=0.05)
    lathe([(0.0, 0), (0.3, 0), (0.34, 0.06), (0.34, 0.5), (0.3, 0.56), (0.0, 0.56)], (-2.0, 0, 5.62), p['steel'], axis='x', segs=18)
    for k in range(5):
        hbox('fin', -1.4 + k * 0.22, -0.45, 5.4, -1.34 + k * 0.22, 0.45, 5.85, p['steel'])
    # the back wall: panelled below, glazed above, the way in through the middle
    for s in (1, -1):
        hbox('panel', -6.42, s * 1.3, 0.5, -6.3, s * 4.45, 1.45, p['sage'], bevel=0.02)
        for k in range(4):
            hbox('inset', -6.46, s * (1.48 + k * 0.76), 0.66, -6.26, s * (2.06 + k * 0.76), 1.3, p['mint'], bevel=0.015)
        hbox('glass', -6.37, s * 1.3, 1.5, -6.35, s * 4.45, 3.55, p['glass'])
        hbox('sill', -6.46, s * 1.25, 1.45, -6.26, s * 4.5, 1.54, p['cream'], bevel=0.015)
        hbox('head', -6.44, s * 1.25, 3.5, -6.28, s * 4.5, 3.62, p['cream'], bevel=0.015)
        for k in range(5):
            hbox('mull', -6.4, s * (1.3 + k * 0.78) - 0.03, 1.5, -6.32, s * (1.3 + k * 0.78) + 0.03, 3.55, p['cream'], bevel=0.008)
        # benches with curled iron ends, backs to the glass
        for q in range(5):
            hbox('slat', -6.1 + q * 0.09, s * 1.7, 0.95, -6.03 + q * 0.09, s * 4.0, 0.98, p['teak'], bevel=0.006)
        for q in range(3):
            hbox('bslat', -6.16 - q * 0.02, s * 1.7, 1.1 + q * 0.12, -6.13 - q * 0.02, s * 4.0, 1.2 + q * 0.12, p['teak'], bevel=0.006)
        for y in (1.85, 2.85, 3.85):
            tube([V(-5.72, s * y, 0.5), V(-5.7, s * y, 0.8), V(-5.74, s * y, 0.93), V(-6.1, s * y, 0.93), V(-6.2, s * y, 1.45)], 0.024, p['iron'], 6)
        # flower boxes outside, on the panels
        hbox('box', -6.72, s * 1.6, 1.2, -6.46, s * 4.2, 1.44, p['wood'], bevel=0.015)
        for k in range(14):
            blob(V((-6.6 + 0.05 * math.sin(k * 2.1), s * (1.72 + k * 0.18), 1.5 + 0.04 * math.sin(k * 1.3))), V(0.12, 0.12, 0.1), p['leaf'] if k % 3 else p['leaf2'], 7, 5)
            blob(V((-6.66 + 0.06 * math.sin(k * 3.3), s * (1.76 + k * 0.18), 1.6 + 0.03 * math.cos(k * 1.7))), V(0.05, 0.05, 0.045), (p['pink'], p['butter'], p['red'])[k % 3], 7, 5)
    # railings round the platform's outer sides
    for s in (1, -1):
        for x0, x1 in ((-5.7, -1.2), (-0.8, 3.7)):
            for z in (0.62, 1.42):
                rod(V((x0, s * 4.75, z)), V((x1, s * 4.75, z)), 0.028, p['cream'], 8)
            n = int((x1 - x0) / 0.15)
            for k in range(n + 1):
                rod(V((x0 + (x1 - x0) * k / n, s * 4.75, 0.62)), V((x0 + (x1 - x0) * k / n, s * 4.75, 1.42)), 0.012, p['cream'], 5)
        for x in (0.2, 2.6):      # a gate rail at the open mouth of each arm
            pass
        rod(V((4.2, s * 3.45, 1.4)), V((4.2, s * 4.7, 1.4)), 0.028, p['cream'], 8)
        rod(V((4.2, s * 3.45, 0.95)), V((4.2, s * 4.7, 0.95)), 0.02, p['cream'], 8)
        lathe([(0.0, 0), (0.05, 0), (0.035, 0.06), (0.035, 0.95), (0.06, 1.0), (0.0, 1.05)], (4.2, s * 3.45, 0.5), p['sage'], segs=10)
    # the attendant's desk: levers, a bell and dials
    hbox('desk', -4.9, 3.0, 0.5, -4.3, 4.0, 1.35, p['navy'], bevel=0.03)
    extrude('top', [(-4.95, 1.35), (-4.25, 1.35), (-4.25, 1.43), (-4.95, 1.6)], 'y', 2.95, 4.05, p['wood'], 30)
    for k, y in enumerate((3.2, 3.42)):
        rod(V((-4.5, y, 1.4)), V((-4.42 - 0.14 * k, y, 1.85)), 0.014, p['chrome'], 8)
        blob(V((-4.42 - 0.14 * k, y, 1.88)), V(0.035, 0.035, 0.035), p['red'] if k else p['dark'], 10, 6)
    for k in range(2):
        lathe([(0.0, 0), (0.09, 0), (0.1, 0.02), (0.085, 0.035), (0.0, 0.03)], (-4.7, 3.65 + 0.24 * k, 1.55), p['brass'], segs=16)
    lathe([(0.0, 0.0), (0.09, 0.0), (0.085, 0.04), (0.05, 0.08), (0.0, 0.09)], (-4.45, 3.85, 1.42), p['brass'], segs=16)
    # the sign over the way in, a clock, and lamps under the roof
    hbox('sign', -6.62, -1.5, 3.75, -6.5, 1.5, 4.35, p['navy'], bevel=0.03)
    hbox('signp', -6.66, -1.4, 3.83, -6.6, 1.4, 4.27, p['butter'], bevel=0.01)
    hbox('signc', -6.68, -0.75, 3.98, -6.64, 0.75, 4.02, p['navy'])      # (a little cabin on its rope)
    hbox('signb', -6.69, -0.2, 3.86, -6.64, 0.2, 3.97, p['coral'], bevel=0.005)
    lathe([(0.0, -0.06), (0.36, -0.06), (0.4, 0.0), (0.36, 0.06), (0.0, 0.06)], (-6.5, 0, 4.72), p['brass'], axis='x', segs=28)
    lathe([(0.0, -0.08), (0.32, -0.08), (0.32, 0.08), (0.0, 0.08)], (-6.5, 0, 4.72), p['white'], axis='x', segs=28)
    for x in (-4.6, 2.4):
        for s in (1, -1):
            rod(V((x, s * 3.4, 6.1)), V((x, s * 3.4, 4.5)), 0.012, p['iron'], 6)
            lathe([(0.0, 0.0), (0.16, 0.06), (0.2, 0.18), (0.14, 0.34), (0.0, 0.36)], (x, s * 3.4, 4.15), p['lamp'], segs=14)
            lathe([(0.24, 0.0), (0.1, 0.14), (0.03, 0.2), (0.0, 0.2)], (x, s * 3.4, 4.42), p['sage'], segs=16)
    for i, y in enumerate((-3.4, -2.3, 2.3, 3.4)):
        K.mark('seat_%d' % i, (-5.85, y, 0.98))
    K.mark('front', (-7.9, 0, 0)); K.mark('wheel', (0, 0, zc)); K.mark('desk', (-4.0, 3.5, 0.5)); K.mark('light', (-1.0, 0, 4.4))


def city_cable_station_far(tk_):
    K.keep_origin()
    p = pal()
    hbox('body', -6.6, -5.0, -2.6, 4.4, 5.0, 0.5, p['stone'])
    R0 = [(5.25 * math.sin(math.radians(a)) / math.sin(math.radians(60)), 5.2 + 2.1 * (math.cos(math.radians(a)) - 0.5) / 0.5) for a in range(-60, 61, 20)]
    extrude('roof', R0 + [(y * 0.98, z - 0.1) for y, z in reversed(R0)], 'x', -6.9, 5.0, p['coral'], 60)
    for x in (-5.9, 3.9):
        for s in (1, -1):
            hbox('col', x - 0.11, s * 4.55 - 0.11, 0.5, x + 0.11, s * 4.55 + 0.11, 5.2, p['sage'])
    hbox('wall', -6.44, -4.45, 0.5, -6.3, 4.45, 1.5, p['sage'])
    lathe([(0.0, 0.1), (1.82, 0.1), (1.82, -0.1), (0.0, -0.1)], (0, 0, 4.15), p['butter'], segs=12)
