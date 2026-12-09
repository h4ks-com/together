"""The house's own fitted furniture, remade so it opens: the kitchen's cupboard runs, wall cupboards, pantry and
cooker, the bedroom's wardrobe, chest of drawers, desk and dressing table, the living room's TV unit and record
cabinet, the hall's shoe cabinet and the bathroom's vanity. Each is the same size, shape and colours as the solid
piece the house was first built with (Art/blender/b11..b21, s02), so it stands exactly where that one stood; the
difference is that it is hollow, its doors hang on hinges and its drawers are boxes.

Every builder models in metres with x across (0 at the left as you face it), y = 0 at the front of the case (doors
stand proud of it, towards -y) and z up; cat_kit.finish() centres it. An item script is three lines:

    import cat_kit as K, fitted
    tk = K.start('kitchen_run_long'); fitted.kitchen_run_long(tk); K.finish()
"""
import math, random
import cat_kit as K
import casework as C
import tk as _tk

tk = _tk


def _mats():
    M = tk.mat
    return dict(
        caramel=M('wood_caramel', '#CC9367', scale=2), honey=M('wood_honey', '#DA9970', scale=2), pale=M('wood_pale', '#E8C9A8', scale=2),
        tvwood=M('wood_tvunit', '#BE8862', scale=2),
        cabc=M('cab_cream', '#F4E7D3', paint=0.03), cabw=M('cab_caramel', '#D7BB9E', paint=0.04), cabp=M('paint_cabinet', '#F4EADB', paint=0.03),
        white=M('paint_white', '#F6F0E8', paint=0.03), whitep=M('paint_whitepink', '#ECDEDC', paint=0.03), offw=M('paint_offwhite', '#E9DBD2', paint=0.03),
        peach=M('paint_peach', '#FFAAAA', paint=0.04), rose=M('fabric_rose', '#FF8899', paint=0.07, scale=6),
        mint=M('enamel_mint', '#A6C5C3', rough=0.45, paint=0.03), enamel=M('enamel_white', '#FBFAF7', rough=0.3, paint=0.02),
        steel=M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03), brass=M('metal_brass', '#D9B36A', rough=0.5, paint=0.04),
        dark=M('plastic_black', '#2B2730', rough=0.6, paint=0.02))


def _knob(x, face, z, m, c, big=False):
    """The house's round brass knob, on a face at y = face."""
    s = (0.028, 0.02, 0.028) if big else (0.026, 0.018, 0.026)
    return tk.blob('knob', (x, face - 0.01, z), s, m['brass'], c, segs=10, rings=6)


def _shaker(name, a, b, z0, z1, hinge, m, c, knob_z, mat=None, frame=None, angle=105):
    """A frame-and-panel door, 2 cm thick, standing in front of y = 0 between a and b."""
    mat = mat or m['cabc']
    q = [tk.box(name, a, -0.02, z0, b, 0.0, z1, mat, c, bevel=0.009)]
    w, t = 0.045, 0.006
    for (u0, u1, za, zb) in ((a, b, z0, z0 + w), (a, b, z1 - w, z1), (a, a + w, z0, z1), (b - w, b, z0, z1)):
        q.append(tk.box('frame', u0, -0.02 - t, za, u1, -0.02, zb, frame or mat, c, bevel=0.002, segs=1))
    q.append(_knob((b - 0.05) if hinge == 'L' else (a + 0.05), -0.02, knob_z, m, c))
    K.part(name, q, kind='door', hinge=(a if hinge == 'L' else b, -0.01, z0), angle=angle)


