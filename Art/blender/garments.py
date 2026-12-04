"""Wearable jackets. Each one is cut as a front and a back panel (body, sleeves, optional hood) and sewn along its seams,
exactly like the real garment laid flat. The same pattern is then draped two ways: hung from a peg by its neck or hood,
and (later) worn on a body. Trim such as cuffs, hem bands, plackets and pockets is part of the cloth, so it folds with it."""
import bpy, bmesh, math
from mathutils import Vector
import cloth

# material slots on every garment
MAIN, TRIM, POCKET, LINING = 0, 1, 2, 3


class Spec:
    def __init__(self, **kw):
        self.length = 0.7            # shoulder to hem
        self.shoulder = 0.21         # half width at the shoulders
        self.flare = 0.06            # extra half width at the hem
        self.sleeve = 0.58
        self.sleeve_width = 0.085
        self.sleeve_slope = 0.22     # how steeply the sleeves are cut downward (0.22 = nearly straight out, for wearing)
        self.neck = 0.075
        self.open_front = True
        self.hood = 0.0              # hood height above the shoulders (0 = none)
        self.hood_width = 0.17
        self.collar = 0.0            # width of a contrasting collar band around the neck
        self.cuff = 0.05             # width of the cuff band
        self.hem = 0.05              # width of the hem band
        self.placket = 0.022         # width of the strip either side of the front opening
        self.pockets = 'patch'       # 'patch', 'kangaroo' or None
        self.thickness = 0.008
        self.mass = 0.3
        self.bending = 2.0           # fabric stiffness against folding
        self.stiffness = 8.0
        self.cell = 0.016
        self.__dict__.update(kw)


def _inside(s, u, d, front):
    au = abs(u)
    if d < 0:                                         # above the shoulder line: only a hood lives here
        if not s.hood or d < -s.hood:
            return False
        t = -d / s.hood                               # 0 at the neck, 1 at the crown
        half = s.hood_width * (0.62 + 0.38 * math.sin(min(1.0, t * 1.5) * math.pi / 2)) * (1.0 if t < 0.72 else math.sqrt(max(0.0, 1 - ((t - 0.72) / 0.28) ** 2)))
        if au > half:
            return False
        if front:                                     # the face opening
            return not ((u / (s.hood_width * 0.42)) ** 2 + ((t - 0.42) / 0.44) ** 2 < 1.0)
        return True
    nc = 0.03 if front else -0.012
    nr = s.neck * (1.12 if front else 1.0)
    if not s.hood:
        if (u * u + (d - nc) ** 2) < nr * nr:
            return False
    if front and s.open_front and au < s.cell * 0.55:
        return False
    if d < 0.16 * au - 0.004 and au > (s.hood_width * 0.6 if s.hood else 0):
        return False
    if d <= s.length and au <= s.shoulder + s.flare * (d / s.length):
        return True
    k = s.sleeve_slope
    stretch = math.sqrt(1 + k * k)
    su = s.sleeve / stretch                              # how far the sleeve reaches sideways when cut at this angle
    if s.shoulder < au <= s.shoulder + su:
        t = (au - s.shoulder) / su
        half = s.sleeve_width * stretch
        top0 = 0.031 + s.shoulder * 0.16
        if d > top0 + 2 * half and au <= s.shoulder + s.flare * (d / s.length) + 1.6 * s.cell:
            return False                                  # below the armhole the sleeve hangs free of the body
        centre = top0 + half + (au - s.shoulder) * k
        return abs(d - centre) <= half * (1.0 - 0.22 * t)
    return False


def _zone(s, u, d, front):
    au = abs(u)
    su = s.sleeve / math.sqrt(1 + s.sleeve_slope ** 2)
    if au > s.shoulder + su - s.cuff / math.sqrt(1 + s.sleeve_slope ** 2):
        return TRIM
    if d > s.length - s.hem and au <= s.shoulder + s.flare + 0.01:
        return TRIM
    if d >= 0 and s.collar and (u * u + (d - 0.01) ** 2) < (s.neck * 1.12 + s.collar) ** 2:
        return TRIM
    if d < 0 and s.hood and front:
        t = -d / s.hood
        if (u / (s.hood_width * 0.42 + 0.03)) ** 2 + ((t - 0.42) / 0.52) ** 2 < 1.0:
            return TRIM                               # the hood's edge band
    if front and s.open_front and au < s.placket:
        return TRIM
    if front and s.pockets == 'patch':
        if 0.06 < au < 0.06 + 0.13 and s.length * 0.56 < d < s.length * 0.56 + 0.13:
            return POCKET
    if front and s.pockets == 'kangaroo':
        if au < 0.15 - max(0.0, (s.length * 0.62 - d)) * 0.0 and s.length * 0.55 < d < s.length * 0.55 + 0.14:
            return POCKET
    return MAIN


