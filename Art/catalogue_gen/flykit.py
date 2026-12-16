"""Flying things and pool fittings: a camera drone (body, one propeller, the camera ball), a hot-air balloon (basket,
burner frame, envelope, a far version, the launch pad) and the pool's fittings. Metres, front towards -y, z up.
An item script is three lines:

    import cat_kit as K, flykit
    tk = K.start('drone_body'); flykit.drone_body(tk); K.finish()

The drone's pieces are in the drone's own frame (one metre = one metre) so the game can put them together:
  drone_body      origin at the middle under the feet; marks motor_fl, motor_fr, motor_bl, motor_br (the top of each motor, where
                  a propeller's origin goes) and gimbal (the camera ball's pivot)
  drone_prop      origin on its axis, at the middle of the blades' thickness
  drone_gimbal    origin at the ball's centre, lens towards -y
The balloon's pieces all share one origin: the middle of the basket's footprint on its underside (z = 0; the floor
inside is at 0.12). Pool things: see each function.
"""
import bpy, bmesh, math
from mathutils import Vector
import cat_kit as K
import tk as _tk

tk = _tk
V = Vector
TAU = 2 * math.pi


def _c():
    return tk.col('item')


def M(name, hexcol, rough=0.6, paint=0.04, scale=6, **kw):
    return tk.mat(name, hexcol, rough=rough, paint=paint, scale=scale, **kw)


def mesh(name, bm, mats, c=None, angle=40, recalc=False):
    """A bmesh as an object. Faces keep the material_index they were given. recalc only for closed shapes."""
    if recalc:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (c or _c()).objects.link(ob)
    for m in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(m)
    if angle:
        tk.autosmooth(ob, angle)
    return ob