def _run(tk_, units, D, z0, z1, top=True, knob='top', shelf=True, kick=True):
    """A run of kitchen cupboards. units = [(width, 'L' | 'R' | number of drawers), ...] from left to right as you face
    it. D = how deep the case is; z0..z1 = the case; top = a worktop on it."""
    m = _mats()
    c = tk.col('item')
    W = sum(u[0] for u in units)
    t = 0.018
    C.case('case', 0, W, 0, D, z0, z1, m['cabw'], c, t=t, bev=0.004)
    if kick and 0.05 < z0 < 0.2:
        tk.box('kick', 0.03, 0.03, 0, W - 0.03, D - 0.03, z0, m['dark'], c)
    u = 0.0
    nd = 0
    for i, (w, kind) in enumerate(units):
        if i:
            C.upright('upright', u, 0.0, D - 0.008, z0 + t, z1 - t, m['cabw'], c, t=t)
        a, b = u + 0.012, u + w - 0.012
        za, zb = z0 + 0.02, z1 - 0.03
        ix0, ix1 = u + (t if i == 0 else t / 2) + 0.004, u + w - (t if i == len(units) - 1 else t / 2) - 0.004
        if isinstance(kind, int):
            n = kind
            h = (zb - za) / n
            for k in range(n):
                d0, d1 = za + h * k + (0.004 if k else 0), za + h * (k + 1) - (0.004 if k < n - 1 else 0)
                if k:
                    tk.box('rail', ix0, 0.002, d0 - 0.014, ix1, 0.04, d0 - 0.006, m['cabw'], c)
                C.drawer('drawer_%d_%d' % (i + 1, n - k), a, b, d0, d1, 0.0, D - 0.05, m['cabc'], m['cabw'], c, t=0.02,
                         extra=[_knob((a + b) / 2, -0.02, (d0 + d1) / 2, m, c)], gap=0.03, bev=0.008)
        else:
            nd += 1
            kz = (z1 - 0.12) if knob == 'top' else (z0 + 0.12)
            _shaker('door_%d' % (i + 1), a, b, za, zb, kind, m, c, kz)
            floor = z0 + t
            if shelf:
                sz = z0 + (z1 - z0) * 0.5
                C.board('shelf', ix0 - 0.004, ix1 + 0.004, 0.05, D - 0.008, sz, m['cabw'], c)
                K.inside('cupboard_%d_floor' % (i + 1), (ix0, 0.01, floor), (ix1, D - 0.015, sz - 0.02))
                K.inside('cupboard_%d_shelf' % (i + 1), (ix0, 0.055, sz), (ix1, D - 0.015, z1 - t - 0.005))
            else:
                K.inside('cupboard_%d' % (i + 1), (ix0, 0.01, floor), (ix1, D - 0.015, z1 - t - 0.005))
        u += w
    if top:
        tk.box('worktop', 0, -0.025, z1, W, D, z1 + 0.04, m['honey'], c, bevel=0.012)
    return m, c, W


def kitchen_run_long(tk_):
    """The long run under the south window (the sink stands in its worktop): drawers by the cooker, five cupboards."""
    u = 3.3 / 6.4
    _run(tk_, [(u, 3), (u, 'R'), (u * 1.2, 'L'), (u * 1.2, 'R'), (u, 'L'), (u, 'R')], 0.60, 0.1, 0.9)


def kitchen_base_single(tk_):
    _run(tk_, [(0.56, 'L')], 0.60, 0.1, 0.9)


def kitchen_run_low(tk_):
    """The low run under the west window."""
    _run(tk_, [(0.625, 'L'), (0.625, 'R'), (0.625, 'L'), (0.625, 'R')], 0.52, 0.1, 0.82)


def kitchen_run_bar(tk_):
    """The cupboards under the bar (the bar itself is their top)."""
    _run(tk_, [(0.64, 'L'), (0.64, 'R'), (0.64, 'L'), (0.64, 'R')], 0.42, 0.1, 1.01, top=False)


def kitchen_wall_double(tk_):
    _run(tk_, [(0.6, 'L'), (0.6, 'R')], 0.34, 0.0, 0.75, top=False, knob='bottom', kick=False)


def kitchen_wall_single(tk_):
    _run(tk_, [(0.48, 'L')], 0.34, 0.0, 0.75, top=False, knob='bottom', kick=False)


