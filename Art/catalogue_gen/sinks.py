"""Kitchen sinks to place: each is a fitted base cupboard (the same make as the house's kitchen runs in fitted.py, so it
lines up with them) with a sink set into it, a tap, and the plumbing under it.

  kitchen_sink_unit     1 m unit, two doors, a stainless inset sink: one bowl on the left, a ribbed drainer on the
                        right, a chrome mixer tap with a swan-neck spout and a lever, a waste with its plug on a chain
  kitchen_sink_belfast  80 cm unit, two doors under a deep white fireclay Belfast sink whose front stands proud,
                        worktop either side and behind, a brass bridge tap with cross-head handles

Same frame as fitted.py: metres, x across from the left, y = 0 at the front of the case (towards -y is the front),
z up. Marks: 'spout' (where the water comes out) and 'basin' (the bottom of the bowl), which the game's Sink reads.
"""
import math
import bmesh
import bpy
import cat_kit as K
import casework as C
import fitted as F
import tk


def _ring(cx, cy, z, hx, hy, p, n):
    out = []
    for k in range(n):
        a = 2 * math.pi * k / n
        ca, sa = math.cos(a), math.sin(a)
        out.append((cx + math.copysign(abs(ca) ** (2 / p), ca) * hx, cy + math.copysign(abs(sa) ** (2 / p), sa) * hy, z))
    return out


