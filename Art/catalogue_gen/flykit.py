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


def sweep(name, path, prof, mat, c=None, closed_path=False, flip=False, caps=True, angle=40, up=V((0, 0, 1))):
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
        parts.append(sweep('arm', [a, a.lerp(b, 0.5), b], [(-0.013, -0.009), (-0.014, 0.006), (-0.009, 0.0105), (0.009, 0.0105), (0.014, 0.006), (0.013, -0.009)],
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
    return sheet('blade', rows, m['body_blade'], c, loop=True, angle=60, caps='both')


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