def pantry_tall(tk_):
    m = _mats()
    c = tk.col('item')
    W, D = 1.2, 0.44
    C.case('case', 0, W, 0, D, 0.08, 2.2, m['cabw'], c, t=0.02, bev=0.005)
    tk.box('kick', 0.03, 0.02, 0, W - 0.03, D, 0.08, m['dark'], c)
    tk.box('cap', -0.03, -0.03, 2.2, W + 0.03, D, 2.25, m['caramel'], c, bevel=0.012)
    levels = [0.1, 0.45, 0.8, 1.15, 1.5, 1.85]
    for k, z in enumerate(levels):
        if k:
            C.board('shelf', 0.02, W - 0.02, 0.03, D - 0.008, z, m['cabw'], c, t=0.018)
        top = (levels[k + 1] - 0.02) if k + 1 < len(levels) else 2.175
        K.inside('shelf_%d' % (k + 1), (0.03, 0.035, z), (W - 0.03, D - 0.015, top))
    for i in range(2):
        a = 0.02 + 0.59 * i
        q = [tk.box('door', a, -0.02, 0.12, a + 0.57, 0.0, 2.17, m['cabc'], c, bevel=0.009)]
        w = 0.05
        for (u0, u1, za, zb) in ((a, a + 0.57, 0.12, 0.12 + w), (a, a + 0.57, 2.17 - w, 2.17), (a, a + w, 0.12, 2.17), (a + 0.57 - w, a + 0.57, 0.12, 2.17),
                                 (a + w, a + 0.57 - w, 1.1 - w / 2, 1.1 + w / 2)):
            q.append(tk.box('frame', u0, -0.026, za, u1, -0.02, zb, m['cabc'], c, bevel=0.002, segs=1))
        q.append(_knob(a + (0.5 if i == 0 else 0.07), -0.026, 1.1, m, c))
        K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(a if i == 0 else a + 0.57, -0.01, 0.12), angle=110)


def cooker_house(tk_):
    """The kitchen's white cooker: four rings on a dark hob, peach dials, an oven whose door drops forward."""
    m = _mats()
    c = tk.col('item')
    W, D = 0.6, 0.62
    body = tk.box('body', 0, 0, 0, W, D, 0.93, m['white'], c, bevel=0.02)
    body.data.materials.append(m['dark'])
    hole = tk.box('hole', 0.06, -0.02, 0.17, W - 0.06, D - 0.07, 0.66, m['dark'], c)
    tk.cut(body, hole)
    tk.box('hob', 0.02, 0.02, 0.93, W - 0.02, D - 0.02, 0.94, m['dark'], c)
    n = 0
    for bx in (0.15, 0.45):
        for by in (0.18, 0.45):
            n += 1
            tk.cyl('burner', bx, by, 0.94, 0.955, 0.085, 0.085, m['steel'], c, segs=24)
            tk.cyl('burner_cap', bx, by, 0.955, 0.962, 0.035, 0.03, m['dark'], c, segs=16)
            K.mark('burner_%d' % n, (bx, by, 0.962))
    for i in range(4):
        tk.lathe('dial', [(0.0, 0.0), (0.024, 0.0), (0.027, -0.006), (0.022, -0.022), (0.016, -0.028), (0.0, -0.028)],
                 (0.12 + 0.12 * i, 0.0, 0.8), m['peach'], c, segs=18, resample=0, axis='y')
    for rz in (0.3, 0.47):
        for k in range(7):
            x = 0.09 + k * 0.07
            tk.rod('rack_wire', (x, 0.02, rz), (x, D - 0.09, rz), 0.003, m['steel'], c, segs=5)
        for y in (0.02, D - 0.09):
            tk.rod('rack_edge', (0.062, y, rz), (W - 0.062, y, rz), 0.004, m['steel'], c, segs=5)
        for x in (0.06, W - 0.06):
            tk.box('rack_runner', x - 0.006, 0.02, rz - 0.012, x + 0.006, D - 0.09, rz - 0.004, m['steel'], c)
    q = [tk.box('oven_door', 0.04, -0.024, 0.14, W - 0.04, -0.002, 0.7, m['white'], c, bevel=0.01),
         tk.box('oven_door_inner', 0.065, -0.002, 0.17, W - 0.065, 0.002, 0.66, m['dark'], c),
         tk.box('oven_glass', 0.08, -0.03, 0.2, W - 0.08, -0.024, 0.6, m['dark'], c, bevel=0.003, segs=1),
         tk.box('oven_handle', 0.1, -0.058, 0.635, W - 0.1, -0.04, 0.66, m['steel'], c, bevel=0.008)]
    for x in (0.12, W - 0.12):
        q.append(tk.box('handle_post', x - 0.012, -0.042, 0.64, x + 0.012, -0.024, 0.655, m['steel'], c))
    C.flap('flap_oven', q, -0.012, 0.142, angle=86)
    K.inside('oven_low', (0.08, 0.03, 0.305), (W - 0.08, D - 0.1, 0.455))
    K.inside('oven_high', (0.08, 0.03, 0.475), (W - 0.08, D - 0.1, 0.65))


