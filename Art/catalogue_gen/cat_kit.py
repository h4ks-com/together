"""Shared kit for modelling catalogue items in Blender, one script per item.

A script for one item looks like this (run:  blender -b --factory-startup -P items/<cat>/<id>.py):

    import os, sys
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
    import cat_kit as K
    tk = K.start('armchair_velvet')            # empty scene; tk = the house's modelling toolkit (Art/blender/tk.py)
    M = tk.mat
    velvet = M('fabric_velvet_pink', '#F2A7B8', paint=0.06, scale=5)
    ... model it with tk.lathe / tk.loft / tk.tube_path / tk.soft / tk.box(bevel=...) / bmesh / modifiers ...
    K.finish()                                  # joins, sizes, decimates, exports, thumbnail, report

Units are metres; x right, y back, z up; model it standing on z = 0, front facing -y.
finish() makes the model's longest side match the item's 'size' in items.json only if it is more than 15% off
(so model at real size and it is left alone), puts the origin at the bottom centre, applies every modifier,
decimates to the item's 'faces' budget if over it, and writes to Art/catalogue/final/<cat>/:
    <id>.glb   the model (one object, its materials, base colours)
    <id>.png   a 256 px picture for the catalogue panel
    <id>.json  size, triangle count, materials
Material names follow the house's convention, which decides how the game paints them: fabric_*, wood_*, metal_*,
paint_*, ceramic_*, glass_*, plastic_*, plant_*, ... (see Art/blender/tk.py mat()).
"""
import bpy, bmesh, json, math, os, sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER_TK = os.path.normpath(os.path.join(HERE, '..', 'blender'))
if BLENDER_TK not in sys.path:
    sys.path.insert(0, BLENDER_TK)
import tk  # noqa: E402

ITEMS = {i['id']: i for i in json.load(open(os.path.join(HERE, 'items.json'), encoding='utf-8'))['items']}
FINAL = os.path.normpath(os.path.join(HERE, '..', 'catalogue', 'final'))
_ITEM = None


def start(item_id):
    """Empty scene for this item. Returns the toolkit module."""
    global _ITEM
    if item_id not in ITEMS:
        raise SystemExit('No item %r in items.json' % item_id)
    _ITEM = ITEMS[item_id]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.name = 'Together_Apartment'       # tk works in the current scene
    return tk


def item():
    return _ITEM


def sweep(name, path, widths, depths, material=None, coll=None, n=28, p=2.4, resample=4, cap=True, side=None):
    """A smooth body swept along a path (a horse's neck and head, a curved spout, a leaf, a strap): each ring is a
    rounded rectangle at right angles to the path, `widths` across and `depths` the other way (half sizes).
    Which way is 'across' starts as `side` if given, else level and square to the path (x for a path in the y-z
    plane, as it always was), and is carried along the path without twisting. The path and both size lists are
    smoothed together (Catmull-Rom)."""
    pts = tk.densify([(a[0], a[1], a[2], w, d) for a, w, d in zip(path, widths, depths)], resample) if resample else \
        [(a[0], a[1], a[2], w, d) for a, w, d in zip(path, widths, depths)]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    m = len(pts)
    X = Vector((1, 0, 0))
    prev = None
    for i, (x, y, z, w, d) in enumerate(pts):
        a = Vector(pts[max(i - 1, 0)][:3])
        b = Vector(pts[min(i + 1, m - 1)][:3])
        t = (b - a)
        t = t.normalized() if t.length > 1e-9 else Vector((0, 0, 1))
        if prev is None:
            if side is not None:
                s = Vector(side)
            else:
                s = Vector((0, 0, 1)).cross(t)
                if s.length < 0.3:
                    s = X.copy()
                if s.dot(X) < -1e-6:
                    s = -s
        else:
            s = prev.copy()
        s = s - t * s.dot(t)
        if s.length < 1e-6:
            s = Vector((0, 1, 0)) - t * t.y
        s = s.normalized()
        prev = s
        sd = s
        nrm = t.cross(sd).normalized()
        c = Vector((x, y, z))
        ring = []
        for k in range(n):
            ang = 2 * math.pi * k / n
            ca, sa = math.cos(ang), math.sin(ang)
            u = math.copysign(abs(ca) ** (2 / p), ca) * max(w, 0.0005)
            v = math.copysign(abs(sa) ** (2 / p), sa) * max(d, 0.0005)
            ring.append(bm.verts.new(c + sd * u + nrm * v))
        rings.append(ring)
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for k in range(n):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))
    if cap:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    if material:
        me.materials.append(material)
    tk.autosmooth(ob, 50)
    return ob


_PARTS = []
_INSIDES = []


def part(name, obs, kind='door', hinge=None, axis='z', angle=105, slide=None, sign=None):
    """A piece of the model that moves in the game: a door, a drawer, a lid, a drop-down flap. `obs` (one object or a
    list, all modelled shut, in place) become one object that stays separate from the body.
      kind 'door'   swings about an upright line through `hinge` (a point on its hinge edge)
      kind 'flap'   drops forward about a level line through `hinge` (an oven door, a bureau front): axis 'x'
      kind 'lid'    lifts about a level line through `hinge` along its back edge: axis 'x'
      kind 'drawer' slides out by `slide` (a vector, usually (0, -depth, 0): the front faces -y)
    `angle` is how far it opens in degrees; which way round is worked out (a door and a flap open towards the front,
    a lid upwards) unless `sign` (+1 or -1) says. finish() exports each part with its origin on the hinge, and an empty
    named '<id>__<name>__open' holding where it is when open, which is all the game needs to move it."""
    obs = [obs] if not isinstance(obs, (list, tuple)) else [o for o in obs if o]
    ob = tk.join(list(obs), 'part_' + name) if len(obs) > 1 else obs[0]
    ob.name = 'part_' + name
    if kind == 'drawer':
        if slide is None:
            raise SystemExit('drawer %s needs slide=' % name)
        axis = None
    elif kind in ('flap', 'lid') and axis == 'z':
        axis = 'x'
    _PARTS.append(dict(name=name, ob=ob, kind=kind, hinge=Vector(hinge) if hinge is not None else None, axis=axis,
                       angle=float(angle), slide=Vector(slide) if slide is not None else None, sign=sign))
    return ob


_PIECES = []
_CENTRE = [None]
_KEEP = [False]


def keep_origin():
    """Leave the origin where it was modelled (a propeller's axis, a ball's pivot, a basket's floor) instead of moving it
    to the bottom centre of the box."""
    _KEEP[0] = True


def piece(name, obs, origin=None, rest=None, rest_rot=None):
    """A piece of the model that stays an object of its own, '<id>__<name>', without being a moving part (the knife on a
    chopping board, each shape in the kit of food shapes). Its pivot goes to `origin` (default: the middle of its
    underside). With `rest` (a point) and `rest_rot` (degrees about x, y, z) it is modelled in one pose and exported
    lying in another: pivot moved to `rest` and turned, which the game reads as where it lies when nobody is using it
    (and turns it back to use it). Such a piece is left out when the model is measured."""
    obs = [obs] if not isinstance(obs, (list, tuple)) else [o for o in obs if o]
    ob = tk.join(list(obs), 'piece_' + name) if len(obs) > 1 else obs[0]
    ob.name = 'piece_' + name
    _PIECES.append(dict(name=name, ob=ob, origin=Vector(origin) if origin is not None else None,
                        rest=Vector(rest) if rest is not None else None, rest_rot=rest_rot))
    return ob


def centre(x, y):
    """Where the model's own middle is, if not the middle of its box (a frying pan's is the middle of the pan, not
    half way along pan and handle): the game puts this point where the thing is set down."""
    _CENTRE[0] = Vector((x, y, 0))


def inside(name, lo, hi, part=None):
    """A space things can be put in (a shelf bay, a drawer's tray): the box from `lo` to `hi`. part = the name of the
    moving part it belongs to (what is in a drawer rides with the drawer)."""
    lo, hi = Vector(lo), Vector(hi)
    _INSIDES.append(dict(name=name, lo=Vector([min(lo[i], hi[i]) for i in range(3)]), hi=Vector([max(lo[i], hi[i]) for i in range(3)]), part=part))


def _open_matrix(p):
    """Rotation (3x3) a hinged part turns through when open, about its hinge."""
    from mathutils import Matrix
    ax = {'x': Vector((1, 0, 0)), 'y': Vector((0, 1, 0)), 'z': Vector((0, 0, 1))}[p['axis']]
    ob = p['ob']
    c = sum((ob.matrix_world @ v.co for v in ob.data.vertices), Vector()) / max(1, len(ob.data.vertices))
    best = None
    for sgn in ((p['sign'],) if p['sign'] else (1, -1)):
        m = Matrix.Rotation(math.radians(p['angle'] * sgn), 3, ax)
        q = p['hinge'] + m @ (c - p['hinge'])
        score = q.z if p['kind'] == 'lid' else -q.y
        if best is None or score > best[0]:
            best = (score, m)
    return best[1]


_MARKS = {}


def mark(name, point):
    """Remember a point of the model (a gun's grip, its muzzle). finish() writes where each is as parts of the model's
    box into <id>.json "marks": {"grip": [x, y, z]} with x across, y up, z from the back (0) to the front (1), which is
    how the game measures them (front = -y here)."""
    _MARKS[name] = Vector(point)


def _tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def finish():
    it = _ITEM
    sc = bpy.context.scene
    view = bpy.context.view_layer
    obs = [o for o in sc.objects if o.type in ('MESH', 'CURVE', 'SURFACE', 'META', 'FONT')]
    if not obs:
        raise SystemExit('nothing was modelled')
    # apply every modifier and turn curves/text into meshes
    for o in sc.objects:
        o.select_set(o in obs)
    view.objects.active = obs[0]
    bpy.ops.object.convert(target='MESH')
    obs = [o for o in sc.objects if o.type == 'MESH']
    for o in sc.objects:
        o.select_set(o in obs)
    view.objects.active = obs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    part_obs = [p['ob'] for p in _PARTS] + [q['ob'] for q in _PIECES]
    posed = [q['ob'] for q in _PIECES if q['rest'] is not None]
    body = [o for o in obs if o not in part_obs]
    for o in sc.objects:
        o.select_set(o in body)
    view.objects.active = body[0]
    if len(body) > 1:
        bpy.ops.object.join()
    ob = view.objects.active
    for o in list(sc.objects):
        if o is not ob and o not in part_obs:
            bpy.data.objects.remove(o, do_unlink=True)
    ob.name = ob.data.name = it['id']
    everything = [ob] + part_obs

    def bounds():
        lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
        for o in everything:
            if o in posed:
                continue
            for c in o.bound_box:
                w = o.matrix_world @ Vector(c)
                for i in range(3):
                    lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
        return lo, hi

    lo, hi = bounds()
    marks = {}
    for k, p in _MARKS.items():
        sz = hi - lo
        marks[k] = [round((p.x - lo.x) / max(sz.x, 1e-6), 3), round((p.z - lo.z) / max(sz.z, 1e-6), 3), round((hi.y - p.y) / max(sz.y, 1e-6), 3)]
        print('[kit] mark %s: across %.3f, up %.3f, back-to-front %.3f' % (k, *marks[k]))
    mark_points = {k: Vector(p) for k, p in _MARKS.items()}      # (these go into the model too, as empties '<id>__at_<name>')
    longest = max(hi - lo)
    if longest > 0 and abs(longest / it['size'] - 1) > 0.15 and not os.environ.get('KIT_NOSCALE'):
        s = it['size'] / longest
        for o in everything:
            for v in o.data.vertices:
                v.co *= s
            o.data.update()
        for p in _PARTS:
            if p['hinge'] is not None: p['hinge'] *= s
            if p['slide'] is not None: p['slide'] *= s
        for q in _INSIDES:
            q['lo'] *= s; q['hi'] *= s
        for k in mark_points:
            mark_points[k] *= s
        for q in _PIECES:
            if q['origin'] is not None: q['origin'] *= s
            if q['rest'] is not None: q['rest'] *= s
        if _CENTRE[0] is not None: _CENTRE[0] *= s
        print('[kit] scaled by %.2f to the real size' % s)
    view.update()
    lo, hi = bounds()
    shift = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    if _CENTRE[0] is not None:
        shift.x, shift.y = _CENTRE[0].x, _CENTRE[0].y
    if _KEEP[0]:
        shift = Vector((0, 0, 0))
    for o in everything:
        for v in o.data.vertices:
            v.co -= shift
        o.data.update()
    for p in _PARTS:
        if p['hinge'] is not None: p['hinge'] -= shift
    for q in _INSIDES:
        q['lo'] -= shift; q['hi'] -= shift
    for k in mark_points:
        mark_points[k] -= shift
    for q in _PIECES:
        if q['origin'] is not None: q['origin'] -= shift
        if q['rest'] is not None: q['rest'] -= shift
    view.update()
    parts_tris = sum(_tris(o) for o in part_obs)
    before = _tris(ob) + parts_tris
    if before > it['faces'] and _tris(ob) > 0:
        d = ob.modifiers.new('decimate', 'DECIMATE')
        d.ratio = max(0.02, min(1.0, (it['faces'] - parts_tris) / _tris(ob))) if it['faces'] > parts_tris else 0.5
        d.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=d.name)
    after = _tris(ob) + parts_tris
    view.update()
    lo, hi = bounds()
    dims = [round(x, 3) for x in (hi - lo)]

    def empty(name, loc, rot=None):
        e = bpy.data.objects.new(name, None)
        e.empty_display_size = 0.03
        sc.collection.objects.link(e)
        e.location = loc
        if rot is not None:
            e.rotation_euler = rot.to_euler()
        return e

    parts_meta = []
    for p in _PARTS:
        o = p['ob']
        o.name = o.data.name = '%s__%s' % (it['id'], p['name'])
        if p['kind'] == 'drawer':
            cs = [Vector(c) for c in o.bound_box]
            tk.set_origin(o, sum(cs, Vector()) / 8)
            empty(o.name + '__open', o.location + p['slide'])
        else:
            turn = _open_matrix(p)          # (worked out before the origin moves onto the hinge)
            tk.set_origin(o, p['hinge'])
            empty(o.name + '__open', o.location, turn)
        parts_meta.append(dict(name=p['name'], kind=p['kind']))
    for q in _PIECES:
        o = q['ob']
        o.name = o.data.name = '%s__%s' % (it['id'], q['name'])
        if q['origin'] is None:
            ws = [o.matrix_world @ Vector(c) for c in o.bound_box]
            q['origin'] = Vector((sum(w.x for w in ws) / 8, sum(w.y for w in ws) / 8, min(w.z for w in ws)))
        tk.set_origin(o, q['origin'])
        if q['rest'] is not None:
            o.location = q['rest']
            if q['rest_rot']:
                o.rotation_euler = tuple(math.radians(a) for a in q['rest_rot'])
    for k, pt in mark_points.items():
        empty('%s__at_%s' % (it['id'], k), pt)
    insides_meta = []
    for q in _INSIDES:
        base = '%s__in_%s' % (it['id'], q['name']) + ('__of_%s' % q['part'] if q['part'] else '')
        empty(base + '__lo', q['lo'])
        empty(base + '__hi', q['hi'])
        insides_meta.append(dict(name=q['name'], part=q['part'], size=[round(x, 3) for x in (q['hi'] - q['lo'])]))
    view.update()

    out = os.path.join(FINAL, it['cat'])
    os.makedirs(out, exist_ok=True)
    glb = os.path.join(out, it['id'] + '.glb')
    bpy.ops.export_scene.gltf(filepath=glb, export_format='GLB', use_selection=False, export_apply=True)

    # catalogue picture
    try:
        cam_data = bpy.data.cameras.new('thumb')
        cam = bpy.data.objects.new('thumb', cam_data)
        sc.collection.objects.link(cam)
        sc.camera = cam
        centre = Vector((0, 0, dims[2] / 2))
        r = max(dims) * 1.6
        cam.location = centre + Vector((r * 0.7, -r * 0.95, r * 0.55))
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.engine = 'BLENDER_WORKBENCH'
        sc.display.shading.light = 'STUDIO'
        sc.display.shading.color_type = 'MATERIAL'
        sc.display.shading.show_cavity = True
        sc.render.film_transparent = True
        sc.render.resolution_x = sc.render.resolution_y = 256
        sc.render.filepath = os.path.join(out, it['id'] + '.png')
        bpy.ops.render.render(write_still=True)
    except Exception as e:
        print('[kit] thumbnail failed:', e)

    # close-ups for the owner to judge (only when asked: KIT_CLOSEUPS=1), same light renderer, bigger, three angles
    if os.environ.get('KIT_CLOSEUPS'):
        try:
            sc.render.resolution_x, sc.render.resolution_y = 1400, 1000
            centre = Vector((0, 0, dims[2] / 2))
            r = max(dims) * 1.25
            for name, off in (('front', Vector((0.35, -1.0, 0.45))), ('side', Vector((-1.0, -0.25, 0.3))), ('close', Vector((0.55, -0.55, 0.35)) * 0.55)):
                cam.location = centre + off.normalized() * r * (0.5 if name == 'close' else 1.0)
                look = centre + (Vector((dims[0] * 0.3, 0, dims[2] * 0.25)) if name == 'close' else Vector((0, 0, 0)))
                cam.rotation_euler = (look - cam.location).to_track_quat('-Z', 'Y').to_euler()
                sc.render.filepath = os.path.join(out, 'closeups', it['id'] + '_' + name + '.png')
                os.makedirs(os.path.dirname(sc.render.filepath), exist_ok=True)
                bpy.ops.render.render(write_still=True)
        except Exception as e:
            print('[kit] close-ups failed:', e)

    meta = dict(id=it['id'], cat=it['cat'], size=dims, tris=after, tris_modelled=before,
                materials={m.name: m.get('tg_hex', '') for o in everything for m in o.data.materials if m}, marks=marks)
    if parts_meta:
        meta['parts'] = parts_meta
        meta['insides'] = insides_meta
    with open(os.path.join(out, it['id'] + '.json'), 'w', encoding='utf-8') as f:
        json.dump(meta, f, indent=1)
    print('[kit] DONE %s: %d triangles (modelled %d), size %s m, %d materials -> %s' % (
        it['id'], after, before, dims, len(meta['materials']), glb))