def sheet(name, rows, mats, c=None, mat_of=None, loop=False, flip=False, angle=40, caps=None):
    """A surface through rows of points (each row a list of Vectors, all the same length). Quad (i,j) runs from row i
    to i+1 and column j to j+1; with rows going up and columns counter-clockwise from above that faces outwards.
    loop: the columns close up. mat_of(i, j) gives the material index. caps: 'both' closes loop ends with a fan."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in r] for r in rows]
    n = len(rows[0])
    for i in range(len(rows) - 1):
        for j in range(n if loop else n - 1):
            j2 = (j + 1) % n
            q = [vs[i][j], vs[i][j2], vs[i + 1][j2], vs[i + 1][j]]
            if flip:
                q.reverse()
            if len(set(q)) < 3:
                continue
            f = bm.faces.new(list(dict.fromkeys(q)))
            f.material_index = mat_of(i, j) if mat_of else 0
            f.smooth = True
    if caps:
        for r, up in ((vs[0], False), (vs[-1], True)):
            ring = list(dict.fromkeys(r))
            if len(ring) > 2:
                f = bm.faces.new(ring if (up != flip) else list(reversed(ring)))
    return mesh(name, bm, mats, c, angle)


def rr_path(A, B, r, d=0.0, step=0.045, corner=8):
    """Points round a rounded rectangle (half sizes A, B, corner radius r) grown by d, counter-clockwise from above,
    starting at the middle of the right side. Returns [(point, outward normal, arc length so far)] and the total length."""
    pts = []
    cs = [(A - r, B - r, 0), (-(A - r), B - r, 90), (-(A - r), -(B - r), 180), (A - r, -(B - r), 270)]
    for k, (cx, cy, a0) in enumerate(cs):
        for i in range(corner + 1):
            a = math.radians(a0 + 90 * i / corner)
            n = V((math.cos(a), math.sin(a), 0))
            pts.append((V((cx, cy, 0)) + n * (r + d), n))
        nx, ny, _ = cs[(k + 1) % 4]
        # straight run to the next corner
        p0 = pts[-1][0]
        a1 = math.radians(cs[(k + 1) % 4][2])
        n1 = V((math.cos(a1), math.sin(a1), 0))
        p1 = V((nx, ny, 0)) + n1 * (r + d)
        L = (p1 - p0).length
        m = int(L / step)
        nn = (pts[-1][1] + n1).normalized() if False else pts[-1][1]
        for i in range(1, m):
            t = i / m
            pts.append((p0.lerp(p1, t), nn))
    # the first corner's first point sits at angle 0, so the list starts at the middle of the right side's top end;
    out = []
    s = 0.0
    for i, (p, n) in enumerate(pts):
        if i:
            s += (p - pts[i - 1][0]).length
        out.append((p, n, s))
    total = s + (pts[0][0] - pts[-1][0]).length
    return out, total


def sweep(name, path, prof, mat, c=None, closed_path=False, flip=True, caps=True, angle=40, up=V((0, 0, 1))):
    """A profile (list of (a, b) pairs in the plane across the path: a along `side`, b along `up`-ish) swept along a
    path of points. The profile is a closed loop, counter-clockwise seen along the path."""
    pts = [V(p) for p in path]
    n = len(pts)
    rows = []
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if (closed_path or i > 0) else p
        b = pts[(i + 1) % n] if (closed_path or i < n - 1) else p
        t = (b - a)
        t.normalize()
        side = t.cross(up)
        if side.length < 1e-4:
            side = t.cross(V((0, 1, 0)))
        side.normalize()
        u = side.cross(t)
        rows.append([p + side * a_ + u * b_ for (a_, b_) in prof])
    if closed_path:
        rows.append(rows[0])
    return sheet(name, rows, mat, c, loop=True, flip=flip, angle=angle, caps='both' if (caps and not closed_path) else None)


def ring_pts(cx, cy, cz, r, n=24, plane='xy'):
    out = []
    for k in range(n):
        a = TAU * k / n
        if plane == 'xy':
            out.append(V((cx + r * math.cos(a), cy + r * math.sin(a), cz)))
        elif plane == 'xz':
            out.append(V((cx + r * math.cos(a), cy, cz + r * math.sin(a))))
        else:
            out.append(V((cx, cy + r * math.cos(a), cz + r * math.sin(a))))
    return out


def circle_prof(r, n=8):
    return [(r * math.cos(TAU * k / n + math.pi / n), r * math.sin(TAU * k / n + math.pi / n)) for k in range(n)]


def join(obs, name):
    return tk.join([o for o in obs if o], name)


# ====================================================================== the drone
DRONE_MOTORS = {'motor_fl': (-0.145, -0.140, 0.108), 'motor_fr': (0.145, -0.140, 0.108),
                'motor_bl': (-0.145, 0.140, 0.108), 'motor_br': (0.145, 0.140, 0.108)}
DRONE_GIMBAL = (0.0, -0.088, 0.046)


def _drone_mats():
    return dict(
        body=M('plastic_drone_body', '#E9E3F1', rough=0.38, paint=0.02),
        accent=M('plastic_drone_accent', '#9FD8C8', rough=0.35, paint=0.02),
        dark=M('plastic_drone_dark', '#3B3848', rough=0.45, paint=0.02),
        metal=M('metal_drone_motor', '#C9CDD6', rough=0.3, paint=0.02),
        rubber=M('rubber_drone_black', '#2B2A31', rough=0.8, paint=0.02),
        glass=M('glass_drone_lens', '#2A3350', rough=0.08, paint=0.0),
        led=M('plastic_drone_led', '#BFFFE9', rough=0.3, paint=0.0, emit='#7CFFD0', emit_strength=2.0),
        red=M('plastic_drone_red', '#E56A7E', rough=0.35, paint=0.0))


def drone_body(tk_):
    m = _drone_mats()
    c = _c()
    parts = []
    # hull: a soft lower shell, the upper shell with its battery bay and the nose
    parts.append(tk.soft('hull', -0.047, -0.100, 0.030, 0.047, 0.100, 0.082, m['body'], c, r=0.022, puff=0.004, cuts=3))
    parts.append(tk.soft('nose', -0.036, -0.112, 0.040, 0.036, -0.070, 0.080, m['body'], c, r=0.02, puff=0.002, cuts=3))
    parts.append(tk.soft('upper', -0.040, -0.060, 0.080, 0.040, 0.092, 0.098, m['body'], c, r=0.014, puff=0.003, cuts=3))
    # battery: a darker slab set into the top with a seam, ribs and the mint tab
    parts.append(tk.box('battery', -0.030, -0.030, 0.092, 0.030, 0.086, 0.104, m['dark'], c, bevel=0.004, segs=2))
    for i in range(6):
        parts.append(tk.box('rib', -0.026, -0.022 + i * 0.012, 0.1035, 0.026, -0.018 + i * 0.012, 0.1055, m['body'], c, bevel=0.0, segs=1))
    parts.append(tk.box('tab', -0.012, 0.086, 0.094, 0.012, 0.094, 0.1, m['accent'], c, bevel=0.002, segs=2))
    # front: two vision sensors, the front light and the sensor strip under the nose
    for sx in (-1, 1):
        parts.append(tk.blob('eye', (sx * 0.022, -0.1135, 0.062), (0.012, 0.004, 0.0075), m['glass'], c, segs=12, rings=6))
        parts.append(tk.blob('eye_rim', (sx * 0.022, -0.1115, 0.062), (0.0145, 0.003, 0.0095), m['dark'], c, segs=12, rings=6))
    parts.append(tk.box('light', -0.012, -0.1165, 0.0725, 0.012, -0.1115, 0.0765, m['led'], c, bevel=0.0012, segs=2))
    parts.append(tk.box('belly_sensor', -0.016, -0.050, 0.0285, 0.016, -0.030, 0.0325, m['dark'], c, bevel=0.002, segs=2))
    parts.append(tk.blob('belly_eye', (0.0, -0.040, 0.0285), (0.007, 0.007, 0.0035), m['glass'], c, segs=10, rings=5))
    # back: vents, a port flap and the status lights
    for i in range(5):
        for sx in (-1, 1):
            parts.append(tk.box('vent', sx * 0.0485 - 0.001, 0.030 + i * 0.012, 0.050, sx * 0.0485 + 0.001, 0.036 + i * 0.012, 0.074, m['dark'], c, bevel=0.0, segs=1))
    parts.append(tk.box('port', -0.012, 0.0985, 0.044, 0.012, 0.1025, 0.056, m['dark'], c, bevel=0.002, segs=2))
    parts.append(tk.box('status', -0.014, 0.0985, 0.066, 0.014, 0.1015, 0.070, m['led'], c, bevel=0.001, segs=1))
    # camera bracket: two cheeks and a bridge holding the ball's pins, with four rubber dampers
    gx, gy, gz = DRONE_GIMBAL
    for sx in (-1, 1):
        parts.append(tk.box('cheek', sx * 0.033 - 0.003, gy - 0.014, gz - 0.016, sx * 0.033 + 0.003, gy + 0.014, 0.080, m['dark'], c, bevel=0.0012, segs=2))
        parts.append(tk.rod('pin', (sx * 0.0275, gy, gz), (sx * 0.0345, gy, gz), 0.004, m['metal'], c, segs=10))
        for dy in (-0.008, 0.008):
            parts.append(tk.blob('damper', (sx * 0.022, gy + dy * 1.5, 0.083), (0.0045, 0.0045, 0.005), m['rubber'], c, segs=8, rings=5))
    parts.append(tk.box('bridge', -0.036, gy - 0.014, 0.076, 0.036, gy + 0.014, 0.084, m['dark'], c, bevel=0.0015, segs=2))
    # arms: a beam from the shoulder hinge out to each motor, a folding knuckle, the motor with its bell
    for name, (mx, my, mz) in DRONE_MOTORS.items():
        sx = 1 if mx > 0 else -1
        sy = -1 if my < 0 else 1
        hx, hy = sx * 0.050, sy * 0.062
        # the beam: wide at the shoulder, slimmer at the motor
        d = V((mx - hx, my - hy, 0)).normalized()
        a = V((hx, hy, 0.068))
        b = V((mx, my, 0.066))
        parts.append(sweep('arm', [a, a.lerp(b, 0.5), b], [(0.013, -0.009), (0.014, 0.006), (0.009, 0.0105), (-0.009, 0.0105), (-0.014, 0.006), (-0.013, -0.009)][::-1],
                           m['body'], c, caps=True, angle=45))
        parts.append(tk.rod('arm_stripe', a.lerp(b, 0.15) + V((0, 0, 0.0108)), a.lerp(b, 0.75) + V((0, 0, 0.0108)), 0.0028, m['accent'], c, segs=6))
        # the knuckle (folding hinge)
        parts.append(tk.cyl('knuckle', hx, hy, 0.052, 0.088, 0.0165, 0.0165, m['dark'], c, segs=16, bevel=0.002))
        parts.append(tk.cyl('knuckle_cap', hx, hy, 0.088, 0.0915, 0.011, 0.011, m['accent'], c, segs=14, bevel=0.0008))
        # motor: stator base, bell with grooves, cap, shaft nut
        parts.append(tk.cyl('mount', mx, my, 0.058, 0.074, 0.0185, 0.0185, m['dark'], c, segs=18, bevel=0.002))
        parts.append(tk.lathe('bell', [(0.0, 0.074), (0.0172, 0.074), (0.0182, 0.079), (0.0172, 0.0865), (0.0182, 0.0895), (0.0172, 0.095),
                                       (0.0182, 0.0985), (0.0165, 0.1045), (0.0095, 0.1075), (0.0, 0.1075)], (mx, my, 0), m['metal'], c, segs=20, resample=1, smooth_angle=50))
        parts.append(tk.cyl('motor_nut', mx, my, 0.1075, 0.1105, 0.0085, 0.0085, m['accent'], c, segs=10, bevel=0.001))
        # light under the arm end: red at the back, mint at the front
        parts.append(tk.blob('arm_led', (mx, my + sy * 0.0, 0.0545), (0.0075, 0.0075, 0.0035), m['led'] if sy < 0 else m['red'], c, segs=10, rings=5))
        # leg: a bent strut from the arm's underside to a rubber foot on the floor
        lx, ly = hx + (mx - hx) * 0.78, hy + (my - hy) * 0.78
        fx, fy = lx + sx * 0.006, ly + sy * 0.004
        parts.append(tk.tube_path('leg', [(lx, ly, 0.060), (lx + sx * 0.002, ly + sy * 0.001, 0.036), (fx, fy, 0.010)], 0.0042, m['dark'], c, segs=6))
        parts.append(tk.blob('foot', (fx, fy, 0.0055), (0.0085, 0.0085, 0.0055), m['rubber'], c, segs=10, rings=6))
        K.mark(name, V((mx, my, mz)))
    K.mark('gimbal', V(DRONE_GIMBAL))
    join(parts, 'drone_body')
    K.centre(0, 0)


def _blade(c, m, sign):
    """One blade along +x: root 0.013, tip 0.115, chord widening then tapering, twisted from 26 to 9 degrees."""
    prof = [(-0.5, 0.0), (-0.22, 0.075), (0.18, 0.055), (0.5, 0.004), (0.22, -0.004), (-0.2, -0.02)]
    rows = []
    N = 12
    for i in range(N + 1):
        t = i / N
        r = 0.013 + 0.102 * t
        chord = 0.019 + 0.012 * math.sin(min(1.0, t * 1.6) * math.pi / 2) - 0.014 * max(0.0, t - 0.55) ** 1.4 * 3.0
        chord = max(chord, 0.008)
        tw = math.radians(26 - 17 * t ** 0.8)
        thick = 0.0055 * (1.15 - 0.55 * t)
        row = []
        for (u, w) in prof:
            uu = u * chord
            ww = w * chord * (thick / 0.0055 * 0.55)
            # twist about the blade's own axis, a shallow sweep back at the tip
            y = uu * math.cos(tw) - ww * math.sin(tw)
            z = uu * math.sin(tw) + ww * math.cos(tw)
            row.append(V((r, y - 0.0016 * t * t * 6 * sign * 0, z)))
        rows.append(row)
    return sheet("blade", rows, m["body_blade"], c, loop=True, flip=True, angle=60, caps="both")


def drone_prop(tk_):
    c = _c()
    m = dict(body_blade=M('plastic_drone_prop', '#F3EEF8', rough=0.35, paint=0.02), tip=M('plastic_drone_proptip', '#9FD8C8', rough=0.35, paint=0.0),
             metal=M('metal_drone_motor', '#C9CDD6', rough=0.3, paint=0.02))
    b1 = _blade(c, m, 1)
    b2 = _blade(c, m, 1)
    for v in b2.data.vertices:
        v.co = V((-v.co.x, -v.co.y, v.co.z))
    b2.data.polygons.foreach_set('use_smooth', [True] * len(b2.data.polygons))
    # the mirrored copy is turned half way round (a rotation), so it keeps its sense
    hub = tk.lathe('hub', [(0.0, -0.0045), (0.0125, -0.0045), (0.0145, -0.0015), (0.0145, 0.0045), (0.0105, 0.0075), (0.0065, 0.0115),
                           (0.0025, 0.0148), (0.0, 0.0152)], (0, 0, 0), m['tip'], c, segs=20, resample=1, smooth_angle=50)
    under = tk.cyl('under', 0, 0, -0.0085, -0.0045, 0.0085, 0.0085, m['metal'], c, segs=14)
    join([b1, b2, hub, under], 'drone_prop')
    K.keep_origin()


def drone_gimbal(tk_):
    c = _c()
    m = _drone_mats()
    ball = tk.lathe('ball', [(0.0, -0.0245), (0.012, -0.0225), (0.0205, -0.0125), (0.0245, 0.0), (0.0205, 0.0125), (0.012, 0.0225), (0.0, 0.0245)],
                    (0, 0, 0), m['dark'], c, segs=22, resample=3, smooth_angle=60)
    parts = [ball]
    # the camera barrel pointing at -y: collar, glass, iris ring
    parts.append(tk.lathe('barrel', [(0.0, -0.019), (0.0155, -0.019), (0.0165, -0.0215), (0.0165, -0.026), (0.0135, -0.0295), (0.0, -0.0295)],
                          (0, 0, 0), m['metal'], c, segs=22, axis='y', resample=1, smooth_angle=50))
    parts.append(tk.blob('glass_dome', (0, -0.0305, 0), (0.0108, 0.0032, 0.0108), m['glass'], c, segs=16, rings=6))
    parts.append(tk.blob('glint', (0.0035, -0.0332, 0.0035), (0.0022, 0.001, 0.0022), m['led'], c, segs=8, rings=4))
    # side pins' sockets (the bracket's pins go in here) and the roll motor's flat on top
    for sx in (-1, 1):
        parts.append(tk.rod('sock', (sx * 0.0225, 0, 0), (sx * 0.0275, 0, 0), 0.0058, m['metal'], c, segs=12))
    parts.append(tk.box('cap', -0.008, 0.012, 0.010, 0.008, 0.021, 0.0225, m['dark'], c, bevel=0.002, segs=2))
    join(parts, 'drone_gimbal')
    K.keep_origin()


def volume(ob):
    """Signed volume of a mesh in cubic metres: positive when its faces point outwards (printed as a check)."""
    me = ob.data
    me.calc_loop_triangles()
    v = 0.0
    for t in me.loop_triangles:
        a, b, c_ = (me.vertices[i].co for i in t.vertices)
        v += a.dot(b.cross(c_)) / 6.0
    return v


def fin(parts, name):
    import os
    if os.environ.get('FLY_PARTS'):
        cnt = {}
        for p in parts:
            cnt[p.name.split('.')[0]] = cnt.get(p.name.split('.')[0], 0) + sum(len(q.vertices) - 2 for q in p.data.polygons)
        print('[fly] parts', sorted(cnt.items(), key=lambda kv: -kv[1])[:12])
    ob = join(parts, name)
    print('[fly] %s volume %.5f m3, %d triangles' % (name, volume(ob), sum(len(p.vertices) - 2 for p in ob.data.polygons)))
    return ob


# ====================================================================== the balloon
BASKET_A, BASKET_B, BASKET_R = 1.0, 0.75, 0.22
BASKET_RIM = 1.10          # top of the leather rim
BASKET_FLOOR = 0.12        # the floor inside
BAL_POST = [(sx * (BASKET_A - BASKET_R + (BASKET_R + 0.025) * 0.7071), sy * (BASKET_B - BASKET_R + (BASKET_R + 0.025) * 0.7071))
            for sx in (-1, 1) for sy in (-1, 1)]
BAL_POST_TOP = 2.10        # where the burner frame sits
BAL_BOTTLES = [(sx * 0.76, sy * 0.51) for sx in (-1, 1) for sy in (-1, 1)]
BAL_BOTTLE_TOP = BASKET_FLOOR + 0.78
BAL_MOUTH_Z = 3.0          # the envelope's hoop


def _balloon_mats():
    return dict(
        wicker=M('wicker_balloon', '#C99A62', rough=0.85, paint=0.1, scale=14),
        wicker_in=M('wicker_balloon_in', '#B88650', rough=0.9, paint=0.08, scale=10),
        leather=M('leather_balloon_rim', '#B9714F', rough=0.5, paint=0.05, scale=16),
        wood=M('wood_balloon_floor', '#9B7550', rough=0.7, paint=0.06, scale=8),
        steel=M('metal_balloon_steel', '#C8CCD4', rough=0.25, paint=0.02),
        brass=M('metal_balloon_brass', '#D8B36A', rough=0.3, paint=0.03),
        bottle=M('metal_balloon_bottle', '#EBD99A', rough=0.4, paint=0.03),
        rope=M('rope_balloon', '#E1CFA6', rough=0.9, paint=0.05, scale=20),
        hose=M('rubber_balloon_hose', '#E0895D', rough=0.6, paint=0.02),
        red=M('plastic_balloon_red', '#D9566A', rough=0.4, paint=0.0),
        dark=M('metal_balloon_dark', '#3C3A47', rough=0.45, paint=0.03))


def _inner_halfwidth(y, A, B, r):
    y = abs(y)
    if y <= B - r:
        return A
    if y >= B:
        return A - r
    return A - r + math.sqrt(max(0.0, r * r - (y - (B - r)) ** 2))


def balloon_basket(tk_):
    c = _c()
    m = _balloon_mats()
    A, B, R = BASKET_A, BASKET_B, BASKET_R
    path, total = rr_path(A, B, R, 0.0, step=0.045, corner=8)
    ncol = max(4, round(total / 0.18))
    P = total / ncol
    top = 1.04
    nrow = 23
    dz = top / nrow
    amp = 0.014
    rows = []
    for i in range(nrow + 1):
        z = i * dz
        row = []
        for (p, n, s) in path:
            w = amp * math.sin(TAU * s / P + math.pi / 4) * math.sin(TAU * z / 0.18 + math.pi / 4)
            row.append(p + n * w + V((0, 0, z)))
        rows.append(row)
    parts = [sheet('wall_out', rows, m['wicker'], c, loop=True, angle=55)]
    # inside: smoother wicker, a few rows
    inn = []
    for z in (BASKET_FLOOR - 0.02, 0.45, 0.8, top):
        inn.append([p - n * 0.04 + V((0, 0, z)) + n * (0.006 * math.sin(TAU * s / P + 0.8)) for (p, n, s) in path])
    parts.append(sheet('wall_in', inn, m['wicker_in'], c, loop=True, flip=True, angle=55))
    # underside ring closing the wall's foot, and the top edge under the rim
    parts.append(sheet('foot', [[p + V((0, 0, 0)) for (p, n, s) in path], [p - n * 0.04 for (p, n, s) in path]], m['wicker'], c, loop=True, flip=True, angle=0))
    # the base block under the floor and the planks on it
    bm = bmesh.new()
    bot = [bm.verts.new(p - n * 0.04) for (p, n, s) in path]
    topv = [bm.verts.new(p - n * 0.04 + V((0, 0, 0.10))) for (p, n, s) in path]
    cb = bm.verts.new((0, 0, 0))
    ct = bm.verts.new((0, 0, 0.10))
    k = len(path)
    for j in range(k):
        j2 = (j + 1) % k
        bm.faces.new((bot[j2], bot[j], cb))
        bm.faces.new((topv[j], topv[j2], ct))
        bm.faces.new((bot[j], bot[j2], topv[j2], topv[j]))
    parts.append(mesh('base', bm, m['wood'], c, angle=0, recalc=True))
    n_pl = 10
    ymax = B - 0.04
    gap = 0.004
    w = (2 * ymax - gap * (n_pl - 1)) / n_pl
    for i in range(n_pl):
        y0 = -ymax + i * (w + gap)
        y1 = y0 + w
        hw = min(_inner_halfwidth(y0, A - 0.04, B - 0.04, R - 0.04), _inner_halfwidth(y1, A - 0.04, B - 0.04, R - 0.04)) - 0.002
        parts.append(tk.box('plank', -hw, y0, 0.10, hw, y1, BASKET_FLOOR, m['wood'], c, bevel=0.003, segs=1))
    # the foot roll of wicker round the bottom, and the padded leather rim with its seam
    pf, _ = rr_path(A, B, R, 0.012, step=0.09, corner=6)
    parts.append(sweep('foot_roll', [p + V((0, 0, 0.05)) for (p, n, s) in pf], circle_prof(0.03, 6), m['wicker'], c, closed_path=True, angle=60))
    pr, _ = rr_path(A, B, R, -0.02, step=0.10, corner=6)
    rim = [(0.066 * math.cos(TAU * k_ / 8), 0.056 * math.sin(TAU * k_ / 8)) for k_ in range(8)]
    parts.append(sweep('rim', [p + V((0, 0, 1.045)) for (p, n, s) in pr], rim, m['leather'], c, closed_path=True, angle=60))
    parts.append(sweep('rim_seam', [p + n * 0.056 + V((0, 0, 1.03)) for (p, n, s) in pr], circle_prof(0.006, 3), m['rope'], c, closed_path=True, angle=60))
    # four uprights at the corners, outside the wicker, with three bands and the top sockets the burner frame sits on
    for (px, py) in BAL_POST:
        parts.append(tk.cyl('post', px, py, 0.04, BAL_POST_TOP, 0.022, 0.022, m['steel'], c, segs=10))
        for zb in (0.30, 0.78, 1.30):
            parts.append(tk.cyl('post_band', px, py, zb, zb + 0.05, 0.030, 0.030, m['leather'], c, segs=10))
        parts.append(tk.cyl('post_head', px, py, BAL_POST_TOP - 0.02, BAL_POST_TOP, 0.034, 0.034, m['dark'], c, segs=10))
    # gas bottles in the four corners, each held by a leather strap, with a brass valve
    for (bx, by) in BAL_BOTTLES:
        z0 = BASKET_FLOOR
        parts.append(tk.lathe('bottle', [(0.0, z0), (0.10, z0), (0.118, z0 + 0.02), (0.13, z0 + 0.07), (0.13, z0 + 0.52), (0.118, z0 + 0.60),
                                         (0.07, z0 + 0.68), (0.036, z0 + 0.71), (0.034, z0 + 0.74), (0.0, z0 + 0.74)], (bx, by, 0), m['bottle'], c, segs=12, resample=1, smooth_angle=50))
        parts.append(tk.cyl('valve', bx, by, z0 + 0.74, z0 + 0.79, 0.024, 0.02, m['brass'], c, segs=10))
        parts.append(tk.cyl('wheel', bx, by, z0 + 0.79, z0 + 0.80, 0.045, 0.045, m['red'], c, segs=12))
        parts.append(tk.rod('outlet', (bx, by, z0 + 0.765), (bx + (0.05 if bx > 0 else -0.05), by + (-0.02 if by < 0 else 0.02), z0 + 0.765), 0.011, m['brass'], c, segs=8))
        parts.append(tk.cyl('collar', bx, by, z0 + 0.60, z0 + 0.62, 0.124, 0.124, m['dark'], c, segs=14))
        parts.append(sweep('strap', [V((bx + 0.133 * math.cos(TAU * k_ / 14), by + 0.133 * math.sin(TAU * k_ / 14), z0 + 0.32)) for k_ in range(14)],
                           [(0.004, 0.025), (-0.004, 0.025), (-0.004, -0.025), (0.004, -0.025)], m['leather'], c, closed_path=True, angle=40))
    # rope handles through the long sides, each on two leather patches
    for sy in (-1, 1):
        for hx in (-0.55, 0.55):
            pts = [(hx - 0.2, sy * 0.752, 0.62), (hx - 0.19, sy * 0.80, 0.70), (hx - 0.12, sy * 0.835, 0.76), (hx + 0.12, sy * 0.835, 0.76),
                   (hx + 0.19, sy * 0.80, 0.70), (hx + 0.2, sy * 0.752, 0.62)]
            parts.append(tk.tube_path('handle', [tuple(p) for p in tk.densify(pts, 3)], 0.017, m['rope'], c, segs=6))
            for ex in (-0.2, 0.2):
                parts.append(tk.box('patch', hx + ex - 0.05, sy * 0.752 - (0.012 if sy > 0 else 0.0) - (0.0), 0.56, hx + ex + 0.05, sy * 0.752 + (0.012 if sy > 0 else 0.0) + 0.0001, 0.68, m['leather'], c, bevel=0.004, segs=1))
    K.mark('floor', V((0, 0, BASKET_FLOOR)))
    K.mark('rim', V((0, -B, BASKET_RIM)))
    for k_, (px, py) in enumerate(BAL_POST):
        K.mark('post_%d' % k_, V((px, py, BAL_POST_TOP)))
    for k_, (bx, by) in enumerate(BAL_BOTTLES):
        K.mark('valve_%d' % k_, V((bx, by, BASKET_FLOOR + 0.80)))
    fin(parts, 'balloon_basket')
    K.keep_origin()


def balloon_burner(tk_):
    c = _c()
    m = _balloon_mats()
    z0 = BAL_POST_TOP
    px, py = BAL_POST[3]
    px, py = abs(px), abs(py)
    parts = []
    # the frame: four square bars between the post heads, corner sockets, a cross bar for each burner
    for sx in (-1, 1):
        parts.append(tk.box('bar_y', sx * px - 0.022, -py, z0, sx * px + 0.022, py, z0 + 0.04, m['steel'], c, bevel=0.004, segs=1))
        parts.append(tk.box('bar_x', -px, sx * py - 0.022, z0, px, sx * py + 0.022, z0 + 0.04, m['steel'], c, bevel=0.004, segs=1))
        for sy in (-1, 1):
            parts.append(tk.cyl('socket', sx * px, sy * py, z0, z0 + 0.09, 0.03, 0.026, m['dark'], c, segs=10))
            parts.append(tk.cyl('socket_cap', sx * px, sy * py, z0 + 0.09, z0 + 0.105, 0.032, 0.032, m['steel'], c, segs=10))
    for bx in (-0.2, 0.2):
        parts.append(tk.box('cross', bx - 0.03, -py, z0 + 0.04, bx + 0.03, py, z0 + 0.075, m['steel'], c, bevel=0.004, segs=1))
    # two burners: base plate, two uprights, the coil, the head with its blast ring, the pilot
    for bx in (-0.2, 0.2):
        base = z0 + 0.075
        parts.append(tk.box('plate', bx - 0.11, -0.11, base, bx + 0.11, 0.11, base + 0.02, m['dark'], c, bevel=0.004, segs=1))
        for dx in (-0.075, 0.075):
            parts.append(tk.rod('stay', (bx + dx, 0.0, base + 0.02), (bx + dx * 0.6, 0.0, base + 0.46), 0.012, m['steel'], c, segs=6))
        pts = []
        for k_ in range(0, 80):
            a = TAU * k_ / 16
            pts.append((bx + 0.052 * math.cos(a), 0.052 * math.sin(a), base + 0.05 + 0.0032 * k_))
        parts.append(tk.tube_path('coil', pts, 0.0105, m['steel'], c, segs=6))
        parts.append(tk.lathe('head', [(0.0, base + 0.02), (0.038, base + 0.02), (0.042, base + 0.30), (0.05, base + 0.40), (0.085, base + 0.52), (0.092, base + 0.55),
                                       (0.078, base + 0.555), (0.04, base + 0.50), (0.0, base + 0.48)], (bx, 0, 0), m['steel'], c, segs=16, resample=1, smooth_angle=50))
        parts.append(tk.lathe('head_ring', [(0.088, base + 0.50), (0.098, base + 0.51), (0.098, base + 0.545), (0.088, base + 0.55)], (bx, 0, 0), m['dark'], c, segs=16, resample=0, closed=True))
        # the blast valve: a body on the front, a red lever, a small whisper valve on the side
        parts.append(tk.blob('valve', (bx, -0.06, base + 0.16), (0.034, 0.034, 0.034), m['brass'], c, segs=10, rings=6))
        parts.append(tk.rod('valve_pipe', (bx, -0.06, base + 0.16), (bx, -0.02, base + 0.12), 0.012, m['brass'], c, segs=6))
        parts.append(tk.rod('lever', (bx, -0.075, base + 0.17), (bx, -0.19, base + 0.30), 0.011, m['steel'], c, segs=6))
        parts.append(tk.blob('lever_grip', (bx, -0.205, base + 0.318), (0.018, 0.026, 0.016), m['red'], c, segs=10, rings=6, rx=45))
        parts.append(tk.rod('whisper', (bx + 0.03, -0.04, base + 0.26), (bx + 0.075, -0.07, base + 0.26), 0.01, m['brass'], c, segs=6))
        parts.append(tk.blob('whisper_knob', (bx + 0.085, -0.075, base + 0.26), (0.016, 0.016, 0.016), m['red'], c, segs=8, rings=5))
        parts.append(tk.rod('pilot', (bx + 0.05, 0.0, base + 0.1), (bx + 0.07, 0.0, base + 0.5), 0.006, m['steel'], c, segs=5))
        # hose from the blast valve down to a bottle (front corners)
        sx = 1 if bx > 0 else -1
        hose = [(bx, -0.06, base + 0.15), (sx * 0.35, -0.22, z0 + 0.04), (sx * 0.62, -0.42, z0 - 0.12), (sx * 0.80, -0.52, 1.6),
                (sx * 0.82, -0.53, 1.2), (sx * 0.78, -0.52, BAL_BOTTLE_TOP + 0.10), (sx * 0.76, -0.51, BAL_BOTTLE_TOP + 0.045)]
        parts.append(tk.tube_path('hose', [tuple(p) for p in tk.densify(hose, 3)], 0.0125, m['hose'], c, segs=6))
        parts.append(tk.rod('hose_end', (sx * 0.76, -0.51, BAL_BOTTLE_TOP + 0.06), (sx * 0.76, -0.51, BAL_BOTTLE_TOP + 0.03), 0.02, m['brass'], c, segs=8))
    K.mark('frame_ne', V((px, py, z0 + 0.04)))
    K.mark('frame_nw', V((-px, py, z0 + 0.04)))
    K.mark('frame_se', V((px, -py, z0 + 0.04)))
    K.mark('frame_sw', V((-px, -py, z0 + 0.04)))
    K.mark('burner_head', V((0.2, 0.0, z0 + 0.075 + 0.55)))
    fin(parts, 'balloon_burner')
    K.keep_origin()


ENV_PROFILE = [(0.0, 1.30), (0.7, 1.45), (1.5, 1.85), (2.8, 3.4), (4.2, 5.2), (5.8, 6.6), (7.4, 7.35), (8.8, 7.5), (10.2, 7.2),
               (11.6, 6.45), (13.0, 5.3), (14.3, 3.9), (15.4, 2.4), (16.2, 1.3), (16.8, 0.75)]
ENV_GORES = 24
ENV_BAND = (8.0, 9.4)       # a third colour band round the belly


def _env_rows(prof, resample):
    d = tk.densify(prof, resample)
    return [(h, r) for (h, r) in d]


def _env_mat(h0, h1, g):
    hm = (h0 + h1) / 2
    if hm < 1.55 or hm > 15.2 or ENV_BAND[0] < hm < ENV_BAND[1]:
        return 2
    return g % 2


def balloon_envelope(tk_):
    c = _c()
    a_ = M('balloon_a', '#F29AA8', rough=0.75, paint=0.03, scale=4)
    b_ = M('balloon_b', '#FFE29A', rough=0.75, paint=0.03, scale=4)
    c_ = M('balloon_c', '#8FCBE8', rough=0.75, paint=0.03, scale=4)
    tape = M('fabric_balloon_tape', '#FBF4E4', rough=0.8, paint=0.02)
    steel = M('metal_balloon_steel', '#C8CCD4', rough=0.25, paint=0.02)
    rope = M('rope_balloon', '#E1CFA6', rough=0.9, paint=0.05, scale=20)
    z0 = BAL_MOUTH_Z
    rows_h = _env_rows(ENV_PROFILE, 2)
    G = ENV_GORES
    K3 = 3                                  # columns per gore
    sprof = [0.0, 0.88, 0.88, 0.0]          # how far each column stands out between two tapes (a share of the full bulge)

    def scoop(phi):                          # the mouth's edge is lowest at the front (-y) and higher at the back
        return 0.3 * (1.0 + math.sin(phi))

    def pt(h, r, phi, bulge, lift=0.0):
        rr_ = r * (1 + 0.024 * bulge) + lift
        return V((rr_ * math.cos(phi), rr_ * math.sin(phi), z0 + h))

    outer = []
    for i, (h, r) in enumerate(rows_h):
        row = []
        for g in range(G):
            for k_ in range(K3):
                phi = TAU * (g + k_ / K3) / G
                p = pt(h, r, phi, sprof[k_])
                if i == 0:
                    p.z = z0 + scoop(phi)
                row.append(p)
        outer.append(row)
    parts = [sheet('gores', outer, [a_, b_, c_], c, mat_of=lambda i, j: _env_mat(rows_h[i][0], rows_h[i + 1][0], j // K3), loop=True, angle=50)]
    # the inside: every other row, two columns a gore, a little in from the outside so both faces show
    sub = list(range(0, len(rows_h), 2))
    if sub[-1] != len(rows_h) - 1:
        sub.append(len(rows_h) - 1)
    inner = []
    for i in sub:
        h, r = rows_h[i]
        row = []
        for g in range(G):
            for k_, sv in enumerate((0.0, 0.5)):
                phi = TAU * (g + k_ / 2) / G
                p = pt(h, r, phi, sv, -0.02)
                if i == 0:
                    p.z = z0 + scoop(phi)
                row.append(p)
        inner.append(row)
    parts.append(sheet('gores_in', inner, [a_, b_, c_], c, flip=True, loop=True, angle=50,
                       mat_of=lambda i, j: _env_mat(rows_h[sub[i]][0], rows_h[sub[i + 1]][0], j // 2)))
    # load tapes up every gore line (every second row, standing a little proud), and three bands round
    for g in range(G):
        phi = TAU * g / G
        tg = V((-math.sin(phi), math.cos(phi), 0))
        rr_rows = []
        for i in range(0, len(rows_h), 2):
            h, r = rows_h[i]
            q = outer[i][g * K3]
            rad = V((math.cos(phi), math.sin(phi), 0))
            w = 0.045 if r > 1.0 else 0.03
            rr_rows.append([q + rad * 0.007 - tg * w, q + rad * 0.007 + tg * w])
        parts.append(sheet('tape', rr_rows, tape, c, angle=0))
    for hi in (4, 12, 20):
        if hi >= len(rows_h) - 1:
            continue
        row_lo = [outer[hi - 1][j].lerp(outer[hi][j], 0.55) for j in range(len(outer[0]))]
        row_hi = [outer[hi][j].lerp(outer[hi + 1][j], 0.45) for j in range(len(outer[0]))]
        n_ = len(row_lo)
        for rowp in (row_lo, row_hi):
            for j in range(n_):
                rad = V((rowp[j].x, rowp[j].y, 0)).normalized()
                rowp[j] = rowp[j] + rad * 0.007
        parts.append(sheet('band', [row_lo, row_hi], tape, c, loop=True, angle=0))
    # crown: the ring and the parachute-vent disc over it
    top_h, top_r = rows_h[-1]
    crown = [V((top_r * math.cos(TAU * k_ / 24), top_r * math.sin(TAU * k_ / 24), z0 + top_h)) for k_ in range(24)]
    parts.append(sweep('crown_ring', crown, circle_prof(0.03, 6), steel, c, closed_path=True, angle=60))
    dome = [[V((0, 0, z0 + top_h + 0.12))] * 1]
    bm = bmesh.new()
    ctr = bm.verts.new((0, 0, z0 + top_h + 0.10))
    rim = [bm.verts.new((0.72 * math.cos(TAU * k_ / 24), 0.72 * math.sin(TAU * k_ / 24), z0 + top_h + 0.01)) for k_ in range(24)]
    for k_ in range(24):
        f = bm.faces.new((rim[k_], rim[(k_ + 1) % 24], ctr))
        f.material_index = 0
    parts.append(mesh('vent', bm, [c_], c, angle=0))
    parts[-1].data.polygons.foreach_set('use_smooth', [True] * len(parts[-1].data.polygons))
    # the mouth: a steel hoop at the edge of the skirt, and ropes (two a corner) down to the burner frame
    hoop = [V((1.30 * math.cos(TAU * k_ / 32), 1.30 * math.sin(TAU * k_ / 32), z0 + 0.0 + 0.0)) for k_ in range(32)]
    parts.append(sweep('hoop', hoop, circle_prof(0.02, 6), steel, c, closed_path=True, angle=60))
    z_frame = BAL_POST_TOP + 0.04
    for (fx, fy) in BAL_POST:
        ang = math.atan2(fy, fx)
        for da in (-0.2, 0.2):
            a = ang + da
            top_p = V((1.30 * math.cos(a), 1.30 * math.sin(a), z0))
            parts.append(tk.rod('rope', V((fx, fy, z_frame)), top_p, 0.012, rope, c, segs=6))
    K.mark('mouth', V((0, 0, z0)))
    K.mark('crown', V((0, 0, z0 + top_h)))
    fin(parts, 'balloon_envelope')
    K.keep_origin()


def balloon_envelope_far(tk_):
    c = _c()
    a_ = M('balloon_a', '#F29AA8', rough=0.75, paint=0.03, scale=4)
    b_ = M('balloon_b', '#FFE29A', rough=0.75, paint=0.03, scale=4)
    c_ = M('balloon_c', '#8FCBE8', rough=0.75, paint=0.03, scale=4)
    z0 = BAL_MOUTH_Z
    keep = [0, 1.5, 4.2, 7.4, 8.8, 11.6, 14.3, 16.8]
    prof = [(h, r) for (h, r) in ENV_PROFILE if h in keep]
    G = ENV_GORES
    rows = []
    for (h, r) in prof:
        rows.append([V((r * (1.012 if h > 1 else 1.0) * math.cos(TAU * g / G), r * (1.012 if h > 1 else 1.0) * math.sin(TAU * g / G), z0 + h)) for g in range(G)])
    s = sheet('far', rows, [a_, b_, c_], c, mat_of=lambda i, j: _env_mat(prof[i][0], prof[i + 1][0], j), loop=True, angle=50)
    bm = bmesh.new()
    ctr = bm.verts.new((0, 0, z0 + prof[-1][0] + 0.05))
    rim = [bm.verts.new((prof[-1][1] * math.cos(TAU * k_ / G), prof[-1][1] * math.sin(TAU * k_ / G), z0 + prof[-1][0])) for k_ in range(G)]
    for k_ in range(G):
        bm.faces.new((rim[k_], rim[(k_ + 1) % G], ctr)).material_index = 2
    cap = mesh('cap', bm, [a_, b_, c_], c, angle=0)
    fin([s, cap], 'balloon_envelope_far')
    K.keep_origin()


def balloon_pegs(tk_):
    c = _c()
    mat = M('fabric_balloon_mat', '#E8D9B5', rough=0.9, paint=0.05, scale=6)
    ring_a = M('fabric_balloon_mat_a', '#F29AA8', rough=0.9, paint=0.03, scale=6)
    ring_b = M('fabric_balloon_mat_b', '#8FCBE8', rough=0.9, paint=0.03, scale=6)
    steel = M('metal_balloon_steel', '#C8CCD4', rough=0.25, paint=0.02)
    rope = M('rope_balloon', '#E1CFA6', rough=0.9, paint=0.05, scale=20)
    dark = M('metal_balloon_dark', '#3C3A47', rough=0.45, paint=0.03)
    parts = []
    # the mat: a round canvas disc with a rolled edge and two painted rings
    parts.append(tk.lathe('mat', [(0.0, 0.0), (2.40, 0.0), (2.40, 0.014), (0.0, 0.014)], (0, 0, 0), mat, c, segs=48, resample=0, smooth_angle=20))
    parts.append(sweep('welt', [V((2.40 * math.cos(TAU * k_ / 48), 2.40 * math.sin(TAU * k_ / 48), 0.012)) for k_ in range(48)], circle_prof(0.022, 6), rope, c, closed_path=True, angle=60))
    for (r0, r1, mt) in ((1.55, 1.75, ring_a), (2.00, 2.12, ring_b), (0.0, 0.40, ring_a)):
        rows = [[V((r0 * math.cos(TAU * k_ / 48), r0 * math.sin(TAU * k_ / 48), 0.0155)) for k_ in range(48)],
                [V((r1 * math.cos(TAU * k_ / 48), r1 * math.sin(TAU * k_ / 48), 0.0155)) for k_ in range(48)]]
        parts.append(sheet('stripe', rows, mt, c, loop=True, flip=True, angle=0))
    # eight pegs round the outside, each with an eye ring and a short rope tied on that lies back over the mat's edge
    for k_ in range(8):
        a = TAU * (k_ + 0.5) / 8
        px, py = 2.95 * math.cos(a), 2.95 * math.sin(a)
        parts.append(tk.cyl('peg', px, py, 0.0, 0.065, 0.011, 0.016, steel, c, segs=8))
        parts.append(tk.lathe('peg_head', [(0.0, 0.065), (0.022, 0.065), (0.022, 0.078), (0.0, 0.078)], (px, py, 0), dark, c, segs=10, resample=0))
        parts.append(tk.tube_path('peg_eye',
                                  [V((px + 0.03 * math.cos(TAU * j / 10) * -math.sin(a), py + 0.03 * math.cos(TAU * j / 10) * math.cos(a), 0.092 + 0.03 * math.sin(TAU * j / 10))) for j in range(10)],
                                  0.005, steel, c, segs=5, closed=True))
        end = V((2.1 * math.cos(a), 2.1 * math.sin(a), 0.03))
        parts.append(tk.tube_path('tether', [tuple(p) for p in tk.densify([(px, py, 0.09), (px * 0.93, py * 0.93, 0.05), (end.x * 1.12, end.y * 1.12, 0.03), (end.x, end.y, 0.03)], 3)], 0.011, rope, c, segs=5))
    # three coils of rope on the mat, flat spirals
    for (cx, cy, turns) in ((-0.9, 0.5, 3.2), (0.6, -0.7, 2.6), (0.9, 0.9, 2.2)):
        pts = []
        n_ = int(turns * 20)
        for j in range(n_):
            t = j / n_
            ang = TAU * turns * t
            rad = 0.10 + 0.20 * t
            pts.append((cx + rad * math.cos(ang), cy + rad * math.sin(ang), 0.030 + 0.012 * (1 - t) * 0))
        parts.append(tk.tube_path('coil', pts, 0.014, rope, c, segs=6))
    fin(parts, 'balloon_pegs')
    K.centre(0, 0)