def wardrobe_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W, D = 1.14, 0.70
    C.case('case', 0, W, 0, D, 0.06, 2.6, m['offw'], c, t=0.022, bev=0.006)
    tk.box('kick', 0.02, 0.03, 0, W - 0.02, D - 0.02, 0.06, m['caramel'], c)
    tk.box('cap', -0.03, -0.04, 2.6, W, D, 2.66, m['pale'], c, bevel=0.015)
    C.board('top_shelf', 0.022, W - 0.022, 0.03, D - 0.008, 2.1, m['offw'], c, t=0.02)
    tk.rod('rail', (0.022, D * 0.5, 2.0), (W - 0.022, D * 0.5, 2.0), 0.013, m['brass'], c, segs=12)
    for hx in (0.16, 0.3, 0.52, 0.71, 0.93):
        tk.arc('hanger', (hx, D * 0.5, 1.93), 0.2, 20, 160, 0.006, m['caramel'], c, plane='yz', steps=14, segs=6)
        tk.rod('hanger_bar', (hx, D * 0.5 - 0.187, 1.998), (hx, D * 0.5 + 0.187, 1.998), 0.005, m['caramel'], c, segs=6)
        tk.arc('hanger_hook', (hx, D * 0.5, 2.03), 0.022, -40, 200, 0.003, m['brass'], c, plane='yz', steps=10, segs=6)
    # a low shoe shelf
    C.board('low_shelf', 0.022, W - 0.022, 0.05, D - 0.008, 0.36, m['offw'], c, t=0.02)
    K.inside('floor', (0.03, 0.02, 0.082), (W - 0.03, D - 0.015, 0.33))
    K.inside('low_shelf', (0.03, 0.055, 0.36), (W - 0.03, D - 0.015, 1.1))
    K.inside('top_shelf', (0.03, 0.035, 2.1), (W - 0.03, D - 0.015, 2.57))
    for i in range(2):
        a = 0.02 + 0.555 * i
        b = a + 0.545
        q = [tk.box('door', a, -0.02, 0.1, b, 0.0, 2.57, m['whitep'], c, bevel=0.01),
             tk.box('panel', a + 0.07, -0.028, 0.3, b - 0.07, -0.02, 2.35, m['offw'], c, bevel=0.006, segs=2),
             tk.blob('knob', (b - 0.045 if i == 0 else a + 0.045, -0.04, 1.2), (0.028, 0.02, 0.028), m['brass'], c, segs=10, rings=6)]
        K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(a if i == 0 else b, -0.01, 0.1), angle=112)


def chest_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W, D = 1.15, 0.50
    C.case('case', 0, W, 0, D, 0.1, 0.95, m['whitep'], c, t=0.022, bev=0.008)
    tk.box('top', -0.03, -0.02, 0.95, W + 0.03, D, 0.985, m['pale'], c, bevel=0.012)
    for x in (0.06, W - 0.06):
        for y in (0.06, D - 0.06):
            tk.cyl('leg', x, y, 0, 0.11, 0.018, 0.028, m['pale'], c, segs=10)
    for i in range(3):
        z = 0.14 + 0.27 * i
        if i:
            tk.box('rail', 0.022, 0.002, z - 0.016, W - 0.022, 0.05, z - 0.004, m['whitep'], c)
        knobs = [_knob(x, -0.02, z + 0.125, m, c) for x in (0.3, 0.85)]
        C.drawer('drawer_%d' % (3 - i), 0.03, W - 0.03, z, z + 0.25, 0.0, D - 0.05, m['offw'], m['pale'], c, t=0.02, extra=knobs, gap=0.022, bev=0.009)


def desk_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W = 1.8
    tk.box('top', 0, -0.05, 0.72, W, 0.62, 0.76, m['whitep'], c, bevel=0.014)
    x0, x1 = 1.26, 1.76
    C.case('pedestal', x0, x1, 0, 0.6, 0.1, 0.72, m['whitep'], c, t=0.02, bev=0.006)
    for y in (0.0, 0.56):
        tk.box('leg', 0.04, y, 0, 0.08, y + 0.04, 0.72, m['pale'], c, bevel=0.006)
    tk.box('back_rail', 0.08, 0.57, 0.62, x0, 0.59, 0.72, m['whitep'], c, bevel=0.004)
    for i in range(3):
        z = 0.14 + 0.19 * i
        if i:
            tk.box('rail', x0 + 0.02, 0.002, z - 0.016, x1 - 0.02, 0.04, z - 0.004, m['whitep'], c)
        C.drawer('drawer_%d' % (3 - i), x0 + 0.02, x1 - 0.02, z, z + 0.17, 0.0, 0.55, m['offw'], m['pale'], c, t=0.02,
                 extra=[_knob((x0 + x1) / 2, -0.02, z + 0.085, m, c)], gap=0.012, bev=0.008)


def dressing_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W = 1.30
    tk.box('top', 0, -0.02, 0.7, W, 0.48, 0.74, m['whitep'], c, bevel=0.014)
    C.case('apron', 0.05, 1.25, 0.016, 0.44, 0.56, 0.7, m['offw'], c, t=0.016, bev=0.004)
    C.upright('apron_mid', W / 2, 0.016, 0.43, 0.576, 0.684, m['offw'], c, t=0.016)
    for x in (0.07, W - 0.07):
        for y in (0.04, 0.42):
            tk.cyl('leg', x, y, 0, 0.57, 0.016, 0.024, m['pale'], c, segs=10)
    for i, (a, b) in enumerate(((0.052, W / 2 - 0.003), (W / 2 + 0.003, W - 0.052))):
        C.drawer('drawer_%s' % ('left', 'right')[i], a, b, 0.563, 0.697, 0.016, 0.4, m['offw'], m['pale'], c, t=0.016,
                 extra=[_knob((a + b) / 2, 0.0, 0.63, m, c)], gap=0.028, bev=0.006, sides=0.09)


def record_cabinet_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    M = tk.mat
    W, D = 0.68, 0.42
    C.case('case', 0, W, 0, D, 0.14, 0.72, m['honey'], c, t=0.022, bev=0.008)
    for dx in (0.07, W - 0.07):
        for dy in (0.07, D - 0.07):
            tk.cyl('leg', dx, dy, 0, 0.15, 0.02, 0.032, m['caramel'], c, segs=12)
    # the open shelf for records, lined darker; a drawer over it
    tk.box('bay_floor', 0.022, 0.0, 0.16, W - 0.022, D - 0.008, 0.2, m['tvwood'], c)
    tk.box('bay_back', 0.022, 0.3, 0.2, W - 0.022, 0.312, 0.52, m['tvwood'], c)
    C.board('bay_top', 0.022, W - 0.022, 0.0, D - 0.008, 0.545, m['honey'], c, t=0.025)
    cols = [M('book_%d' % i, h, paint=0.04) for i, h in enumerate(
        ['#EE5577', '#F0B686', '#99BB77', '#66BBAA', '#F2DCC4', '#C9A0DC', '#FFCCCC', '#7FA6D9', '#E8C36A', '#B56B6B'])]
    random.seed(3)
    x = 0.04
    while x < W * 0.62:
        tk.box('sleeve', x, 0.02, 0.202, x + 0.008, 0.29, 0.5, random.choice(cols), c)
        x += 0.013
    K.inside('shelf', (W * 0.64, 0.02, 0.2), (W - 0.03, 0.29, 0.515))
    C.drawer('drawer', 0.04, W - 0.04, 0.55, 0.68, 0.0, 0.36, m['white'], m['honey'], c, t=0.017,
             extra=[tk.blob('knob', (W / 2, -0.025, 0.615), (0.018, 0.012, 0.018), m['brass'], c, segs=10, rings=6)], gap=0.012, bev=0.008)


def tv_unit_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W, D = 2.6, 0.47
    C.case('case', 0, W, 0, D, 0.12, 0.52, m['tvwood'], c, t=0.022, bev=0.008)
    tk.box('top', -0.04, -0.02, 0.52, W + 0.04, D + 0.01, 0.56, m['caramel'], c, bevel=0.015)
    for x in (0.12, W - 0.12):
        for y in (0.06, 0.40):
            tk.cyl('leg', x, y, 0, 0.13, 0.022, 0.035, m['caramel'], c, segs=12)
    for ux in (0.85, 1.75):
        C.upright('upright', ux, 0.0, D - 0.008, 0.142, 0.498, m['tvwood'], c, t=0.022)
    # the open middle, lined black, with the games console on its floor
    tk.box('cubby_floor', 0.861, 0.0, 0.142, 1.739, D - 0.008, 0.17, m['dark'], c)
    tk.box('cubby_back', 0.861, D - 0.2, 0.17, 1.739, D - 0.19, 0.498, m['dark'], c)
    for x0, x1 in ((0.861, 0.866), (1.734, 1.739)):
        tk.box('cubby_side', x0, 0.0, 0.17, x1, D - 0.19, 0.498, m['dark'], c)
    tk.box('cubby_top', 0.861, 0.0, 0.492, 1.739, D - 0.19, 0.498, m['dark'], c)
    tk.box('console', 1.1, 0.03, 0.17, 1.5, 0.23, 0.23, m['white'], c, bevel=0.012)
    tk.box('console_stripe', 1.28, 0.026, 0.192, 1.46, 0.031, 0.206, m['rose'], c)
    K.inside('cubby_left', (0.87, 0.02, 0.17), (1.09, D - 0.2, 0.49))
    K.inside('cubby_right', (1.51, 0.02, 0.17), (1.73, D - 0.2, 0.49))
    for i, (a, b) in enumerate(((0.05, 0.83), (1.77, 2.55))):
        q = [tk.box('door', a, -0.02, 0.16, b, 0.0, 0.48, m['white'], c, bevel=0.012),
             tk.blob('knob', (b - 0.1 if i == 0 else a + 0.1, -0.03, 0.33), (0.028, 0.02, 0.028), m['brass'], c, segs=10, rings=6)]
        K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(a if i == 0 else b, -0.01, 0.16), angle=105)
        K.inside('cupboard_%s' % ('left', 'right')[i], (a - 0.02, 0.01, 0.142), (b + 0.005, D - 0.015, 0.49))


