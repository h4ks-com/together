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


# ====================================================================== the pool
def _pool_mats():
    return dict(
        chrome=M('metal_pool_chrome', '#DFE4EC', rough=0.14, paint=0.02),
        white=M('paint_pool_white', '#F4F1EA', rough=0.4, paint=0.03),
        dark=M('rubber_pool_dark', '#34333F', rough=0.7, paint=0.02),
        grip=M('plastic_pool_grip', '#8FD6C4', rough=0.6, paint=0.03),
        tile=M('ceramic_pool_tile', '#9FD9E6', rough=0.3, paint=0.04, scale=10),
        grout=M('ceramic_pool_grout', '#DDE6E8', rough=0.8, paint=0.02),
        blue=M('plastic_pool_blue', '#8CC9EA', rough=0.3, paint=0.03),
        pink=M('plastic_pool_pink', '#F59DB1', rough=0.35, paint=0.02),
        cream=M('fabric_pool_cream', '#F6EAD2', rough=0.8, paint=0.04, scale=14),
        yellow=M('plastic_pool_yellow', '#FFD97A', rough=0.35, paint=0.02),
        wood=M('wood_pool_deck', '#C99D66', rough=0.7, paint=0.05, scale=8),
        glass=M('glass_pool_lens', '#FFF6D9', rough=0.1, paint=0.0, emit='#FFF0C0', emit_strength=3.0))


def _pts(l, n=3):
    return [tuple(p) for p in tk.densify(l, n)]


def pool_ladder(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    rail = [(-0.03, -1.05), (-0.20, -1.10), (-0.22, -0.95), (-0.22, 0.55), (-0.18, 0.80), (-0.02, 0.93), (0.16, 0.87), (0.30, 0.68), (0.34, 0.32), (0.34, 0.03)]
    for sx in (-1, 1):
        x = sx * 0.25
        parts.append(tk.tube_path('rail', _pts([(x, y, z) for (y, z) in rail], 4), 0.0185, m['chrome'], c, segs=10))
        # the wall bracket at the foot and the flange where the rail meets the deck
        parts.append(tk.cyl('flange', x, 0.34, 0.0, 0.014, 0.05, 0.05, m['chrome'], c, segs=14, bevel=0.003))
        parts.append(tk.cyl('flange_cap', x, 0.34, 0.014, 0.034, 0.03, 0.025, m['chrome'], c, segs=12))
        parts.append(tk.box('bracket', x - 0.03, -0.02, -1.14, x + 0.03, 0.0, -0.98, m['chrome'], c, bevel=0.004, segs=1))
        parts.append(tk.box('bracket_top', x - 0.03, -0.04, 0.0, x + 0.03, -0.0, 0.07, m['chrome'], c, bevel=0.004, segs=1))
        parts.append(tk.rod('wall_arm', (x, -0.01, -1.06), (x, -0.20, -1.09), 0.012, m['chrome'], c, segs=8))
    # treads: three, white plastic with grip ribs, held between the rails by brackets
    for z in (-0.38, -0.72, -1.02):
        parts.append(tk.box('tread', -0.236, -0.31, z, 0.236, -0.15, z + 0.03, m['white'], c, bevel=0.007, segs=1))
        for k_ in range(5):
            parts.append(tk.box('rib', -0.215, -0.29 + k_ * 0.03, z + 0.03, 0.215, -0.275 + k_ * 0.03, z + 0.036, m['grip'], c, bevel=0.0, segs=1))
        for sx in (-1, 1):
            parts.append(tk.box('tread_bracket', sx * 0.25 - 0.012, -0.25, z - 0.02, sx * 0.25 + 0.012, -0.19, z + 0.03, m['chrome'], c, bevel=0.003, segs=1))
    # handrail grips: two rubber sleeves on the arch
    for sx in (-1, 1):
        parts.append(tk.tube_path('grip', _pts([(sx * 0.25, -0.12, 0.88), (sx * 0.25, 0.0, 0.92), (sx * 0.25, 0.16, 0.87)], 4), 0.0235, m['grip'], c, segs=10))
    fin(parts, 'pool_ladder')
    K.keep_origin()


def pool_board(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    # base plinth on the deck
    parts.append(tk.box('plinth', -0.46, 0.05, 0.0, 0.46, 1.25, 0.04, m['white'], c, bevel=0.01, segs=2))
    for sx in (-1, 1):
        for y in (0.12, 1.18):
            parts.append(tk.cyl('bolt', sx * 0.40, y, 0.04, 0.052, 0.018, 0.018, m['chrome'], c, segs=8))
    # the board: a long soft rounded slab, rising a little to the tip; the hinge end rests at 0.80
    def zc(y):                      # centre line of the board
        t = max(0.0, -y) / 1.6
        return 0.7675 + 0.05 * t * t
    ys = [1.0, 0.7, 0.4, 0.1, -0.3, -0.7, -1.1, -1.4, -1.6]
    path = [(0, y, zc(y)) for y in ys]
    prof = []
    hw, hh, rr = 0.25, 0.0325, 0.02
    for corner, (cx, cz, a0) in enumerate(((hw - rr, hh - rr, 0), (-(hw - rr), hh - rr, 90), (-(hw - rr), -(hh - rr), 180), (hw - rr, -(hh - rr), 270))):
        for k_ in range(4):
            a = math.radians(a0 + 90 * k_ / 3)
            prof.append((cx + rr * math.cos(a), cz + rr * math.sin(a)))
    parts.append(sweep('board', _pts(path, 3), prof, m['white'], c, caps=True, angle=40))
    # non-slip top: thin ribs across, and a coloured tip pad
    for k_ in range(46):
        y = 0.92 - k_ * 0.055
        parts.append(tk.box('grip', -0.215, y - 0.012, zc(y) + hh - 0.002, 0.215, y + 0.012, zc(y) + hh + 0.004, m['grip'], c, bevel=0.0, segs=1))
    # hinge: two cheek plates and a pin at the back; the fulcrum: two A-frame legs and a wheel the board rides on
    for sx in (-1, 1):
        parts.append(tk.box('cheek', sx * 0.21 - 0.012, 0.80, 0.50, sx * 0.21 + 0.012, 1.02, 0.745, m['chrome'], c, bevel=0.004, segs=1))
        parts.append(tk.rod('hinge_pin', (sx * 0.17, 0.92, 0.71), (sx * 0.25, 0.92, 0.71), 0.016, m['chrome'], c, segs=10))
        parts.append(tk.rod('hinge_post', (sx * 0.21, 0.92, 0.04), (sx * 0.21, 0.92, 0.56), 0.03, m['chrome'], c, segs=10))
        parts.append(tk.rod('leg_f', (sx * 0.34, 0.45, 0.04), (sx * 0.30, 0.05, 0.62), 0.028, m['chrome'], c, segs=10))
        parts.append(tk.rod('leg_b', (sx * 0.34, 0.75, 0.04), (sx * 0.30, 0.05, 0.62), 0.028, m['chrome'], c, segs=10))
        parts.append(tk.rod('slide', (sx * 0.30, -0.55, 0.64), (sx * 0.30, 0.50, 0.64), 0.016, m['chrome'], c, segs=8))
        parts.append(tk.cyl('foot', sx * 0.34, 0.60, 0.0, 0.04, 0.05, 0.05, m['white'], c, segs=10))
    wheel = tk.lathe('fulcrum', [(0.0, -0.34), (0.045, -0.34), (0.06, -0.30), (0.06, 0.30), (0.045, 0.34), (0.0, 0.34)], (0, 0.05, 0.685), m['dark'], c, segs=16, axis='x', resample=0)
    parts.append(wheel)
    parts.append(tk.rod('axle', (-0.36, 0.05, 0.685), (0.36, 0.05, 0.685), 0.018, m['chrome'], c, segs=8))
    parts.append(tk.rod('stay', (-0.34, 0.45, 0.04), (0.34, 0.45, 0.04), 0.0, m['chrome'], c, segs=3)) if False else None
    # cross braces between the legs and a hand wheel for the fulcrum
    parts.append(tk.rod('brace', (-0.33, 0.45, 0.30), (0.33, 0.45, 0.30), 0.016, m['chrome'], c, segs=8))
    parts.append(tk.rod('brace2', (-0.31, 0.75, 0.30), (0.31, 0.75, 0.30), 0.016, m['chrome'], c, segs=8))
    parts.append(tk.cyl('hand_wheel', 0.0, 0.32, 0.64, 0.66, 0.045, 0.045, m['grip'], c, segs=14, bevel=0.004))
    fin([p for p in parts if p], 'pool_board')
    K.centre(0, 0)


def pool_slide(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    # chute centre line (x, y, z): from the platform lip out over the water, bending to the right, flattening out
    cl = [(0.0, 0.35, 2.00), (0.0, -0.10, 1.99), (0.04, -0.60, 1.88), (0.12, -1.10, 1.58), (0.22, -1.60, 1.15), (0.30, -2.10, 0.78),
          (0.33, -2.60, 0.52), (0.31, -3.05, 0.40), (0.29, -3.45, 0.37)]
    W, D = 0.30, 0.13
    prof = [(-W, 0.06), (-W, 0.0)]
    for k_ in range(1, 8):
        a = math.pi + math.pi * k_ / 8
        prof.append((W * math.cos(a), D * math.sin(a)))
    prof += [(W, 0.0), (W, 0.06), (W - 0.014, 0.06)]
    for k_ in range(7, 0, -1):
        a = math.pi + math.pi * k_ / 8
        prof.append(((W - 0.014) * math.cos(a), (D - 0.014) * math.sin(a)))
    prof += [(-(W - 0.014), 0.0), (-(W - 0.014), 0.06)]
    parts.append(sweep('chute', _pts(cl, 4), prof, m['blue'], c, caps=True, angle=50))
    # the rim: a rolled white edge along both sides
    for sx in (-1, 1):
        edge = [(x + sx * (W + 0.004), y, z + 0.06) for (x, y, z) in _pts(cl, 4)]
        parts.append(tk.tube_path('edge', edge, 0.012, m['white'], c, segs=6))
    # platform with rails and the legs
    parts.append(tk.box('deck', -0.50, 0.15, 1.92, 0.50, 1.00, 2.0, m['grip'], c, bevel=0.006, segs=1))
    for sx in (-1, 1):
        for y in (0.22, 0.92):
            parts.append(tk.rod('leg', (sx * 0.45, y, 0.0), (sx * 0.45, y, 1.93), 0.035, m['chrome'], c, segs=10))
            parts.append(tk.cyl('foot', sx * 0.45, y, 0.0, 0.025, 0.07, 0.07, m['white'], c, segs=10))
        parts.append(tk.rod('rail_top', (sx * 0.45, 0.22, 2.62), (sx * 0.45, 0.92, 2.62), 0.022, m['chrome'], c, segs=8))
        parts.append(tk.rod('rail_post_f', (sx * 0.45, 0.22, 2.0), (sx * 0.45, 0.22, 2.62), 0.02, m['chrome'], c, segs=8))
        parts.append(tk.rod('rail_post_b', (sx * 0.45, 0.92, 2.0), (sx * 0.45, 0.92, 2.62), 0.02, m['chrome'], c, segs=8))
        parts.append(tk.rod('rail_mid', (sx * 0.45, 0.22, 2.30), (sx * 0.45, 0.92, 2.30), 0.016, m['chrome'], c, segs=8))
        parts.append(tk.rod('brace_a', (sx * 0.45, 0.22, 0.9), (sx * 0.45, 0.92, 1.5), 0.016, m['chrome'], c, segs=6))
    parts.append(tk.rod('cross_a', (-0.45, 0.22, 1.0), (0.45, 0.22, 1.0), 0.018, m['chrome'], c, segs=8))
    parts.append(tk.rod('cross_b', (-0.45, 0.92, 1.0), (0.45, 0.92, 1.0), 0.018, m['chrome'], c, segs=8))
    parts.append(tk.rod('back_rail', (-0.45, 0.95, 2.45), (0.45, 0.95, 2.45), 0.018, m['chrome'], c, segs=8))
    # braces from the platform legs out under the chute
    for sx in (-1, 1):
        parts.append(tk.tube_path('under', _pts([(sx * 0.40, 0.25, 1.30), (sx * 0.38, -0.5, 1.5), (sx * 0.34, -1.2, 1.48)], 4), 0.02, m['chrome'], c, segs=8))
    # ladder on the back: rails, rungs, and the grab handles
    for sx in (-1, 1):
        parts.append(tk.rod('ladder_rail', (sx * 0.27, 1.45, 0.0), (sx * 0.27, 1.05, 2.0), 0.025, m['chrome'], c, segs=10))
        parts.append(tk.rod('handle', (sx * 0.27, 1.07, 2.0), (sx * 0.27, 1.03, 2.62), 0.02, m['chrome'], c, segs=8))
        parts.append(tk.cyl('ladder_foot', sx * 0.27, 1.45, 0.0, 0.02, 0.05, 0.05, m['white'], c, segs=8))
    for k_ in range(8):
        t = (k_ + 0.6) / 8.6
        y = 1.45 - 0.40 * t
        parts.append(tk.box('rung', -0.27, y - 0.045, 2.0 * t - 0.012, 0.27, y + 0.045, 2.0 * t + 0.014, m['grip'], c, bevel=0.005, segs=1))
    # splash pad: a flat mat under the exit
    fin(parts, 'pool_slide')
    K.centre(0, 0)


def _lens_lathe(prof, axis_pos, mat, c, segs=24):
    return tk.lathe('ring', prof, axis_pos, mat, c, segs=segs, axis='y', resample=1, smooth_angle=45)


def pool_light(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    # the wall is the plane y = 0; the lamp stands out to -y
    parts.append(_lens_lathe([(0.0, -0.004), (0.12, -0.004), (0.12, -0.016), (0.112, -0.020), (0.0, -0.020)], (0, 0, 0), m['chrome'], c))
    parts.append(_lens_lathe([(0.108, -0.018), (0.108, -0.050), (0.098, -0.056), (0.092, -0.056), (0.092, -0.026)], (0, 0, 0), m['chrome'], c))
    parts.append(tk.lathe('lens', [(0.0, -0.062), (0.040, -0.0605), (0.075, -0.054), (0.090, -0.045), (0.090, -0.025), (0.0, -0.025)], (0, 0, 0), m['glass'], c, segs=24, axis='y', resample=1, smooth_angle=45))
    for k_ in range(6):
        a = TAU * k_ / 6 + 0.3
        x, z = 0.1 * math.cos(a), 0.1 * math.sin(a)
        parts.append(tk.rod('screw', (x, -0.016, z), (x, -0.025, z), 0.0045, m['dark'], c, segs=6))
    parts.append(tk.cyl('gland', 0.0, 0.0, 0.1, 0.132, 0.016, 0.016, m['dark'], c, segs=10))
    parts.append(tk.box('gland_nut', -0.02, -0.02, 0.092, 0.02, 0.02, 0.104, m['chrome'], c, bevel=0.003, segs=1))
    fin(parts, 'pool_light')
    K.keep_origin()


def pool_lounger(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    fr, cu, st = m['white'], m['cream'], m['blue']
    zr = 0.30
    rake = math.radians(28)
    bl = 0.80
    top_y, top_z = 0.20 + bl * math.cos(rake), zr + bl * math.sin(rake)
    for sx in (-1, 1):
        x = sx * 0.29
        parts.append(tk.tube_path('rail', _pts([(x, -1.0, zr + 0.02), (x, -0.9, zr), (x, 0.2, zr), (x, 0.2 + 0.05, zr + 0.01), (x, top_y, top_z), (x, top_y + 0.01, top_z + 0.01)], 3), 0.017, fr, c, segs=8))
        parts.append(tk.tube_path('leg_f', _pts([(x, -0.93, zr), (x * 1.08, -0.97, 0.14), (x * 1.1, -1.0, 0.0)], 3), 0.016, fr, c, segs=8))
        parts.append(tk.tube_path('leg_m', _pts([(x, 0.2, zr), (x * 1.08, 0.24, 0.14), (x * 1.1, 0.26, 0.0)], 3), 0.016, fr, c, segs=8))
        p0 = V((x, 0.2 + 0.55 * math.cos(rake), zr + 0.55 * math.sin(rake)))
        parts.append(tk.tube_path('stay', _pts([tuple(p0), (x * 1.04, 0.95, 0.30), (x * 1.1, 1.05, 0.0)], 3), 0.014, fr, c, segs=8))
        parts.append(tk.cyl('foot_f', x * 1.1, -1.0, 0.0, 0.014, 0.03, 0.03, m['dark'], c, segs=8))
        parts.append(tk.cyl('foot_m', x * 1.1, 0.26, 0.0, 0.014, 0.03, 0.03, m['dark'], c, segs=8))
        parts.append(tk.cyl('foot_b', x * 1.1, 1.05, 0.0, 0.014, 0.03, 0.03, m['dark'], c, segs=8))
        # two small wheels at the foot end
        parts.append(tk.lathe('wheel', [(0.0, -0.012), (0.04, -0.012), (0.044, 0.0), (0.04, 0.012), (0.0, 0.012)], (x * 1.12 + sx * 0.012, -0.88, 0.044), m['dark'], c, segs=12, axis='x', resample=0))
    parts.append(tk.rod('cross_f', (-0.29, -0.96, zr), (0.29, -0.96, zr), 0.014, fr, c, segs=8))
    parts.append(tk.rod('cross_m', (-0.29, 0.2, zr), (0.29, 0.2, zr), 0.014, fr, c, segs=8))
    parts.append(tk.rod('cross_b', (-0.29 * 1.1, 1.05, 0.04), (0.29 * 1.1, 1.05, 0.04), 0.014, fr, c, segs=8))
    parts.append(tk.rod('cross_top', (-0.29, top_y + 0.01, top_z + 0.01), (0.29, top_y + 0.01, top_z + 0.01), 0.014, fr, c, segs=8))
    # seat cushion (three sections) and the tilted back cushion with a rolled head pillow
    for i, (y0, y1) in enumerate(((-0.99, -0.34), (-0.33, 0.22))):
        parts.append(tk.soft('seat', -0.31, y0, zr + 0.018, 0.31, y1, zr + 0.088, st if i == 0 else cu, c, r=0.03, puff=0.012, cuts=4))
    back = tk.soft('back', -0.31, 0.215, zr + 0.018, 0.31, 0.215 + bl + 0.04, zr + 0.088, cu, c, r=0.03, puff=0.012, cuts=4)
    tk.rot(back, rx=-math.degrees(rake), pivot=(0, 0.2, zr))
    parts.append(back)
    pil = tk.soft('pillow', -0.26, 0.0, 0.0, 0.26, 0.26, 0.11, st, c, r=0.045, puff=0.02, cuts=4)
    parts.append(pil)
    for v in pil.data.vertices:
        v.co = V((v.co.x, v.co.y + top_y - 0.12, v.co.z + top_z + 0.01))
    pil.data.update()
    fin(parts, 'pool_lounger')
    K.centre(0, 0)


def torus_mesh(name, R, r, nmaj, nmin, mats, rfun=None, mat_of=None, z0=None, c=None):
    bm = bmesh.new()
    vs = []
    for i in range(nmaj):
        th = TAU * i / nmaj
        f = rfun(th) if rfun else 1.0
        row = []
        for j in range(nmin):
            ph = TAU * j / nmin
            rr_ = R + r * f * math.cos(ph)
            row.append(bm.verts.new((rr_ * math.cos(th), rr_ * math.sin(th), (z0 if z0 is not None else r) + r * f * math.sin(ph) * (0.82 if math.sin(ph) < 0 else 1.0))))
        vs.append(row)
    for i in range(nmaj):
        for j in range(nmin):
            f = bm.faces.new((vs[i][j], vs[(i + 1) % nmaj][j], vs[(i + 1) % nmaj][(j + 1) % nmin], vs[i][(j + 1) % nmin]))
            f.material_index = mat_of(i) if mat_of else 0
            f.smooth = True
    return mesh(name, bm, mats, c, angle=55, recalc=True)


def pool_ring(tk_):
    c = _c()
    m = _pool_mats()
    n = 48
    ring = torus_mesh('ring', 0.36, 0.105, n, 12, [m['pink'], m['cream']], rfun=lambda th: 0.80 + 0.20 * abs(math.sin(4 * th)) ** 0.5,
                      mat_of=lambda i: int(i * 8 / n) % 2, c=c)
    parts = [ring]
    parts.append(tk.cyl('valve', 0.36, 0.0, 0.0, 0.0, 0.0, 0.0, m['white'], c, segs=3)) if False else None
    parts.append(tk.cyl('valve', 0.0, 0.36 + 0.0, 0.2, 0.226, 0.026, 0.021, m['white'], c, segs=10))
    parts.append(tk.cyl('valve_cap', 0.0, 0.36, 0.226, 0.236, 0.016, 0.016, m['yellow'], c, segs=10))
    fin([p for p in parts if p], 'pool_ring')
    K.centre(0, 0)


def pool_lilo(tk_):
    c = _c()
    m = _pool_mats()
    W, L, H = 0.76, 1.90, 0.13
    nx, ny, K_ = 10, 64, 8
    bm = bmesh.new()
    top, bot = [], []
    for i in range(ny + 1):
        y = -L / 2 + L * i / ny
        tr, br = [], []
        v = (y + L / 2) / L
        ev = max(0.0, 1 - (abs(2 * v - 1)) ** 6) ** 0.5
        ch = 0.58 + 0.42 * abs(math.sin(math.pi * K_ * v)) ** 0.55
        pillow = 0.05 * max(0.0, 1 - abs(v - 0.9) / 0.1) if v > 0.8 else 0.0
        for j in range(nx + 1):
            x = -W / 2 + W * j / nx
            eu = max(0.0, 1 - (abs(2 * x / W)) ** 6) ** 0.5
            z = 0.012 + H * eu * ev * ch + pillow * eu
            tr.append(bm.verts.new((x, y, z)))
            br.append(bm.verts.new((x, y, 0.0)))
        top.append(tr)
        bot.append(br)
    for i in range(ny):
        k_ = min(K_ - 1, int(K_ * (i + 0.5) / ny))
        for j in range(nx):
            f = bm.faces.new((top[i][j], top[i][j + 1], top[i + 1][j + 1], top[i + 1][j]))
            f.material_index = k_ % 2
            f.smooth = True
            bm.faces.new((bot[i][j], bot[i + 1][j], bot[i + 1][j + 1], bot[i][j + 1]))
    for i in range(ny):
        for (a, b) in ((0, 0), (nx, nx)):
            pass
        bm.faces.new((top[i][0], top[i + 1][0], bot[i + 1][0], bot[i][0]))
        bm.faces.new((top[i][nx], bot[i][nx], bot[i + 1][nx], top[i + 1][nx]))
    for j in range(nx):
        bm.faces.new((top[0][j], bot[0][j], bot[0][j + 1], top[0][j + 1]))
        bm.faces.new((top[ny][j], top[ny][j + 1], bot[ny][j + 1], bot[ny][j]))
    ob = mesh('lilo', bm, [m['blue'], m['cream']], c, angle=60, recalc=True)
    parts = [ob]
    parts.append(tk.cyl('valve', 0.3, -0.7, 0.0, 0.0, 0.0, 0.0, m['white'], c, segs=3)) if False else None
    parts.append(tk.cyl('valve', 0.27, -0.88, 0.02, 0.058, 0.022, 0.018, m['white'], c, segs=10))
    parts.append(tk.cyl('valve_cap', 0.27, -0.88, 0.058, 0.068, 0.014, 0.014, m['pink'], c, segs=10))
    fin([p for p in parts if p], 'pool_lilo')
    K.centre(0, 0)


def pool_ball(tk_):
    c = _c()
    m = _pool_mats()
    cols = [m['pink'], m['white'] if False else m['cream'], m['blue'], m['cream'], m['yellow'], m['cream']]
    Rr = 0.2
    nlon, nlat = 36, 16
    bm = bmesh.new()
    vs = []
    pole = []
    for i in range(nlat + 1):
        lat = -math.pi / 2 + math.pi * i / nlat
        row = []
        for j in range(nlon):
            th = TAU * j / nlon
            pinch = 1 - 0.045 * (1 - abs(math.sin(3 * th)) ** 0.4)
            r = Rr * (pinch if abs(lat) < math.radians(76) else 1.0)
            row.append(bm.verts.new((r * math.cos(lat) * math.cos(th), r * math.cos(lat) * math.sin(th), Rr + r * math.sin(lat) * (0.985 if lat < 0 else 1.0))))
        vs.append(row)
    for i in range(nlat):
        lat = -math.pi / 2 + math.pi * (i + 0.5) / nlat
        for j in range(nlon):
            f = bm.faces.new((vs[i][j], vs[i][(j + 1) % nlon], vs[i + 1][(j + 1) % nlon], vs[i + 1][j]))
            gore = int((j / nlon) * 6) % 6
            f.material_index = 3 if abs(lat) > math.radians(74) else gore
            f.smooth = True
    ob = mesh('ball', bm, [cols[0], cols[1], cols[2], cols[3], cols[4], cols[5]], c, angle=60, recalc=True)
    # the valve on the lower cap and the white caps' small discs
    v = tk.cyl('valve', 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, m['white'], c, segs=3) if False else tk.cyl('valve', 0.0, 0.0, 0.0, 0.012, 0.022, 0.026, m['yellow'], c, segs=10)
    fin([ob, v], 'pool_ball')
    K.centre(0, 0)


def pool_steps(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    X = 1.0
    depth = 0.40
    drop = 0.30
    bottom = -1.26
    tiles = 6
    tw = 2 * X / tiles
    for i in range(4):
        y0, y1 = -depth * i, -depth * (i + 1)
        ztop = -drop * (i + 1)
        # the solid body of the step under the tiles (grout colour), down to the floor
        parts.append(tk.box('body', -X, y1, bottom, X, y0, ztop - 0.012, m['grout'], c, bevel=0.0, segs=1))
        # tiles: eight across, two deep, on the tread; one row of tiles on the riser face
        for k_ in range(tiles):
            xa, xb = -X + k_ * tw + 0.004, -X + (k_ + 1) * tw - 0.004
            for d in range(2):
                ya = y0 - d * depth / 2 - 0.004 if d else y0 - 0.004
                yb = y0 - (d + 1) * depth / 2 + 0.004
                parts.append(tk.box('tile', xa, yb, ztop - 0.012, xb, ya, ztop + 0.0, m['tile'], c, bevel=0.0022, segs=1))
            parts.append(tk.box('riser', xa, y1 - 0.012, ztop - drop + 0.012, xb, y1 - 0.0, ztop - 0.016, m['tile'], c, bevel=0.0, segs=1)) if i < 3 else None
        # a bullnose and a grip strip along the front edge
        parts.append(tk.rod('nose', (-X, y1 + 0.02, ztop - 0.006), (X, y1 + 0.02, ztop - 0.006), 0.012, m['white'], c, segs=8))
        parts.append(tk.box('grip', -X + 0.02, y1 + 0.045, ztop - 0.002, X - 0.02, y1 + 0.075, ztop + 0.003, m['grip'], c, bevel=0.0, segs=1))
        parts.append(tk.box('step_face', -X, y1 - 0.012, bottom, X, y1, ztop - 0.014, m['grout'], c, bevel=0.0, segs=1)) if False else None
    # grab rails at both sides, over the deck edge and down the slope into the water
    for sx in (-1, 1):
        x = sx * 1.08
        rail = [(x, 0.30, 0.0), (x, 0.30, 0.84), (x, 0.14, 0.97), (x, -0.16, 0.84), (x, -0.5, 0.52), (x, -1.45, -0.3), (x, -1.66, -0.5), (x, -1.66, -1.2)]
        parts.append(tk.tube_path('rail', _pts(rail, 4), 0.019, m['chrome'], c, segs=10))
        parts.append(tk.cyl('flange', x, 0.30, 0.0, 0.012, 0.05, 0.05, m['chrome'], c, segs=12, bevel=0.002))
        parts.append(tk.cyl('flange_foot', x, -1.66, -1.2, -1.188, 0.05, 0.05, m['chrome'], c, segs=12, bevel=0.002))
        parts.append(tk.rod('stay', (x, -0.9, -0.05), (x, -0.9, -0.62), 0.014, m['chrome'], c, segs=8))
    fin([p for p in parts if p], 'pool_steps')
    K.keep_origin()


def pool_shower(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    parts.append(tk.lathe('base', [(0.0, 0.0), (0.16, 0.0), (0.17, 0.012), (0.15, 0.03), (0.06, 0.04), (0.0, 0.04)], (0, 0, 0), m['white'], c, segs=24, resample=1, smooth_angle=45))
    # column, a ring at the foot, collars along it
    parts.append(tk.cyl('column', 0.0, 0.0, 0.03, 2.22, 0.034, 0.03, m['chrome'], c, segs=14))
    parts.append(tk.cyl('foot_ring', 0.0, 0.0, 0.03, 0.10, 0.052, 0.04, m['chrome'], c, segs=14))
    for z in (0.5, 1.3, 1.9):
        parts.append(tk.cyl('collar', 0.0, 0.0, z, z + 0.025, 0.04, 0.04, m['chrome'], c, segs=14))
    # the arm and the rain head, which looks down
    parts.append(tk.tube_path('arm', _pts([(0, 0, 2.20), (0, -0.05, 2.30), (0, -0.20, 2.32), (0, -0.30, 2.28)], 4), 0.018, m['chrome'], c, segs=10))
    parts.append(tk.lathe('rain_head', [(0.0, 2.255), (0.115, 2.255), (0.125, 2.262), (0.125, 2.272), (0.0, 2.28)], (0, -0.34, 0), m['chrome'], c, segs=24, resample=0, smooth_angle=40))
    parts.append(tk.lathe('rain_plate', [(0.0, 2.253), (0.105, 2.253), (0.105, 2.258), (0.0, 2.258)], (0, -0.34, 0), m['dark'], c, segs=20, resample=0))
    for ring_r, cnt in ((0.04, 8), (0.075, 14)):
        for k_ in range(cnt):
            a = TAU * k_ / cnt
            parts.append(tk.cyl('nozzle', ring_r * math.cos(a), -0.34 + ring_r * math.sin(a), 2.246, 2.254, 0.006, 0.005, m['grip'], c, segs=5))
    # the mixer: two knobs and a lever on a plate at chest height
    parts.append(tk.box('plate', -0.045, -0.052, 1.08, 0.045, -0.026, 1.34, m['chrome'], c, bevel=0.01, segs=2))
    parts.append(tk.cyl('mixer', 0.0, -0.075, 1.19, 1.23, 0.0, 0.0, m['chrome'], c, segs=3)) if False else None
    parts.append(tk.rod('lever', (0.0, -0.045, 1.24), (0.045, -0.12, 1.30), 0.011, m['chrome'], c, segs=8))
    parts.append(tk.blob('lever_knob', (0.052, -0.13, 1.31), (0.02, 0.02, 0.02), m['grip'], c, segs=8, rings=5))
    parts.append(tk.rod('dial', (0.0, -0.045, 1.14), (0.0, -0.08, 1.14), 0.026, m['white'], c, segs=14))
    # the hand shower in a holder on the column, with its hose coiled down
    parts.append(tk.box('holder', -0.025, -0.08, 1.54, 0.025, -0.03, 1.62, m['chrome'], c, bevel=0.006, segs=1))
    parts.append(tk.lathe('handset', [(0.0, 1.42), (0.018, 1.42), (0.022, 1.50), (0.02, 1.66), (0.04, 1.72), (0.0, 1.725)], (0, -0.09, 0), m['white'], c, segs=14, resample=1, smooth_angle=45))
    parts.append(tk.tube_path('hose', _pts([(0.0, -0.09, 1.42), (0.06, -0.12, 1.30), (0.10, -0.06, 1.0), (0.07, 0.04, 0.75), (0.0, 0.06, 0.62), (0.0, 0.03, 0.56)], 4), 0.011, m['chrome'], c, segs=6))
    # the foot-wash tap near the ground and its push button
    parts.append(tk.tube_path('foot_tap', _pts([(0, -0.03, 0.30), (0, -0.09, 0.30), (0, -0.14, 0.26), (0, -0.15, 0.20)], 4), 0.0135, m['chrome'], c, segs=8))
    parts.append(tk.cyl('push', 0.0, -0.034, 0.32, 0.33, 0.0, 0.0, m['grip'], c, segs=3)) if False else None
    parts.append(tk.blob('button', (0.0, -0.036, 0.40), (0.026, 0.012, 0.026), m['grip'], c, segs=10, rings=5))
    fin([p for p in parts if p], 'pool_shower')
    K.centre(0, 0)


def pool_parasol(tk_):
    c = _c()
    m = _pool_mats()
    parts = []
    # the weighted base (a round slab with a rim and a socket), the pole in two lengths with a collar
    parts.append(tk.lathe('base', [(0.0, 0.0), (0.34, 0.0), (0.36, 0.02), (0.36, 0.07), (0.31, 0.095), (0.07, 0.10), (0.0, 0.10)], (0, 0, 0), m['white'], c, segs=28, resample=1, smooth_angle=50))
    parts.append(tk.lathe('socket', [(0.04, 0.09), (0.05, 0.10), (0.05, 0.22), (0.032, 0.23), (0.032, 0.09)], (0, 0, 0), m['chrome'], c, segs=14, resample=0, closed=True))
    parts.append(tk.cyl('pole', 0, 0, 0.1, 2.30, 0.028, 0.024, m['chrome'], c, segs=12))
    parts.append(tk.cyl('collar', 0, 0, 1.30, 1.36, 0.035, 0.035, m['dark'], c, segs=12))
    parts.append(tk.cyl('crank', 0, 0, 1.36, 1.44, 0.03, 0.03, m['grip'], c, segs=10))
    for sx in (-1, 1):
        parts.append(tk.rod('wheel_stub', (sx * 0.30, 0.0, 0.0), (sx * 0.30, 0.0, 0.02), 0.0, m['dark'], c, segs=3)) if False else None
    # the canopy: eight panels in two colours, a dome that sags between the ribs; a ruffle round the hem
    G = 8
    cols = 4
    rows_ = 8
    Rr = 1.30
    zr, zt = 2.05, 2.50
    sheet_rows = []
    for i in range(rows_ + 1):
        t = i / rows_
        row = []
        for g in range(G):
            for k_ in range(cols):
                phi = TAU * (g + k_ / cols) / G
                u = k_ / cols
                sag = math.sin(math.pi * u)
                r = Rr * t * (1 - 0.035 * sag * t)
                z = zt - (zt - zr) * t ** 1.6 - 0.07 * sag * t ** 2
                row.append(V((r * math.cos(phi), r * math.sin(phi), z)))
        sheet_rows.append(row)
    parts.append(sheet('canopy', sheet_rows[::-1], [m['pink'], m['cream']], c, mat_of=lambda i, j: (j // cols) % 2, loop=True, flip=False, angle=55))
    # the underside lining, a little in
    inner = [[p * 0.985 - V((0, 0, 0.012)) if False else V((p.x * 0.99, p.y * 0.99, p.z - 0.014)) for p in r_] for r_ in sheet_rows]
    parts.append(sheet('lining', inner, [m['cream']], c, loop=True, flip=False, angle=55))
    hem = []
    for k_ in range(G * cols):
        phi = TAU * k_ / (G * cols)
        u = (k_ % cols) / cols
        r = Rr * (1 - 0.035 * math.sin(math.pi * u))
        z = zr - 0.07 * math.sin(math.pi * u)
        hem.append(V((r * math.cos(phi), r * math.sin(phi), z)))
    ruf = []
    for k_, p in enumerate(hem):
        u = (k_ % cols) / cols
        ruf.append(V(p.x * 1.01, p.y * 1.01, p.z - 0.11 + 0.035 * math.sin(math.pi * u) + 0.0)) if False else ruf.append(V((p.x * 1.012, p.y * 1.012, p.z - 0.11 - 0.0 + 0.0)) + V((0, 0, 0.0)))
    parts.append(sheet('valance', [hem, ruf], [m['pink'], m['cream']], c, mat_of=lambda i, j: (j // cols) % 2, loop=True, flip=True, angle=40))
    # ribs under the canopy and the stretcher arms, the top finial and the cap
    for g in range(G):
        phi = TAU * g / G
        parts.append(tk.rod('rib', (0.0, 0.0, 2.44), (Rr * 0.98 * math.cos(phi), Rr * 0.98 * math.sin(phi), zr - 0.0), 0.009, m['chrome'], c, segs=5))
        parts.append(tk.rod('stretcher', (0.0, 0.0, 1.60), (0.62 * math.cos(phi), 0.62 * math.sin(phi), zr + 0.08), 0.007, m['chrome'], c, segs=4))
    parts.append(tk.cyl('runner', 0, 0, 1.55, 1.68, 0.04, 0.034, m['dark'], c, segs=10))
    parts.append(tk.lathe('finial', [(0.0, 2.48), (0.03, 2.50), (0.03, 2.52), (0.012, 2.60), (0.0, 2.62)], (0, 0, 0), m['grip'], c, segs=10, resample=1, smooth_angle=45))
    fin([p for p in parts if p], 'pool_parasol')
    K.centre(0, 0)