def cut_and_sew(name, spec, origin, along, out, coll, materials, gap=0.05):
    """Builds the flat, sewn garment. origin = where the centre back of the neck sits; along = shoulder direction;
    out = which way the front faces. Returns the object with vertex groups 'pin' (empty) and 'stiff'."""
    s = spec
    P, U, O, Z = Vector(origin), Vector(along).normalized(), Vector(out).normalized(), Vector((0, 0, 1))
    c = s.cell
    nu = int((s.shoulder + s.sleeve) / c) + 2
    su = s.sleeve / math.sqrt(1 + s.sleeve_slope ** 2)
    j0 = -int(s.hood / c) - 2 if s.hood else 0
    reach = 0.08 + 2 * s.sleeve_width * math.sqrt(1 + s.sleeve_slope ** 2) + s.sleeve / math.sqrt(1 + s.sleeve_slope ** 2) * s.sleeve_slope
    j1 = int(max(s.length, reach) / c) + 2
    bm = bmesh.new()
    verts, info = {}, {}
    for front in (False, True):
        off = O * (gap if front else 0.0)
        for i in range(-nu, nu):
            for j in range(j0, j1):
                uc, dc = (i + 0.5) * c, (j + 0.5) * c
                if not _inside(s, uc, dc, front):
                    continue
                quad = []
                for (a, b) in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                    key = (front, a, b)
                    if key not in verts:
                        verts[key] = bm.verts.new(P + off + U * (a * c) - Z * (b * c))
                    quad.append(verts[key])
                f = bm.faces.new(list(reversed(quad)) if front else quad)
                f.material_index = _zone(s, uc, dc, front)

    # The panels are cut on a grid, which leaves stair-stepped edges. Run a few passes of smoothing along each cut edge
    # (front and back get the same treatment, so the seams still meet) to turn the steps into clean tailored curves.
    bm.verts.ensure_lookup_table()
    edge_nb = {}
    for e in bm.edges:
        if len(e.link_faces) == 1:
            a_, b_ = e.verts
            edge_nb.setdefault(a_, []).append(b_)
            edge_nb.setdefault(b_, []).append(a_)
    for _ in range(8):
        moved = {}
        for v, nb in edge_nb.items():
            if len(nb) == 2:
                moved[v] = v.co * 0.5 + (nb[0].co + nb[1].co) * 0.25
        for v, co in moved.items():
            v.co = co

    def filled(front, a, b):
        return sum(1 for (x, y) in ((a - 1, b - 1), (a, b - 1), (a - 1, b), (a, b)) if _inside(s, (x + 0.5) * c, (y + 0.5) * c, front))

    seams = 0
    for (fr, a, b), v in list(verts.items()):
        if fr:
            continue
        w = verts.get((True, a, b))
        if w is None or (filled(False, a, b) == 4 and filled(True, a, b) == 4):
            continue
        u, d = a * c, b * c
        au = abs(u)
        if d >= s.length - c * 0.5 and au <= s.shoulder + s.flare + c:
            continue                                         # hem open
        if au >= s.shoulder + su - c * 1.5:
            continue                                         # cuffs open
        if d >= 0 and (u * u + d * d) < (s.neck * 1.5) ** 2 and not s.hood:
            continue                                         # neck open
        if d >= 0 and au < c * 1.5:
            continue                                         # front opening
        if d < 0 and s.hood:
            t = -d / s.hood
            if (u / (s.hood_width * 0.42 + c)) ** 2 + ((t - 0.42) / (0.44 + c / s.hood)) ** 2 < 1.0:
                continue                                     # the hood's face opening stays open
        bm.edges.new((v, w))
        seams += 1
    bm.normal_update()
    bm.verts.index_update()
    keys = {v.index: k for k, v in verts.items()}
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    for m in materials[:3]:
        me.materials.append(m)
    ob.vertex_groups.new(name='pin')
    stiff = ob.vertex_groups.new(name='stiff')
    for idx, (fr, a, b) in keys.items():
        u, d = a * c, b * c
        # collar, shoulder yoke and front edges are built stiffer in a real jacket: interfacing, seams, plackets
        w = max(0.0, 1.0 - max(0.0, d) / 0.16) * 0.8
        if abs(u) < s.placket * 2 and fr and s.open_front:
            w = max(w, 0.5)
        if w > 0:
            stiff.add([idx], min(1.0, w), 'REPLACE')
    ob['keys'] = [list(map(int, (k[0], k[1], k[2]))) for k in (keys[i] for i in range(len(keys)))]
    ob['cell'] = c
    ob['seams'] = seams
    return ob