def shoe_cabinet_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W, D, Z0, Z1 = 1.2, 0.36, 0.16, 0.9
    C.case('case', 0, W, 0, D, Z0, Z1, m['honey'], c, t=0.02, bev=0.008)
    tk.box('top', -0.03, -0.03, Z1, W + 0.03, D, Z1 + 0.034, m['caramel'], c, bevel=0.016, segs=5)
    tk.box('plinth', 0.012, 0.01, Z0 - 0.03, W - 0.012, D, Z0, m['caramel'], c, bevel=0.01, segs=3)
    leg = [(0.0, 0.0), (0.017, 0.0), (0.02, 0.012), (0.016, 0.03), (0.024, 0.07), (0.03, 0.105), (0.026, 0.118), (0.032, 0.13), (0.0, 0.13)]
    for x in (0.06, W - 0.06):
        for y in (0.05, D - 0.05):
            tk.lathe('leg', leg, (x, y, 0), m['caramel'], c, segs=20)
    for k, z in enumerate((0.42, 0.66)):
        C.board('shelf', 0.02, W - 0.02, 0.03, D - 0.008, z, m['honey'], c, t=0.016)
    K.inside('shelf_low', (0.03, 0.02, Z0 + 0.02), (W - 0.03, D - 0.015, 0.4))
    K.inside('shelf_mid', (0.03, 0.035, 0.42), (W - 0.03, D - 0.015, 0.64))
    K.inside('shelf_high', (0.03, 0.035, 0.66), (W - 0.03, D - 0.015, Z1 - 0.025))
    st = 0.055
    for i in range(2):
        a = 0.02 + 0.585 * i
        b = a + 0.575
        za, zb = Z0 + 0.02, Z1 - 0.025
        q = []
        for (x0, x1, z0, z1) in ((a, b, za, za + st), (a, b, zb - st, zb), (a, a + st, za, zb), (b - st, b, za, zb)):
            q.append(tk.box('frame', x0, -0.022, z0, x1, 0.0, z1, m['cabp'], c, bevel=0.006, segs=3))
        q.append(tk.box('backing', a + st, -0.006, za + st, b - st, 0.0, zb - st, m['cabp'], c))
        nsl = 11
        span = (zb - st) - (za + st)
        for k in range(nsl):   # louvre slats, each tilted like a real shutter
            zc = za + st + span * (k + 0.5) / nsl
            s = tk.box('slat', a + st - 0.004, -0.012, zc - 0.021, b - st + 0.004, -0.004, zc + 0.021, m['cabp'], c, bevel=0.0035, segs=2)
            tk.rot(s, rx=32, pivot=(a, -0.008, zc))
            q.append(s)
        hx = (b - 0.03) if i == 0 else (a + 0.03)
        q.append(tk.lathe('pull', [(0.0, 0.0), (0.012, 0.0), (0.008, -0.012), (0.012, -0.022), (0.02, -0.028), (0.018, -0.036), (0.0, -0.04)],
                          (hx, -0.022, Z1 - 0.16), m['brass'], c, segs=20, axis='y'))
        K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(a if i == 0 else b, -0.011, za), angle=105)


def vanity_fitted(tk_):
    m = _mats()
    c = tk.col('item')
    W, D = 1.1, 0.47
    C.case('case', 0, W, 0, D, 0.14, 0.8, m['mint'], c, t=0.02, bev=0.008)
    tk.box('top', -0.03, -0.03, 0.8, W + 0.03, D, 0.84, m['enamel'], c, bevel=0.012)
    for x in (0.06, W - 0.06):
        for y in (0.06, D - 0.06):
            tk.cyl('leg', x, y, 0, 0.15, 0.018, 0.026, m['pale'], c, segs=10)
    C.board('shelf', 0.02, W - 0.02, 0.05, D - 0.008, 0.45, m['mint'], c, t=0.016)
    K.inside('floor', (0.03, 0.01, 0.16), (W - 0.03, D - 0.015, 0.43))
    K.inside('shelf', (0.03, 0.055, 0.45), (W - 0.03, D - 0.015, 0.7))
    for i in range(2):
        a = 0.03 + 0.535 * i
        b = a + 0.52
        q = [tk.box('door', a, -0.016, 0.17, b, 0.0, 0.77, m['enamel'], c, bevel=0.008)]
        for (u0, u1, z0, z1) in ((a, b, 0.17, 0.215), (a, b, 0.725, 0.77), (a, a + 0.045, 0.17, 0.77), (b - 0.045, b, 0.17, 0.77)):
            q.append(tk.box('rail', u0, -0.021, z0, u1, -0.016, z1, m['enamel'], c))
        px = (a + 0.42) if i == 0 else (a + 0.07)
        q.append(tk.box('pull', px, -0.04, 0.5, px + 0.03, -0.021, 0.66, m['brass'], c, bevel=0.008))
        K.part('door_%s' % ('left', 'right')[i], q, kind='door', hinge=(a if i == 0 else b, -0.008, 0.17), angle=105)