def bowl(name, cx, cy, ztop, hx, hy, depth, mat, coll, p=7.0, n=48, thick=0.007, draft=0.012, round_=0.035):
    """An open sink bowl: a rounded-rectangle tub with steep sides that turn into the floor with a soft radius, open at
    the top, its faces looking into the bowl; given a wall thickness outwards."""
    sections = []
    # straight drafted walls, then a rounded turn into the floor
    steps = 4
    for i in range(steps + 1):
        t = i / steps
        sections.append((ztop - (depth - round_) * t, hx - draft * t, hy - draft * t, p))
    for i in range(1, 6):
        a = (math.pi / 2) * i / 5
        z = ztop - (depth - round_) - round_ * math.sin(a)
        inset = draft + round_ * (1 - math.cos(a))
        sections.append((z, hx - inset, hy - inset, p))
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = [[bm.verts.new(v) for v in _ring(cx, cy, z, ax, ay, pp, n)] for (z, ax, ay, pp) in sections]
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r1[k], r1[(k + 1) % n], r0[(k + 1) % n]))
    zb = sections[-1][0]
    mid = bm.verts.new((cx, cy, zb))
    last = rings[-1]
    for k in range(n):
        bm.faces.new((last[k], mid, last[(k + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    # faces look into the bowl (up and inwards)
    f0 = [f for f in bm.faces if mid in f.verts][0]
    if f0.normal.z < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    for f in me.polygons:
        f.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    me.materials.append(mat)
    so = ob.modifiers.new('wall', 'SOLIDIFY')
    so.thickness = thick
    so.offset = -1
    so.use_even_offset = True
    tk.autosmooth(ob, 50)
    return ob, zb


def _rr_loft(name, cx, cy, z0, z1, hx, hy, p, mat, coll, n=40):
    return tk.loft(name, [((cx, cy, z0), hx, hy), ((cx, cy, z1), hx, hy)], mat, coll, n=n, p=p)


def _waste(cx, cy, z, m, c, steel, dark):
    """The waste in the floor of the bowl: a polished ring, the dark hole with a cross-bar strainer."""
    q = [tk.lathe('waste', [(0.0, 0.0), (0.036, 0.0), (0.04, 0.003), (0.034, 0.006), (0.028, 0.004)], (cx, cy, z - 0.002), steel, c, segs=28, resample=0),
         tk.cyl('waste_hole', cx, cy, z + 0.0015, z + 0.0035, 0.026, 0.026, dark, c, segs=24)]
    for a in (0, 90):
        b = tk.box('strainer', cx - 0.024, cy - 0.003, z + 0.003, cx + 0.024, cy + 0.003, z + 0.0055, steel, c, bevel=0.0012, segs=1)
        tk.rot(b, rz=a + 45, pivot=(cx, cy, z))
        q.append(b)
    return q


def _plug_and_chain(plug_at, anchor, rubber, steel, c):
    """A rubber plug lying on its side by the bowl, on a ball chain from the anchor."""
    px, py, pz = plug_at
    q = [tk.lathe('plug', [(0.0, 0.0), (0.024, 0.0), (0.026, 0.004), (0.022, 0.014), (0.0, 0.015)], (px, py, pz), rubber, c, segs=24, resample=0),
         tk.arc('plug_ring', (px, py, pz + 0.022), 0.007, 0, 360, 0.0015, steel, c, plane='xz', steps=10, segs=5)]
    ax, ay, az = anchor
    pts = []
    n = 16
    for i in range(n + 1):
        t = i / n
        x = ax + (px - ax) * t
        y = ay + (py - ay) * t
        sag = 0.035 * math.sin(math.pi * t)
        z = az + (pz + 0.028 - az) * t - sag
        z = max(z, pz + 0.002) if t > 0.6 else z
        pts.append((x, y, z))
    for i, pt in enumerate(pts[:-1]):
        a, b = pts[i], pts[i + 1]
        for s in (0.0, 0.5):
            q.append(tk.blob('bead', (a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s, a[2] + (b[2] - a[2]) * s), (0.0022, 0.0022, 0.0022), steel, c, segs=6, rings=4))
    return q


def kitchen_sink_unit(tk_):
    m = F._mats()
    c = tk.col('item')
    M = tk.mat
    steel = M('metal_steel_brushed', '#CDD1D6', rough=0.32, paint=0.02)
    chrome = M('metal_chrome', '#DDE2E6', rough=0.15, paint=0.01)
    dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
    rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0.02)
    pipe = M('plastic_white', '#F4F2EE', rough=0.5, paint=0.02)
    copper = M('metal_copper', '#C98A5E', rough=0.4, paint=0.03)
    W, D, z0, z1 = 1.0, 0.60, 0.1, 0.9
    t = 0.018
    C.case('case', 0, W, 0, D, z0, z1, m['cabw'], c, t=t, bev=0.004, top=False)
    tk.box('kick', 0.03, 0.03, 0, W - 0.03, D - 0.03, z0, m['dark'], c)
    # top rails front and back (the cupboard has no top: the sink drops into it)
    tk.box('rail_front', t, 0.0, z1 - 0.07, W - t, 0.02, z1, m['cabw'], c, bevel=0.003)
    tk.box('rail_back', t, D - 0.09, z1 - 0.02, W - t, D - 0.008, z1, m['cabw'], c, bevel=0.003)
    C.upright('upright', W / 2, 0.0, 0.08, z0 + t, z1 - 0.07, m['cabw'], c, t=t)
    for i, (a, b, hinge) in enumerate(((0.012, W / 2 - 0.006, 'L'), (W / 2 + 0.006, W - 0.012, 'R'))):
        F._shaker('door_%d' % (i + 1), a, b, z0 + 0.02, z1 - 0.03, hinge, m, c, z1 - 0.12)
    K.inside('cupboard_under_sink', (t + 0.004, 0.01, z0 + t), (W - t - 0.004, D - 0.015, 0.55))

    # worktop with the hole the sink drops into
    ztop = z1 + 0.04
    top = tk.box('worktop', 0, -0.025, z1, W, D, ztop, m['honey'], c, bevel=0.012)
    fx0, fx1, fy0, fy1 = 0.04, 0.96, 0.03, 0.53
    cutter = _rr_loft('cut', (fx0 + fx1) / 2, (fy0 + fy1) / 2, z1 - 0.05, ztop + 0.05, (fx1 - fx0) / 2 - 0.02, (fy1 - fy0) / 2 - 0.02, 8, None, c)
    tk.cut(top, cutter)

    # the sink: a pressed steel top (flange and drainer) with the bowl let into it
    bx, by, bhx, bhy, depth = 0.29, 0.255, 0.205, 0.175, 0.19
    zf = ztop + 0.004
    flange = _rr_loft('flange', (fx0 + fx1) / 2, (fy0 + fy1) / 2, ztop - 0.002, zf, (fx1 - fx0) / 2, (fy1 - fy0) / 2, 9, steel, c, n=56)
    hole = _rr_loft('hole', bx, by, ztop - 0.02, zf + 0.02, bhx, bhy, 7, None, c, n=48)
    tk.cut(flange, hole)
    tk.tube_path('flange_lip', [(x, y, zf) for (x, y, _z) in _ring((fx0 + fx1) / 2, (fy0 + fy1) / 2, zf, (fx1 - fx0) / 2 - 0.003, (fy1 - fy0) / 2 - 0.003, 9, 56)],
                 0.0035, steel, c, segs=6, closed=True)
    tk.tube_path('bowl_lip', [(x, y, zf) for (x, y, _z) in _ring(bx, by, zf, bhx + 0.002, bhy + 0.002, 7, 48)], 0.004, steel, c, segs=6, closed=True)
    b, zb = bowl('bowl', bx, by, zf, bhx, bhy, depth, steel, c)
    _waste(bx, by, zb, m, c, steel, dark)
    # overflow on the back wall of the bowl
    ov = tk.lathe('overflow', [(0.0, 0.0), (0.016, 0.0), (0.017, 0.004), (0.0, 0.006)], (bx, by + bhy - 0.008, zf - 0.045), chrome, c, segs=20, axis='y', resample=0)
    tk.rot(ov, rx=180, pivot=(bx, by + bhy - 0.008, zf - 0.045))
    # drainer: a shallow pressed panel with ribs running towards the bowl
    dx0, dx1, dy0, dy1 = 0.54, 0.92, 0.07, 0.44
    tk.loft('drainer_panel', [(((dx0 + dx1) / 2, (dy0 + dy1) / 2, zf - 0.0005), (dx1 - dx0) / 2, (dy1 - dy0) / 2), (((dx0 + dx1) / 2, (dy0 + dy1) / 2, zf + 0.0015), (dx1 - dx0) / 2 - 0.004, (dy1 - dy0) / 2 - 0.004)],
            steel, c, n=40, p=8)
    for k in range(7):
        y = dy0 + 0.035 + k * (dy1 - dy0 - 0.07) / 6
        mx = (dx0 + dx1) / 2
        tk.loft('rib', [((mx, y, zf + 0.0012), (dx1 - dx0 - 0.04) / 2, 0.0065), ((mx, y, zf + 0.0045), (dx1 - dx0 - 0.05) / 2, 0.003)], steel, c, n=20, p=10)
    _plug_and_chain((0.56, 0.48, zf + 0.0015), (bx, by + bhy - 0.008, zf - 0.04), rubber, chrome, c)

    # mixer tap: behind the bowl, swan neck over its middle, a lever on the side
    tx, ty = bx, 0.485
    tk.lathe('tap_base', [(0.0, 0.0), (0.03, 0.0), (0.031, 0.004), (0.026, 0.012), (0.0, 0.013)], (tx, ty, zf), chrome, c, segs=32, resample=0)
    tk.lathe('tap_body', [(0.0, 0.0), (0.021, 0.0), (0.02, 0.04), (0.018, 0.1), (0.017, 0.145), (0.0, 0.15)], (tx, ty, zf + 0.012), chrome, c, segs=32)
    zt = zf + 0.155
    reach = ty - by
    path = [(tx, ty, zt - 0.03), (tx, ty, zt + 0.06), (tx, ty - 0.03, zt + 0.15), (tx, ty - reach * 0.45, zt + 0.19), (tx, ty - reach * 0.8, zt + 0.15), (tx, ty - reach, zt + 0.07), (tx, ty - reach, zt + 0.035)]
    K.sweep('spout', path, [0.0125, 0.012, 0.0115, 0.011, 0.0105, 0.0105, 0.0105], [0.0125, 0.012, 0.0115, 0.011, 0.0105, 0.0105, 0.0105], chrome, c, n=20, p=2.0)
    ax_, ay_, az_ = tx, ty - reach, zt + 0.035
    tk.cyl('aerator', ax_, ay_, az_ - 0.02, az_ + 0.002, 0.0115, 0.0115, chrome, c, segs=20)
    tk.cyl('aerator_mesh', ax_, ay_, az_ - 0.0215, az_ - 0.0195, 0.0095, 0.0095, dark, c, segs=16)
    K.sweep('lever', [(tx + 0.016, ty, zt - 0.06), (tx + 0.035, ty, zt - 0.05), (tx + 0.06, ty + 0.01, zt - 0.02), (tx + 0.075, ty + 0.02, zt + 0.01)],
            [0.008, 0.0075, 0.007, 0.0065], [0.006, 0.005, 0.004, 0.0035], chrome, c, n=14, p=3.0)
    tk.cyl('lever_hub', tx + 0.012, ty, zt - 0.07, zt - 0.045, 0.013, 0.013, chrome, c, segs=20)

    # under the sink: the bottle trap and waste pipe, the two tap tails with their isolating valves
    tk.tube_path('waste_pipe', [(bx, by, zb - 0.005), (bx, by, zb - 0.06), (bx, by, zb - 0.11)], 0.019, pipe, c, segs=16)
    tk.cyl('trap_bottle', bx, by, zb - 0.24, zb - 0.1, 0.034, 0.034, pipe, c, segs=24, bevel=0.01)
    tk.tube_path('trap_out', [(bx, by + 0.03, zb - 0.14), (bx, by + 0.12, zb - 0.14), (bx, by + 0.2, zb - 0.12), (bx, D - 0.01, zb - 0.12)], 0.02, pipe, c, segs=16)
    for i, dxp in enumerate((-0.008, 0.008)):
        x = tx + dxp
        tk.tube_path('tail_%d' % i, [(x, ty, zf - 0.01), (x, ty, 0.6), (x + (dxp * 6), ty + 0.04, 0.5), (x + dxp * 6, D - 0.01, 0.42)], 0.005, copper, c, segs=8)
        vx = x + dxp * 6
        tk.cyl('valve_%d' % i, vx, D - 0.05, 0.4, 0.44, 0.012, 0.012, chrome, c, segs=16)
        tk.box('valve_handle_%d' % i, vx - 0.004, D - 0.075, 0.425, vx + 0.004, D - 0.05, 0.432, M('plastic_blue' if i == 0 else 'plastic_red', '#7FA8D8' if i == 0 else '#E58C8C', rough=0.5, paint=0.02), c, bevel=0.002, segs=1)

    K.inside('sink', (bx - bhx + 0.03, by - bhy + 0.03, zb + 0.002), (bx + bhx - 0.03, by + bhy - 0.03, zf - 0.01))
    K.mark('spout', (ax_, ay_, az_ - 0.022))
    K.mark('basin', (bx, by, zb + 0.004))


def kitchen_sink_belfast(tk_):
    m = F._mats()
    c = tk.col('item')
    M = tk.mat
    clay = M('ceramic_fireclay', '#F8F6F1', rough=0.22, paint=0.02)
    brass = M('metal_brass', '#D9B36A', rough=0.5, paint=0.04)
    china = M('ceramic_white', '#F7F7F2', rough=0.3, paint=0.02)
    dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
    steel = M('metal_steel', '#C9CCD2', rough=0.35, paint=0.03)
    pipe = M('plastic_white', '#F4F2EE', rough=0.5, paint=0.02)
    copper = M('metal_copper', '#C98A5E', rough=0.4, paint=0.03)
    W, D, z0, z1 = 0.8, 0.60, 0.1, 0.9
    t = 0.018
    zs0 = 0.67                       # the sink's underside: it sits on bearers inside the cupboard, its front proud
    C.case('case', 0, W, 0, D, z0, z1, m['cabw'], c, t=t, bev=0.004, top=False)
    tk.box('kick', 0.03, 0.03, 0, W - 0.03, D - 0.03, z0, m['dark'], c)
    tk.box('rail_under_sink', t, -0.005, zs0 - 0.05, W - t, 0.02, zs0, m['cabw'], c, bevel=0.004)
    for i, (a, b, hinge) in enumerate(((0.012, W / 2 - 0.006, 'L'), (W / 2 + 0.006, W - 0.012, 'R'))):
        F._shaker('door_%d' % (i + 1), a, b, z0 + 0.02, zs0 - 0.06, hinge, m, c, zs0 - 0.15)
    C.upright('upright', W / 2, 0.0, 0.08, z0 + t, zs0 - 0.05, m['cabw'], c, t=t)
    for x in (t + 0.02, W - t - 0.06):
        tk.box('bearer', x, 0.03, zs0 - 0.04, x + 0.04, D - 0.02, zs0, m['cabw'], c, bevel=0.003)
    K.inside('cupboard_under_sink', (t + 0.004, 0.01, z0 + t), (W - t - 0.004, D - 0.015, zs0 - 0.25))

    # worktop either side of the sink and behind it
    ztop = z1 + 0.04
    sx0, sx1, sy0, sy1 = 0.1, 0.7, -0.035, 0.45
    tk.box('worktop_left', 0, -0.025, z1, sx0, D, ztop, m['honey'], c, bevel=0.01)
    tk.box('worktop_right', sx1, -0.025, z1, W, D, ztop, m['honey'], c, bevel=0.01)
    tk.box('worktop_back', sx0 - 0.005, sy1, z1, sx1 + 0.005, D, ztop, m['honey'], c, bevel=0.01)

    # the sink: thick fireclay walls, softly rounded everywhere, a deep bowl, the front stood proud with a weir line
    cx, cy = (sx0 + sx1) / 2, (sy0 + sy1) / 2
    hx, hy = (sx1 - sx0) / 2 - 0.004, (sy1 - sy0) / 2
    zs1 = ztop + 0.002
    outer = tk.loft('sink', [((cx, cy, zs0), hx - 0.012, hy - 0.012), ((cx, cy, zs0 + 0.012), hx, hy), ((cx, cy, zs1 - 0.012), hx, hy), ((cx, cy, zs1), hx - 0.008, hy - 0.008)],
                    clay, c, n=56, p=9)
    wall = 0.035
    inner = tk.loft('cavity', [((cx, cy, zs0 + 0.04), hx - wall - 0.03, hy - wall - 0.03), ((cx, cy, zs0 + 0.06), hx - wall - 0.005, hy - wall - 0.005),
                               ((cx, cy, zs0 + 0.09), hx - wall, hy - wall), ((cx, cy, zs1 + 0.1), hx - wall, hy - wall)], None, c, n=56, p=8)
    tk.cut(outer, inner)
    zb = zs0 + 0.04
    for x in (cx - 0.12, cx + 0.12):
        tk.box('weir', x - 0.002, sy0 - 0.0012, zs1 - 0.06, x + 0.002, sy0 + 0.004, zs1 - 0.02, M('ceramic_fireclay_line', '#E9E5DC', rough=0.3, paint=0.02), c, bevel=0.001, segs=1)
    _waste(cx, cy, zb, m, c, steel, dark)
    _plug_and_chain((sx1 + 0.025, 0.12, ztop + 0.0005), (cx, cy + hy - wall, zs1 - 0.05), M('rubber_black', '#2A2A2E', rough=0.8, paint=0.02), brass, c)

    # bridge tap in brass on the worktop behind the sink: two pillars with cross-head handles, a bridge, a swan neck
    ty = (sy1 + D) / 2
    for i, x in enumerate((cx - 0.1, cx + 0.1)):
        tk.lathe('pillar_%d' % i, [(0.0, 0.0), (0.026, 0.0), (0.027, 0.005), (0.02, 0.012), (0.016, 0.03), (0.015, 0.08), (0.019, 0.095), (0.019, 0.115), (0.015, 0.125), (0.0, 0.13)],
                 (x, ty, ztop), brass, c, segs=28)
        hz = ztop + 0.13
        tk.lathe('head_%d' % i, [(0.0, 0.0), (0.012, 0.0), (0.011, 0.025), (0.008, 0.032), (0.0, 0.034)], (x, ty, hz), brass, c, segs=20)
        for a in range(4):
            ang = math.radians(45 + 90 * a)
            ex, ey = x + math.cos(ang) * 0.042, ty + math.sin(ang) * 0.042
            tk.rod('arm_%d_%d' % (i, a), (x, ty, hz + 0.018), (ex, ey, hz + 0.024), 0.0045, brass, c, segs=8)
            tk.blob('arm_end_%d_%d' % (i, a), (ex, ey, hz + 0.024), (0.008, 0.008, 0.008), brass, c, segs=10, rings=6)
        tk.blob('button_%d' % i, (x, ty, hz + 0.036), (0.009, 0.009, 0.004), china, c, segs=14, rings=6)
        tk.cyl('button_mark_%d' % i, x, ty, hz + 0.0395, hz + 0.0405, 0.0045, 0.0045, M('paint_tap_blue' if i else 'paint_tap_red', '#5D86C9' if i else '#C95D5D', rough=0.4, paint=0.02), c, segs=12)
    bz = ztop + 0.09
    tk.rod('bridge', (cx - 0.1, ty, bz), (cx + 0.1, ty, bz), 0.011, brass, c, segs=16)
    tk.lathe('bridge_boss', [(0.0, -0.02), (0.017, -0.02), (0.018, 0.0), (0.017, 0.02), (0.0, 0.02)], (cx, ty, bz), brass, c, segs=24, resample=0)
    reach = ty - cy + 0.02
    path = [(cx, ty, bz), (cx, ty, bz + 0.07), (cx, ty - 0.03, bz + 0.15), (cx, ty - reach * 0.5, bz + 0.18), (cx, ty - reach * 0.85, bz + 0.13), (cx, ty - reach, bz + 0.06)]
    K.sweep('spout', path, [0.012, 0.0115, 0.011, 0.0105, 0.01, 0.0095], [0.012, 0.0115, 0.011, 0.0105, 0.01, 0.0095], brass, c, n=20, p=2.0)
    ax_, ay_, az_ = cx, ty - reach, bz + 0.06
    tk.cyl('spout_tip', ax_, ay_, az_ - 0.018, az_ + 0.004, 0.0105, 0.012, brass, c, segs=18)
    tk.cyl('spout_mesh', ax_, ay_, az_ - 0.0195, az_ - 0.0175, 0.0085, 0.0085, dark, c, segs=14)

    # under the sink: waste and trap, the tap tails
    tk.tube_path('waste_pipe', [(cx, cy, zs0 + 0.002), (cx, cy, zs0 - 0.06)], 0.02, pipe, c, segs=16)
    tk.cyl('trap_bottle', cx, cy, zs0 - 0.2, zs0 - 0.05, 0.034, 0.034, pipe, c, segs=24, bevel=0.01)
    tk.tube_path('trap_out', [(cx, cy + 0.03, zs0 - 0.1), (cx, cy + 0.15, zs0 - 0.1), (cx, D - 0.01, zs0 - 0.08)], 0.02, pipe, c, segs=16)
    for i, x in enumerate((cx - 0.1, cx + 0.1)):
        tk.tube_path('tail_%d' % i, [(x, ty, ztop - 0.01), (x, ty, z1 - 0.06), (x, D - 0.02, z1 - 0.12)], 0.005, copper, c, segs=8)

    K.inside('sink', (cx - hx + wall + 0.03, cy - hy + wall + 0.03, zb + 0.002), (cx + hx - wall - 0.03, cy + hy - wall - 0.03, zs1 - 0.01))
    K.mark('spout', (ax_, ay_, az_ - 0.02))
    K.mark('basin', (cx, cy, zb + 0.004))