def pin_where(ob, test):
    """Hold the grid points for which test(front, u, d) is true."""
    c = ob['cell']
    idx = [i for i, (fr, a, b) in enumerate(ob['keys']) if test(bool(fr), a * c, b * c)]
    ob.vertex_groups['pin'].add(idx, 1.0, 'REPLACE')
    return len(idx)


def drape(ob, spec, frames=150, sew_frames=0):
    """Sews the garment shut with gravity switched off, so the seams close around whatever is inside it, then lets it
    fall and settle. Finally welds the seams."""
    if sew_frames > 0:
        _solve(ob, spec, sew_frames, 0.0, False)
    return _solve(ob, spec, frames, 1.0, True)


def _solve(ob, spec, frames, gravity, weld):
    sc = bpy.context.scene
    md = ob.modifiers.new('Cloth', 'CLOTH')
    st = md.settings
    st.quality = 16
    st.effector_weights.gravity = gravity
    st.sewing_force_max = 1.5 if gravity > 0 else 4.0   # firm: closes the seams round the arms before anything can sag
    st.mass = spec.mass
    st.tension_stiffness = spec.stiffness * 4
    st.compression_stiffness = spec.stiffness * 4
    st.shear_stiffness = spec.stiffness
    st.bending_stiffness = spec.bending
    st.vertex_group_bending = 'stiff'
    st.bending_stiffness_max = spec.bending * 3
    st.tension_damping = 5
    st.compression_damping = 5
    st.shear_damping = 5
    st.bending_damping = 1.0
    st.air_damping = 2.2 if gravity > 0 else 3
    st.vertex_group_mass = 'pin'
    st.use_sewing_springs = True
    cs = md.collision_settings
    cs.use_collision = True
    cs.distance_min = 0.007
    cs.collision_quality = 5
    cs.use_self_collision = True
    cs.self_distance_min = 0.006     # must stay well under the grid size or sewn seams fight the solver and the cloth flails
    md.point_cache.frame_start = 1
    limit = frames if gravity <= 0 else frames + 320
    md.point_cache.frame_end = limit
    sc.frame_start, sc.frame_end = 1, limit
    f = 0
    last = None
    still = 0
    while f < limit:
        f += 1
        sc.frame_set(f)
        if gravity > 0 and f >= 60 and f % 12 == 0:
            # keep going until the cloth has really come to rest: its lowest point and its centre both stop moving
            ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
            zs = [v.co.z for v in ev.vertices]
            ys = [v.co.y for v in ev.vertices]
            xs = [v.co.x for v in ev.vertices]
            now = (min(zs), sum(zs) / len(zs), sum(ys) / len(ys), sum(xs) / len(xs))
            if last is not None and max(abs(a - b) for a, b in zip(now, last)) < 0.0012:
                still += 1
                if still >= 3:
                    break
            else:
                still = 0
            last = now
    ob["settled_at"] = f
    dg = bpy.context.evaluated_depsgraph_get()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.clear()
    old = ob.data
    ob.data = new
    new.name = old.name
    bpy.data.meshes.remove(old)
    sc.frame_set(1)
    if weld:
        cloth.weld_seams(ob)
    return ob


def tailor(ob, spec, lining):
    """Relax, thicken, line and smooth a draped garment into its final mesh."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    for _ in range(3):   # takes out solver chatter without flattening the folds
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(ob.data)
    bm.free()
    while len(ob.data.materials) < 3:
        ob.data.materials.append(ob.data.materials[0])
    ob.data.materials.append(lining)
    so = ob.modifiers.new('Solidify', 'SOLIDIFY')
    so.thickness = spec.thickness
    so.offset = 0
    so.material_offset = LINING          # clamped to the last slot: every inner face gets the lining
    so.material_offset_rim = 0
    sub = ob.modifiers.new('Subdivision', 'SUBSURF')
    sub.levels = 1
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    new = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob.modifiers.clear()
    old = ob.data
    ob.data = new
    new.name = old.name
    bpy.data.meshes.remove(old)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob
