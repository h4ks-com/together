"""The supermarket's cold cases and front-of-store fittings: a multideck chiller, an upright three-door freezer, a chest
freezer with sliding lids, a serve-over deli counter, a glass-door drinks fridge, a checkout desk, automatic sliding
entrance doors and the stock room's swing doors. A modern, friendly neighbourhood supermarket, painted in the same warm
cream and mint as the corner shop (shopkit.py). Real sizes in metres, standing on z = 0, front towards -y.

    import cat_kit as K, smkit_cold
    tk = K.start('sm_chiller'); smkit_cold.sm_chiller(tk); K.finish()

Spaces (K.inside), moving parts (K.part) and marks (K.mark) are named as the game looks for them; see each builder.
"""
import math
import bmesh
import bpy
from mathutils import Vector
import cat_kit as K
import tk


def _c():
    return tk.col('item')


def mats():
    M = tk.mat
    return dict(
        cream=M('paint_sm_cream', '#F7EFE3', rough=0.55, paint=0.03, scale=5),
        mint=M('paint_sm_mint', '#BFE3D0', rough=0.55, paint=0.04, scale=5),
        sage=M('paint_sm_sage', '#8FC2AE', rough=0.5, paint=0.04, scale=5),
        white=M('paint_sm_white', '#FBF8F3', rough=0.5, paint=0.02, scale=5),
        frame=M('paint_sm_frame', '#8E8A94', rough=0.5, paint=0.03, scale=5),
        steel=M('metal_sm_steel', '#CDD2D6', rough=0.32, paint=0.02, scale=6),
        alu=M('metal_sm_alu', '#D9DDE0', rough=0.35, paint=0.02, scale=6),
        chrome=M('metal_chrome', '#DDE2E6', rough=0.15, paint=0.01),
        wire=M('metal_sm_wire', '#E4E6E8', rough=0.3, paint=0.01),
        dark=M('plastic_sm_dark', '#4A4752', rough=0.55, paint=0.02),
        grille=M('metal_sm_grille', '#5E5D66', rough=0.5, paint=0.02),
        rubber=M('rubber_black', '#2A2A2E', rough=0.8, paint=0.02),
        glass=M('glass_clear', '#EAF6FF', rough=0.05, paint=0.0),
        bulb=M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0),
        header=M('lamp_sm_header', '#EFFFF7', rough=0.4, paint=0.0, emit='#DDF7EA', emit_strength=2.5),
        strip=M('plastic_sm_strip', '#9ED2BE', rough=0.45, paint=0.02),
        ticket=M('paper_sm_ticket', '#FFF9EC', rough=0.9, paint=0.02),
        promo=M('paper_sm_promo', '#FFD86B', rough=0.9, paint=0.02),
        bumper=M('plastic_sm_bumper', '#E9E3D8', rough=0.5, paint=0.02),
        oak=M('wood_sm_oak', '#C99A66', rough=0.6, paint=0.06, scale=5),
    )


# ---------------------------------------------------------------------------------------------- helpers

def bx(n, x0, y0, z0, x1, y1, z1, m, bev=0.003, segs=2):
    """A bevelled box between two corners given in any order (the bevel never more than the thinnest side allows)."""
    x0, x1 = sorted((x0, x1)); y0, y1 = sorted((y0, y1)); z0, z1 = sorted((z0, z1))
    bev = min(bev, 0.45 * min(x1 - x0, y1 - y0, z1 - z0))
    return tk.box(n, x0, y0, z0, x1, y1, z1, m, _c(), bevel=bev if bev > 0.0002 else 0.0, segs=segs)


def mesh(name, bm, mat, smooth=40):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    _c().objects.link(ob)
    for mm in (mat if isinstance(mat, (list, tuple)) else [mat]):
        if mm is not None:
            me.materials.append(mm)
    if smooth:
        tk.autosmooth(ob, smooth)
    return ob


def prism(name, poly, a0, a1, mat, axis='x', bev=0.0, segs=2, sharp=25):
    """A flat outline pushed through from a0 to a1. axis 'x': the outline is (y, z); 'y': (x, z); 'z': (x, y).
    bev rounds the edges sharper than `sharp` degrees (the outline's corners and its two faces' rims)."""
    bm = bmesh.new()

    def at(u, v, t):
        return (t, u, v) if axis == 'x' else (u, t, v) if axis == 'y' else (u, v, t)
    A = [bm.verts.new(at(u, v, a0)) for u, v in poly]
    B = [bm.verts.new(at(u, v, a1)) for u, v in poly]
    n = len(poly)
    for i in range(n):
        bm.faces.new((A[i], A[(i + 1) % n], B[(i + 1) % n], B[i]))
    bm.faces.new(list(reversed(A)))
    bm.faces.new(B)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bev > 0:
        lim = math.radians(sharp)
        es = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > lim]
        bmesh.ops.bevel(bm, geom=es, offset=bev, segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True)
    return mesh(name, bm, mat, 35)


def curved_sheet(name, pts, x0, x1, thick, mat):
    """A bent sheet (curved glass, a bent steel nosing): `pts` is its centre line in (y, z), pushed along x from x0 to
    x1, `thick` through. A closed thin shell."""
    P = [Vector((0, y, z)) for y, z in pts]
    n = len(P)
    off = []
    for i in range(n):
        a, b = P[max(i - 1, 0)], P[min(i + 1, n - 1)]
        t = (b - a).normalized()
        off.append(Vector((0, -t.z, t.y)) * (thick / 2))
    outline = [(p.y + o.y, p.z + o.z) for p, o in zip(P, off)] + [(p.y - o.y, p.z - o.z) for p, o in reversed(list(zip(P, off)))]
    bm = bmesh.new()
    A = [bm.verts.new((x0, u, v)) for u, v in outline]
    B = [bm.verts.new((x1, u, v)) for u, v in outline]
    m = len(outline)
    for i in range(m):
        bm.faces.new((A[i], A[(i + 1) % m], B[(i + 1) % m], B[i]))
    # the two ends as strips of quads (the outline is long and thin and bends)
    for E in (A, B):
        for i in range(n - 1):
            j = m - 1 - i
            bm.faces.new((E[i], E[i + 1], E[j - 1], E[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return mesh(name, bm, mat, 50)


def screw(x, y, z, m, axis='y', s=-1, r=0.0035):
    """A domed screw head on a face looking along `axis` (s = which way it looks)."""
    if axis == 'y':
        return tk.blob('screw', (x, y + s * r * 0.15, z), (r, r * 0.45, r), m, _c(), segs=8, rings=4)
    if axis == 'x':
        return tk.blob('screw', (x + s * r * 0.15, y, z), (r * 0.45, r, r), m, _c(), segs=8, rings=4)
    return tk.blob('screw', (x, y, z + s * r * 0.15), (r, r, r * 0.45), m, _c(), segs=8, rings=4)


def price_strip(x0, x1, yf, z, m, k=0, out=0.016, h=0.045, step=0.3):
    """A ticket channel along a shelf's front edge (yf) with its top at about z: the coloured extrusion, paper tickets
    in it and a clear cover over them."""
    q = [bx('strip', x0, yf - out + 0.002, z - h, x1, yf + 0.002, z + 0.006, m['strip'], bev=0.003)]
    nt = max(1, int((x1 - x0) / step))
    for i in range(nt):
        x = x0 + (x1 - x0) * (i + 0.5) / nt
        q.append(bx('ticket', x - 0.035, yf - out + 0.0005, z - h + 0.006, x + 0.035, yf - out + 0.0025, z - 0.004,
                    m['promo'] if (i + k) % 4 == 1 else m['ticket'], bev=0))
    q.append(bx('strip_cover', x0 + 0.002, yf - out - 0.0025, z - h + 0.002, x1 - 0.002, yf - out + 0.0005, z + 0.004, m['glass'], bev=0.001, segs=1))
    return q


def wire_shelf(x0, x1, y0, y1, z, m, pitch=0.04, r=0.0032):
    """A wire shelf: a stout rod frame, wires running front to back across it, two cross bars under them, a front
    fence and a ticket strip on the front edge. Its top (the wires) at z."""
    w = m['wire']
    q = []
    zr = z - r
    for (a, b) in (((x0, y0, zr), (x1, y0, zr)), ((x0, y1, zr), (x1, y1, zr)), ((x0, y0, zr), (x0, y1, zr)), ((x1, y0, zr), (x1, y1, zr))):
        q.append(tk.rod('shelf_frame', a, b, r * 1.5, w, _c(), segs=6))
    n = max(2, int((x1 - x0) / pitch))
    for i in range(1, n):
        x = x0 + (x1 - x0) * i / n
        q.append(tk.rod('shelf_wire', (x, y0, z - r * 0.6), (x, y1, z - r * 0.6), r * 0.6, w, _c(), segs=5))
    for yy in (y0 + (y1 - y0) * 0.33, y0 + (y1 - y0) * 0.66):
        q.append(tk.rod('shelf_bar', (x0, yy, zr - r * 1.6), (x1, yy, zr - r * 1.6), r, w, _c(), segs=6))
    # a low fence along the front so bottles stand
    q.append(tk.rod('shelf_fence', (x0, y0 + 0.004, z + 0.05), (x1, y0 + 0.004, z + 0.05), r, w, _c(), segs=6))
    for i in range(0, n + 1, 3):
        x = x0 + (x1 - x0) * i / n
        q.append(tk.rod('fence_post', (x, y0 + 0.004, zr), (x, y0 + 0.004, z + 0.05), r * 0.6, w, _c(), segs=5))
    q.append(bx('strip', x0, y0 - 0.012, z - 0.03, x1, y0 - 0.002, z + 0.004, m['strip'], bev=0.002))
    nt = max(1, int((x1 - x0) / 0.22))
    for i in range(nt):
        x = x0 + (x1 - x0) * (i + 0.5) / nt
        q.append(bx('ticket', x - 0.03, y0 - 0.0135, z - 0.026, x + 0.03, y0 - 0.0118, z, m['promo'] if i % 3 == 1 else m['ticket'], bev=0))
    return q


def slats(x0, x1, y, z0, z1, n, m, back, depth=0.02):
    """A louvred grille on a face at y (front towards -y): a dark hollow behind n tilted slats."""
    q = [bx('grille_back', x0, y + 0.004, z0, x1, y + depth, z1, back, bev=0)]
    h = (z1 - z0) / n
    for i in range(n):
        za = z0 + h * i
        s = bx('slat', x0, y - 0.002, za + h * 0.2, x1, y + 0.004, za + h * 0.8, m, bev=0.0012, segs=1)
        tk.rot(s, rx=-25)
        q.append(s)
    return q


# ---------------------------------------------------------------------------------------------- the multideck chiller

def sm_chiller(tk_):
    """Open-fronted multideck chiller for the back wall, 1.875 wide, 2.05 high, 1.05 deep. A base well behind a riser
    with the return-air grille along its top, four shelves stepping back as they go up (each with a ticket strip, a
    clear fence and an LED strip under its nose), a lit canopy with the air-curtain grille under it, glass ends in
    mint frames, a roll-down night blind in its cassette under the canopy, hooks on the riser to catch it, a kick plate.
    Spaces: shelf_0 (the well) .. shelf_4 (the top shelf)."""
    m = mats()
    W, D, H = 1.875, 1.05, 2.05
    hw, yf, yb = W / 2, -D / 2, D / 2
    et = 0.05
    xi = hw - et

    def fy(z):            # the line the slanted front stiles follow, from (y -0.44, z 0.72) to (-0.28, 1.80)
        return -0.44 + (z - 0.72) * (0.16 / 1.08)

    # the two ends: mint frames with glass in them
    for s in (-1, 1):
        a0, a1 = sorted((s * hw, s * xi))
        prism('end_low', [(yb, 0.0), (yf, 0.0), (yf, 0.60), (-0.44, 0.72), (yb, 0.72)], a0, a1, m['mint'], bev=0.008)
        prism('end_rear', [(0.30, 0.72), (yb, 0.72), (yb, 1.80), (0.30, 1.80)], a0, a1, m['mint'], bev=0.006)
        prism('end_top', [(0.30, 1.80), (-0.28, 1.80), (-0.345, 1.86), (-0.345, H), (yb, H), (yb, 1.80)], a0, a1, m['mint'], bev=0.008)
        prism('end_stile', [(-0.44, 0.72), (-0.38, 0.72), (-0.22, 1.80), (-0.28, 1.80)], a0, a1, m['mint'], bev=0.006)
        g = s * (hw - et / 2)
        prism('end_glass', [(0.31, 0.712), (-0.392, 0.712), (-0.232, 1.808), (0.31, 1.808)], g - 0.004, g + 0.004, m['glass'])
        # a rubber glazing bead round the glass, both faces
        for f in (-1, 1):
            gx = g + f * 0.0055
            for (ya, za, yb_, zb_) in ((-0.38, 0.72, 0.30, 0.728), (-0.38, 1.792, 0.30, 1.80)):
                bx('bead', gx - 0.0015, ya, za, gx + 0.0015, yb_, zb_, m['rubber'], bev=0)
            bx('bead', gx - 0.0015, 0.292, 0.72, gx + 0.0015, 0.30, 1.80, m['rubber'], bev=0)
            sl = bx('bead', gx - 0.0015, -0.384, 0.72, gx + 0.0015, -0.376, 1.81, m['rubber'], bev=0)
            sh = 0.16 / 1.08
            for v in sl.data.vertices:
                v.co.y += (v.co.z - 0.72) * sh
        # screws holding the end to the base
        for (yy, zz) in ((-0.45, 0.08), (0.0, 0.08), (0.45, 0.08), (-0.45, 0.5), (0.45, 0.5)):
            screw(s * hw, yy, zz, m['alu'], axis='x', s=s)

    # the base: kick plate, the riser with a bumper, the return-air grille on top of it, the well
    tk_.box('plinth', -xi, yf + 0.03, 0.0, xi, yb - 0.012, 0.12, m['dark'], _c())
    bx('kick', -xi + 0.004, yf + 0.022, 0.012, xi - 0.004, yf + 0.03, 0.112, m['steel'], bev=0.0015, segs=1)
    for i in range(7):
        x = -xi + 0.06 + i * (2 * xi - 0.12) / 6
        for zz in (0.03, 0.095):
            screw(x, yf + 0.022, zz, m['chrome'])
    bx('riser', -xi, yf, 0.12, xi, yf + 0.025, 0.575, m['cream'], bev=0.006)
    bx('bumper', -xi, yf - 0.026, 0.33, xi, yf + 0.004, 0.40, m['bumper'], bev=0.012, segs=3)
    bx('bumper_insert', -xi + 0.012, yf - 0.031, 0.356, xi - 0.012, yf - 0.02, 0.374, m['rubber'], bev=0.004)
    price_strip(-xi + 0.01, xi - 0.01, yf, 0.555, m, k=3, out=0.014, h=0.04)
    bx('grille_frame', -xi, yf, 0.575, xi, yf + 0.09, 0.59, m['grille'], bev=0.003)
    bx('grille_hollow', -xi + 0.012, yf + 0.012, 0.586, xi - 0.012, yf + 0.078, 0.592, m['rubber'], bev=0)
    for k in range(int((2 * xi - 0.03) / 0.022)):
        x = -xi + 0.02 + k * 0.022
        bx('grille_rib', x - 0.0025, yf + 0.012, 0.589, x + 0.0025, yf + 0.078, 0.600, m['grille'], bev=0)
    for yy in (yf + 0.012, yf + 0.045, yf + 0.074):
        bx('grille_bar', -xi + 0.012, yy, 0.592, xi - 0.012, yy + 0.004, 0.601, m['grille'], bev=0)
    # the blind's catch hooks on the riser
    for x in (-0.6, 0.0, 0.6):
        bx('hook_plate', x - 0.02, yf - 0.004, 0.43, x + 0.02, yf + 0.001, 0.47, m['alu'], bev=0.002)
        tk.arc('blind_hook', (x, yf - 0.016, 0.455), 0.011, 180, 360, 0.0028, m['alu'], _c(), plane='yz', steps=8, segs=6)
    bx('riser_inner', -xi, yf + 0.09, 0.33, xi, yf + 0.105, 0.60, m['white'], bev=0.003)
    tk_.box('base_body', -xi, yf + 0.025, 0.12, xi, yb - 0.012, 0.30, m['cream'], _c())
    bx('well_floor', -xi, yf + 0.105, 0.30, xi, 0.30, 0.33, m['white'], bev=0.003)
    bx('deck', -xi + 0.01, yf + 0.115, 0.33, xi - 0.01, 0.29, 0.342, m['steel'], bev=0.003)
    for k in range(9):
        yy = yf + 0.14 + k * (0.29 - yf - 0.17) / 8
        bx('deck_rib', -xi + 0.02, yy - 0.004, 0.342, xi - 0.02, yy + 0.004, 0.348, m['steel'], bev=0.0015, segs=1)

    # the back: outer skin, lining, three slotted uprights
    bx('back_skin', -hw, yb - 0.012, 0.0, hw, yb, H, m['cream'], bev=0.004)
    bx('back_panel', -xi, 0.30, 0.33, xi, 0.32, 1.80, m['white'], bev=0.003)
    tk_.box('duct', -xi, 0.32, 0.30, xi, yb - 0.012, 1.80, m['white'], _c())
    ups = (-xi + 0.06, 0.0, xi - 0.06)
    for x in ups:
        bx('upright', x - 0.018, 0.284, 0.345, x + 0.018, 0.30, 1.79, m['steel'], bev=0.002)
        z = 0.40
        while z < 1.75:
            bx('slot', x - 0.006, 0.2825, z, x + 0.006, 0.2845, z + 0.02, m['dark'], bev=0)
            z += 0.045

    # the four shelves, stepping back up the slant
    zs = [0.88, 1.10, 1.32, 1.54]
    for k, z in enumerate(zs):
        f = fy(z) - 0.03
        bx('shelf', -xi + 0.004, f, z - 0.022, xi - 0.004, 0.282, z, m['white'], bev=0.004)
        bx('shelf_nose', -xi + 0.004, f - 0.004, z - 0.034, xi - 0.004, f + 0.01, z, m['white'], bev=0.003)
        price_strip(-xi + 0.006, xi - 0.006, f - 0.004, z - 0.006, m, k=k)
        bx('fence', -xi + 0.008, f + 0.004, z, xi - 0.008, f + 0.008, z + 0.045, m['glass'], bev=0.0012, segs=1)
        for x in (-xi + 0.02, xi - 0.02):
            bx('fence_end', x - 0.003, f + 0.004, z, x + 0.003, f + 0.06, z + 0.045, m['glass'], bev=0.0012, segs=1)
        bx('shelf_led', -xi + 0.02, f + 0.012, z - 0.03, xi - 0.02, f + 0.026, z - 0.024, m['bulb'], bev=0.001, segs=1)
        for x in ups:
            prism('bracket', [(0.284, z - 0.022), (0.284, z - 0.16), (0.24, z - 0.16), (0.04, z - 0.022)], x - 0.003, x + 0.003, m['steel'], bev=0.0012, segs=1)
            screw(x, f + 0.03, z + 0.0005, m['chrome'], axis='z', s=1, r=0.003)
        top = zs[k + 1] - 0.06 if k + 1 < len(zs) else 1.70
        K.inside('shelf_%d' % (k + 1), (-xi + 0.03, f + 0.012, z), (xi - 0.03, 0.27, top))
    K.inside('shelf_0', (-xi + 0.03, yf + 0.12, 0.348), (xi - 0.03, 0.28, 0.80))

    # the canopy: fascia with a ticket rail, the light, the air-curtain grille, the night blind in its cassette
    bx('canopy', -xi, -0.33, 1.80, xi, yb - 0.012, H, m['cream'], bev=0.006)
    bx('fascia', -xi, -0.345, 1.83, xi, -0.328, H - 0.004, m['mint'], bev=0.008)
    bx('fascia_rail', -xi + 0.02, -0.353, 1.855, xi - 0.02, -0.343, 1.895, m['strip'], bev=0.003)
    bx('fascia_panel', -xi + 0.06, -0.351, 1.915, xi - 0.06, -0.343, 2.025, m['cream'], bev=0.004)
    bx('light_housing', -xi + 0.01, -0.285, 1.782, xi - 0.01, -0.21, 1.80, m['alu'], bev=0.003)
    bx('light', -xi + 0.02, -0.277, 1.776, xi - 0.02, -0.218, 1.783, m['bulb'], bev=0.002, segs=1)
    bx('air_grille', -xi, -0.205, 1.788, xi, -0.06, 1.80, m['grille'], bev=0.002)
    bx('air_hollow', -xi + 0.01, -0.195, 1.785, xi - 0.01, -0.07, 1.79, m['rubber'], bev=0)
    for k in range(int((2 * xi - 0.03) / 0.04)):
        x = -xi + 0.025 + k * 0.04
        bx('air_rib', x - 0.003, -0.195, 1.781, x + 0.003, -0.07, 1.789, m['grille'], bev=0)
    bx('blind_cassette', -xi + 0.006, -0.345, 1.735, xi - 0.006, -0.29, 1.80, m['alu'], bev=0.018, segs=3)
    for s in (-1, 1):
        bx('cassette_cap', s * xi, -0.35, 1.73, s * (xi - 0.02), -0.285, 1.80, m['dark'], bev=0.01)
    bx('blind_slot', -xi + 0.03, -0.333, 1.733, xi - 0.03, -0.303, 1.737, m['rubber'], bev=0)
    bx('blind_bar', -xi + 0.03, -0.331, 1.721, xi - 0.03, -0.305, 1.734, m['alu'], bev=0.004)
    tk.arc('blind_pull', (0.0, -0.318, 1.722), 0.022, 180, 360, 0.0045, m['dark'], _c(), plane='xz', steps=10, segs=6)

    K.centre(0, 0)
    K.mark('front', (0, -0.9, 0))


# ---------------------------------------------------------------------------------------------- glass doors

def glass_door(name, a, b, z0, z1, yf, t, hinge, m, frame, angle=100, stile=0.05, top=0.06, bottom=0.09, handle_len=None):
    """A cold-case glass door standing in front of y = yf (its front face at yf - t): a bevelled frame, a sealed
    double-glazed unit (two panes, a dark spacer round the edge between them), a magnetic gasket on the back, a
    full-height bar handle on three standoffs on the opening side. hinge 'L' or 'R'. Hands it to K.part."""
    yo = yf - t
    hs = stile * 0.9
    sl = hs if hinge == 'L' else stile * 1.2
    sr = stile * 1.2 if hinge == 'L' else hs
    q = [bx(name, a, yo, z0, a + sl, yf, z1, frame, bev=0.006),
         bx('door_stile', b - sr, yo, z0, b, yf, z1, frame, bev=0.006),
         bx('door_rail', a + sl - 0.004, yo, z1 - top, b - sr + 0.004, yf, z1, frame, bev=0.006),
         bx('door_rail', a + sl - 0.004, yo, z0, b - sr + 0.004, yf, z0 + bottom, frame, bev=0.006)]
    gx0, gx1, gz0, gz1 = a + sl - 0.02, b - sr + 0.02, z0 + bottom - 0.02, z1 - top + 0.02
    for (p0, p1) in ((yo + 0.006, yo + 0.012), (yf - 0.016, yf - 0.010)):
        q.append(bx('pane', gx0, p0, gz0, gx1, p1, gz1, m['glass'], bev=0.0015, segs=1))
    sp = 0.012
    for (u0, u1, v0, v1) in ((gx0 + 0.02, gx1 - 0.02, gz0 + 0.02, gz0 + 0.02 + sp), (gx0 + 0.02, gx1 - 0.02, gz1 - 0.02 - sp, gz1 - 0.02),
                             (gx0 + 0.02, gx0 + 0.02 + sp, gz0 + 0.02, gz1 - 0.02), (gx1 - 0.02 - sp, gx1 - 0.02, gz0 + 0.02, gz1 - 0.02)):
        q.append(bx('spacer', u0, yo + 0.013, v0, u1, yf - 0.017, v1, m['dark'], bev=0))
    g = 0.012
    for (u0, u1, v0, v1) in ((a + 0.01, b - 0.01, z0 + 0.01, z0 + 0.01 + g), (a + 0.01, b - 0.01, z1 - 0.01 - g, z1 - 0.01),
                             (a + 0.01, a + 0.01 + g, z0 + 0.01, z1 - 0.01), (b - 0.01 - g, b - 0.01, z0 + 0.01, z1 - 0.01)):
        q.append(bx('gasket', u0, yf, v0, u1, yf + 0.006, v1, m['rubber'], bev=0.002, segs=1))
    hx = (b - sr / 2) if hinge == 'L' else (a + sl / 2)
    L = handle_len if handle_len else (z1 - z0) - 0.3
    hz0, hz1 = (z0 + z1) / 2 - L / 2, (z0 + z1) / 2 + L / 2
    q.append(bx('handle', hx - 0.013, yo - 0.058, hz0, hx + 0.013, yo - 0.036, hz1, m['chrome'], bev=0.009, segs=3))
    for zz in (hz0 + 0.04, (hz0 + hz1) / 2, hz1 - 0.04):
        q.append(bx('handle_post', hx - 0.009, yo - 0.04, zz - 0.012, hx + 0.009, yo, zz + 0.012, m['chrome'], bev=0.004))
        q.append(tk.cyl('handle_boss', hx, yo - 0.002, zz - 0.003, zz + 0.003, 0.003, 0.003, m['dark'], _c(), segs=8))
    hx_ = a if hinge == 'L' else b
    K.part(name, q, kind='door', hinge=(hx_, yf - t / 2, z0), angle=angle)
    # the hinge pins top and bottom stay on the cabinet
    px = a + 0.012 if hinge == 'L' else b - 0.012
    tk.cyl('hinge_pin', px, yf - t / 2, z0 - 0.012, z0 - 0.001, 0.008, 0.008, m['chrome'], _c(), segs=12)
    tk.cyl('hinge_pin', px, yf - t / 2, z1 + 0.001, z1 + 0.012, 0.008, 0.008, m['chrome'], _c(), segs=12)
    return q


def _uprights(xs, y, z0, z1, m, step=0.064):
    for x in xs:
        bx('upright', x - 0.012, y - 0.012, z0, x + 0.012, y, z1, m['steel'], bev=0.002)
        z = z0 + 0.04
        while z < z1 - 0.03:
            bx('slot', x - 0.004, y - 0.0135, z, x + 0.004, y - 0.0115, z + 0.018, m['dark'], bev=0)
            z += step


def _hang(x0, x1, yb, z, m):
    """The two hooks at the back corners of a wire shelf, into the uprights."""
    for x in (x0 + 0.01, x1 - 0.01):
        tk.rod('shelf_hook', (x, yb - 0.004, z - 0.004), (x, yb + 0.022, z - 0.004), 0.003, m['wire'], _c(), segs=5)
        tk.rod('shelf_hook', (x, yb + 0.022, z - 0.004), (x, yb + 0.022, z + 0.02), 0.003, m['wire'], _c(), segs=5)


# ---------------------------------------------------------------------------------------------- the upright freezer

def sm_freezer_upright(tk_):
    """Upright freezer, 2.3 wide, 2.05 high, 0.9 deep: three glass doors (door_1 hinged on the left, door_2 on the left,
    door_3 on the right, so the handles of 2 and 3 meet in the middle), each with a full-height handle and a mint frame;
    a lit header with a temperature display; LED strips down the mullions; a louvred grille along the foot. Behind each
    door five wire shelves: spaces shelf_<door>_<n>, door 1..3, n 0 (bottom) .. 4."""
    m = mats()
    disp = tk.mat('lamp_sm_display', '#A8F0FF', rough=0.4, paint=0.0, emit='#8FE8FF', emit_strength=2.0)
    W, H = 2.3, 2.05
    hw = W / 2
    yd, yc, yb = -0.45, -0.405, 0.45          # door front, cabinet front, back
    st = 0.045
    xi = hw - st
    z0, z1 = 0.17, 1.84
    # the cabinet
    for s in (-1, 1):
        bx('side', s * hw, yc, 0.0, s * xi, yb, H, m['cream'], bev=0.008)
        bx('side_lining', s * xi, yc + 0.03, z0, s * (xi - 0.012), 0.42, z1, m['white'], bev=0.002)
        for zz in (0.3, 1.0, 1.7):
            screw(s * hw, 0.38, zz, m['alu'], axis='x', s=s)
    bx('back', -xi, 0.432, 0.0, xi, yb, H, m['cream'], bev=0.004)
    bx('back_lining', -xi, 0.415, z0, xi, 0.432, z1, m['white'], bev=0.002)
    bx('top', -hw, yc, H - 0.02, hw, yb, H, m['cream'], bev=0.008)
    tk_.box('plinth', -xi, yc + 0.03, 0.0, xi, yb - 0.02, 0.15, m['dark'], _c())
    bx('base_rail', -xi, yc - 0.004, 0.14, xi, yc + 0.03, z0, m['cream'], bev=0.004)
    slats(-xi + 0.01, xi - 0.01, yc + 0.005, 0.03, 0.135, 5, m['grille'], m['rubber'])
    bx('grille_frame', -xi, yc - 0.002, 0.02, xi, yc + 0.01, 0.03, m['grille'], bev=0.002)
    for x in (-xi + 0.06, xi - 0.06):
        for yy in (yc + 0.06, yb - 0.06):
            tk.lathe('foot', [(0.0, 0.0), (0.022, 0.0), (0.024, 0.006), (0.012, 0.012), (0.01, 0.03)], (x, yy, 0), m['chrome'], _c(), segs=14, resample=0)
    bx('floor', -xi, yc + 0.03, 0.15, xi, 0.415, z0 + 0.012, m['white'], bev=0.003)
    bx('ceiling', -xi, yc + 0.03, z1 - 0.012, xi, 0.415, z1 + 0.04, m['white'], bev=0.003)
    bx('frame_top', -xi, yc - 0.002, z1, xi, yc + 0.035, 1.86, m['cream'], bev=0.004)
    # the lit header: a mint frame round a glowing panel, the temperature display at its right
    bx('header', -hw, yc - 0.01, 1.86, hw, -0.36, H - 0.02, m['cream'], bev=0.008)
    for (u0, u1, v0, v1) in ((-hw + 0.04, hw - 0.04, 1.875, 1.895), (-hw + 0.04, hw - 0.04, 2.005, 2.025),
                             (-hw + 0.04, -hw + 0.06, 1.875, 2.025), (hw - 0.06, hw - 0.04, 1.875, 2.025)):
        bx('header_trim', u0, yc - 0.028, v0, u1, yc - 0.01, v1, m['mint'], bev=0.005)
    bx('header_light', -hw + 0.058, yc - 0.018, 1.893, hw - 0.058, yc - 0.012, 2.007, m['header'], bev=0.002, segs=1)
    bx('display_case', hw - 0.26, yc - 0.03, 1.915, hw - 0.1, yc - 0.017, 1.965, m['dark'], bev=0.004)
    bx('display', hw - 0.245, yc - 0.0315, 1.925, hw - 0.17, yc - 0.029, 1.955, disp, bev=0)
    for i in range(2):
        bx('display_key', hw - 0.155, yc - 0.033, 1.925 + i * 0.018, hw - 0.12, yc - 0.03, 1.937 + i * 0.018, m['steel'], bev=0.002, segs=1)
    # the doors and what is behind them
    gap = 0.008
    dw = (2 * xi - 2 * gap) / 3
    hinges = ('L', 'L', 'R')
    edges = []
    for i in range(3):
        a = -xi + i * (dw + gap)
        edges.append((a, a + dw))
    for i, (a, b) in enumerate(edges):
        glass_door('door_%d' % (i + 1), a, b, z0, z1, yc, yc - yd, hinges[i], m, m['mint'], angle=100)
    # mullions behind the joins, each with an LED strip shining in
    for i in range(2):
        xm = (edges[i][1] + edges[i + 1][0]) / 2
        bx('mullion', xm - 0.04, yc, z0, xm + 0.04, yc + 0.035, z1, m['cream'], bev=0.004)
        bx('led_case', xm - 0.016, yc + 0.035, z0 + 0.04, xm + 0.016, yc + 0.05, z1 - 0.04, m['alu'], bev=0.003)
        bx('led', xm - 0.012, yc + 0.05, z0 + 0.05, xm + 0.012, yc + 0.054, z1 - 0.05, m['bulb'], bev=0.001, segs=1)
    for s in (-1, 1):
        bx('led_case', s * (xi - 0.012), yc + 0.04, z0 + 0.04, s * (xi - 0.026), yc + 0.072, z1 - 0.04, m['alu'], bev=0.003)
        bx('led', s * (xi - 0.026), yc + 0.045, z0 + 0.05, s * (xi - 0.03), yc + 0.067, z1 - 0.05, m['bulb'], bev=0.001, segs=1)
    ups = []
    for (a, b) in edges:
        ups += [a + 0.03, b - 0.03]
    _uprights(ups, 0.415, z0 + 0.02, z1 - 0.02, m)
    levels = [0.22, 0.54, 0.86, 1.18, 1.50]
    for i, (a, b) in enumerate(edges):
        x0, x1 = a + 0.045, b - 0.045
        for n, z in enumerate(levels):
            wire_shelf(x0, x1, -0.33, 0.37, z, m)
            _hang(x0, x1, 0.37, z, m)
            top = levels[n + 1] - 0.04 if n + 1 < len(levels) else z1 - 0.05
            K.inside('shelf_%d_%d' % (i + 1, n), (x0 + 0.01, -0.325, z), (x1 - 0.01, 0.365, top), part=None)
    K.centre(0, 0)
    K.mark('front', (0, -1.0, 0))


# ---------------------------------------------------------------------------------------------- the drinks fridge

def sm_drinks_fridge(tk_):
    """Single glass-door drinks fridge, 0.7 wide, 2.05 high, 0.75 deep: a lit header panel, one glass door hinged on
    the left with a long bar handle and a lock, five wire shelves (spaces shelf_0 at the bottom .. shelf_4), LED strips
    down both sides inside, a louvred grille at the foot, a thermostat in the ceiling."""
    m = mats()
    W, H = 0.7, 2.05
    hw = W / 2
    yd, yc, yb = -0.375, -0.33, 0.375
    st = 0.04
    xi = hw - st
    z0, z1 = 0.15, 1.80
    for s in (-1, 1):
        bx('side', s * hw, yc, 0.0, s * xi, yb, H, m['mint'], bev=0.008)
        bx('side_lining', s * xi, yc + 0.03, z0, s * (xi - 0.01), 0.35, z1, m['white'], bev=0.002)
        bx('led_case', s * (xi - 0.01), yc + 0.04, z0 + 0.05, s * (xi - 0.024), yc + 0.07, z1 - 0.06, m['alu'], bev=0.003)
        bx('led', s * (xi - 0.024), yc + 0.045, z0 + 0.06, s * (xi - 0.028), yc + 0.065, z1 - 0.07, m['bulb'], bev=0.001, segs=1)
    bx('back', -xi, 0.355, 0.0, xi, yb, H, m['mint'], bev=0.004)
    bx('back_lining', -xi, 0.34, z0, xi, 0.355, z1, m['white'], bev=0.002)
    bx('top', -hw, yc, H - 0.02, hw, yb, H, m['mint'], bev=0.008)
    tk_.box('plinth', -xi, yc + 0.03, 0.0, xi, yb - 0.02, 0.13, m['dark'], _c())
    bx('base_rail', -xi, yc - 0.004, 0.13, xi, yc + 0.03, z0, m['mint'], bev=0.004)
    slats(-xi + 0.01, xi - 0.01, yc + 0.005, 0.025, 0.12, 4, m['grille'], m['rubber'])
    bx('grille_frame', -xi, yc - 0.002, 0.015, xi, yc + 0.01, 0.025, m['grille'], bev=0.002)
    for x in (-xi + 0.05, xi - 0.05):
        for yy in (yc + 0.05, yb - 0.05):
            tk.lathe('foot', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.006), (0.011, 0.012), (0.009, 0.025)], (x, yy, 0), m['chrome'], _c(), segs=12, resample=0)
    bx('floor', -xi, yc + 0.03, 0.13, xi, 0.34, z0 + 0.012, m['white'], bev=0.003)
    bx('ceiling', -xi, yc + 0.03, z1 - 0.012, xi, 0.34, z1 + 0.03, m['white'], bev=0.003)
    tk.lathe('thermostat', [(0.0, 0.0), (0.022, 0.0), (0.024, -0.006), (0.02, -0.02), (0.0, -0.022)], (0.15, 0.2, z1 - 0.012), m['white'], _c(), segs=16, resample=0)
    bx('thermo_box', 0.08, 0.15, z1 - 0.04, 0.22, 0.32, z1 - 0.012, m['white'], bev=0.006)
    # the lit header
    bx('header', -hw, yd + 0.012, z1 + 0.012, hw, yc + 0.06, H - 0.02, m['mint'], bev=0.008)
    for (u0, u1, v0, v1) in ((-hw + 0.03, hw - 0.03, z1 + 0.035, z1 + 0.05), (-hw + 0.03, hw - 0.03, H - 0.05, H - 0.035),
                             (-hw + 0.03, -hw + 0.045, z1 + 0.035, H - 0.035), (hw - 0.045, hw - 0.03, z1 + 0.035, H - 0.035)):
        bx('header_trim', u0, yd - 0.002, v0, u1, yd + 0.014, v1, m['cream'], bev=0.004)
    bx('header_light', -hw + 0.044, yd + 0.006, z1 + 0.048, hw - 0.044, yd + 0.012, H - 0.048, m['header'], bev=0.002, segs=1)
    # the door and its lock
    q = glass_door('door', -xi - 0.035, xi + 0.035, z0 + 0.005, z1, yc, yc - yd, 'L', m, m['mint'], angle=105, stile=0.055)
    lx = xi + 0.035 - 0.033
    tk.lathe('lock', [(0.0, 0.0), (0.011, 0.0), (0.012, 0.004), (0.009, 0.008), (0.0, 0.009)], (lx, yd, z0 + 0.05), m['chrome'], _c(), segs=14, axis='y', resample=0)
    # five wire shelves
    levels = [0.20, 0.52, 0.84, 1.16, 1.46]
    x0, x1 = -xi + 0.025, xi - 0.025
    _uprights((x0 + 0.005, x1 - 0.005), 0.34, z0 + 0.02, z1 - 0.02, m)
    for n, z in enumerate(levels):
        wire_shelf(x0, x1, -0.27, 0.315, z, m)
        _hang(x0, x1, 0.315, z, m)
        top = levels[n + 1] - 0.04 if n + 1 < len(levels) else z1 - 0.05
        K.inside('shelf_%d' % n, (x0 + 0.01, -0.265, z), (x1 - 0.01, 0.31, top))
    K.centre(0, 0)
    K.mark('front', (0, -0.8, 0))


# ---------------------------------------------------------------------------------------------- the chest freezer

def rr_points(hx, hy, r, k=5):
    """The outline of a rounded rectangle (x, y), half sizes hx, hy, corner radius r, k steps round each corner."""
    r = max(0.002, min(r, hx * 0.999, hy * 0.999))
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for i in range(k + 1):
            a = math.radians(a0 + 90 * i / k)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def rr_turn(name, cx, cy, hx, hy, r, profile, mat, k=5, closed=False, caps=True, smooth=40):
    """A rounded-rectangle body 'turned' along a profile of (inset, z) points (like tk.lathe, but round a rounded
    rectangle): each point is a ring `inset` inside the outline (negative stands out) at height z. closed = the profile
    is a loop (a bumper's section); otherwise its two end rings are capped."""
    bm = bmesh.new()
    rings = []
    for (ins, z) in profile:
        rings.append([bm.verts.new((cx + x, cy + y, z)) for x, y in rr_points(hx - ins, hy - ins, r - ins, k)])
    n = len(rings[0])
    pairs = list(zip(rings[:-1], rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for r0, r1 in pairs:
        for i in range(n):
            bm.faces.new((r0[i], r0[(i + 1) % n], r1[(i + 1) % n], r1[i]))
    if not closed and caps:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return mesh(name, bm, mat, smooth)


def sm_freezer_chest(tk_):
    """Chest freezer, 1.9 long, 0.88 high, 0.95 deep: a rounded white body on a dark plinth, a mint bumper rail round it
    with a rubber insert, a ticket strip on the front, a thermometer, a vent at the right end; on the rim, aluminium
    tracks carrying two framed glass lids on two levels, so each slides over (lid_1, upper, slides right) or under
    (lid_2, lower, slides left) the other; in the well a wire divider. Spaces well_1 (left half) and well_2 (right)."""
    m = mats()
    bump = tk.mat('plastic_sm_mintbump', '#A9D9C4', rough=0.45, paint=0.03)
    disp = tk.mat('lamp_sm_display', '#A8F0FF', rough=0.4, paint=0.0, emit='#8FE8FF', emit_strength=2.0)
    hx, hy, r = 0.95, 0.475, 0.12
    zr = 0.826                       # the rim's top
    rin = 0.085                      # how far in the well's wall is
    rr_turn('body', 0, 0, hx, hy, r, [(0.035, 0.09), (0.006, 0.11), (0.0, 0.135), (0.0, 0.79), (0.004, 0.81), (0.014, 0.82),
                                      (0.03, zr), (0.07, zr), (0.08, 0.818), (rin, 0.80), (rin, 0.30), (rin + 0.006, 0.288),
                                      (rin + 0.02, 0.282)], m['white'], k=6)
    rr_turn('plinth', 0, 0, hx, hy, r, [(0.045, 0.0), (0.045, 0.095)], m['dark'], k=4)
    rr_turn('bumper', 0, 0, hx, hy, r, [(0.002, 0.57), (-0.016, 0.574), (-0.028, 0.588), (-0.03, 0.635), (-0.016, 0.648), (0.002, 0.652)],
            bump, k=6, closed=True)
    rr_turn('bumper_insert', 0, 0, hx, hy, r, [(-0.026, 0.602), (-0.034, 0.604), (-0.034, 0.618), (-0.026, 0.62)], m['rubber'], k=6, closed=True)
    price_strip(-hx + r, hx - r, -hy, 0.77, m, k=1, out=0.012, h=0.04)
    # thermometer and the compressor's vent
    bx('thermo', 0.55, -hy - 0.016, 0.68, 0.7, -hy + 0.004, 0.735, m['dark'], bev=0.006)
    bx('thermo_digits', 0.565, -hy - 0.0175, 0.692, 0.64, -hy - 0.015, 0.722, disp, bev=0)
    tk.cyl('thermo_light', 0.675, -hy - 0.012, 0.703, 0.711, 0.004, 0.004, m['bulb'], _c(), segs=8)
    bx('vent_back', hx - 0.004, -0.28, 0.14, hx + 0.002, 0.28, 0.36, m['rubber'], bev=0)
    for i in range(8):
        z = 0.15 + i * 0.026
        v = bx('vent_slat', hx - 0.002, -0.27, z, hx + 0.008, 0.27, z + 0.014, m['white'], bev=0.002, segs=1)
        tk.rot(v, ry=20)
    for (yy, zz) in ((-0.3, 0.37), (0.3, 0.37), (-0.3, 0.13), (0.3, 0.13)):
        screw(hx + 0.001, yy, zz, m['steel'], axis='x', s=1)
    tk.tube_path('cord', [(0.6, hy + 0.004, 0.2), (0.615, hy + 0.025, 0.16), (0.63, hy + 0.038, 0.06), (0.66, hy + 0.042, 0.008), (0.82, hy + 0.04, 0.006)],
                 0.0045, m['rubber'], _c(), segs=6)
    bx('cord_grommet', 0.585, hy - 0.002, 0.185, 0.615, hy + 0.012, 0.215, m['rubber'], bev=0.006)
    # the lid tracks along the front and back of the rim
    xa = hx - r + 0.02
    for s in (-1, 1):
        y0, y1 = sorted((s * (hy - 0.028), s * (hy - 0.09)))
        bx('track', -xa, y0, zr - 0.002, xa, y1, zr + 0.008, m['alu'], bev=0.002)
        yo = y0 if s < 0 else y1 - 0.006
        bx('track_lip', -xa, yo, zr + 0.006, xa, yo + 0.006, zr + 0.06, m['alu'], bev=0.002)
        ym = (y0 + y1) / 2
        bx('track_mid', -xa, ym - 0.002, zr + 0.006, xa, ym + 0.002, zr + 0.032, m['alu'], bev=0.001, segs=1)
        for sx in (-1, 1):
            bx('track_end', sx * xa, y0 - 0.003, zr - 0.002, sx * (xa + 0.04), y1 + 0.003, zr + 0.062, m['dark'], bev=0.006)
    # the two lids, modelled shut
    LY = hy - 0.05                   # half their depth (they run in the tracks)

    def lid(name, x0, x1, z0, grip):
        t, w = 0.022, 0.035
        q = [bx(name, x0, -LY, z0, x0 + w, LY, z0 + t, m['white'], bev=0.005),
             bx('lid_frame', x1 - w, -LY, z0, x1, LY, z0 + t, m['white'], bev=0.005),
             bx('lid_frame', x0 + w - 0.003, -LY, z0, x1 - w + 0.003, -LY + w, z0 + t, m['white'], bev=0.005),
             bx('lid_frame', x0 + w - 0.003, LY - w, z0, x1 - w + 0.003, LY, z0 + t, m['white'], bev=0.005),
             bx('lid_glass', x0 + w - 0.012, -LY + w - 0.012, z0 + 0.007, x1 - w + 0.012, LY - w + 0.012, z0 + 0.014, m['glass'], bev=0.0015, segs=1)]
        for (u0, u1, v0, v1) in ((x0 + w - 0.004, x1 - w + 0.004, -LY + w - 0.004, -LY + w), (x0 + w - 0.004, x1 - w + 0.004, LY - w, LY - w + 0.004),
                                 (x0 + w - 0.004, x0 + w, -LY + w, LY - w), (x1 - w, x1 - w + 0.004, -LY + w, LY - w)):
            q.append(bx('lid_seal', u0, v0, z0 + 0.014, u1, v1, z0 + 0.0175, m['rubber'], bev=0))
        gx = x0 + w / 2 if grip < 0 else x1 - w / 2
        if z0 > zr + 0.02:           # the upper lid: a raised grip bar across its end
            q.append(bx('lid_grip', gx - 0.012, -LY + 0.06, z0 + t - 0.002, gx + 0.012, LY - 0.06, z0 + t + 0.016, m['sage'], bev=0.008, segs=3))
        else:                        # the lower lid: a flush finger pull, so the other slides over it
            q.append(bx('lid_pull', gx - 0.01, -0.18, z0 + t - 0.004, gx + 0.01, 0.18, z0 + t + 0.0005, m['dark'], bev=0.003))
        for yy in (-LY + 0.004, LY - 0.004):         # the nylon runners under it
            for xx in (x0 + 0.06, x1 - 0.06):
                q.append(bx('lid_runner', xx - 0.03, yy - 0.004, z0 - 0.004, xx + 0.03, yy + 0.004, z0, m['dark'], bev=0.001, segs=1))
        return q

    K.part('lid_1', lid('lid_1', -xa + 0.006, 0.045, zr + 0.034, -1), kind='drawer', slide=(0.8, 0, 0))
    K.part('lid_2', lid('lid_2', -0.045, xa - 0.006, zr + 0.01, 1), kind='drawer', slide=(-0.8, 0, 0))
    # the wire divider across the middle of the well
    yd = hy - rin - 0.006
    zb, zt = 0.288, 0.775
    w = m['wire']
    tk.tube_path('divider_frame', [(0, -yd, zb), (0, -yd, zt), (0, yd, zt), (0, yd, zb)], 0.0045, w, _c(), segs=6)
    tk.rod('divider_foot', (0, -yd, zb + 0.004), (0, yd, zb + 0.004), 0.0045, w, _c(), segs=6)
    nv = 15
    for i in range(1, nv):
        yy = -yd + 2 * yd * i / nv
        tk.rod('divider_wire', (0, yy, zb), (0, yy, zt), 0.0025, w, _c(), segs=5)
    for i in range(1, 6):
        zz = zb + (zt - zb) * i / 6
        tk.rod('divider_wire', (0.003, -yd, zz), (0.003, yd, zz), 0.0025, w, _c(), segs=5)
    for s in (-1, 1):
        tk.arc('divider_hook', (0, s * (yd - 0.004), zt + 0.012), 0.012, 0, 180, 0.003, w, _c(), plane='yz', steps=6, segs=5)
    # a drain cap in the well floor
    tk.lathe('drain', [(0.0, 0.0), (0.03, 0.0), (0.032, 0.004), (0.024, 0.008), (0.0, 0.009)], (0.6, 0.25, 0.281), m['white'], _c(), segs=16, resample=0)
    zf = 0.284
    K.inside('well_1', (-hx + rin + 0.02, -hy + rin + 0.015, zf), (-0.015, hy - rin - 0.015, 0.79))
    K.inside('well_2', (0.015, -hy + rin + 0.015, zf), (hx - rin - 0.02, hy - rin - 0.015, 0.79))
    K.centre(0, 0)
    K.mark('front', (0, -0.9, 0))


# ---------------------------------------------------------------------------------------------- the deli counter

def sm_deli_counter(tk_):
    """Serve-over deli counter, 2.5 long, 1.3 high, 1.1 deep. Customer side (front, -y): a slatted oak front on a
    steel kick plate, a steel ledge with a ticket strip, curved front glass (it lifts on three hinges at the top) rising
    from a steel channel to the top rail, glass ends in curved steel frames on mint end panels; the top glass over the
    deck is the sneeze guard, lit by LED strips under its front and back rails. Inside, the chilled steel display deck
    (space 'deck') with an air grille along its front and price-tag spikes. Staff side (+y): a steel work shelf with
    digital scales (keypad, display tower) and a roll of wrapping paper on a holder with a cutter, an oak board, open
    shelves under. Marks: server (behind), customer (in front)."""
    m = mats()
    sg = tk.mat('glass_shop_scanner', '#2B3440', rough=0.1, paint=0.0)
    disp = tk.mat('lamp_sm_display', '#A8F0FF', rough=0.4, paint=0.0, emit='#8FE8FF', emit_strength=2.0)
    paper = tk.mat('paper_sm_wrap', '#F6EFE2', rough=0.85, paint=0.03, scale=8)
    L = 2.5
    hl = L / 2
    xi = hl - 0.04
    yf, yb = -0.55, 0.55
    cy, cz, ry, rz = -0.20, 0.88, 0.30, 0.36          # the front glass's curve (centre line of the glass)

    def curve(dr, dz, n=12):
        return [(cy + (ry + dr) * math.cos(math.radians(180 - 90 * i / n)), cz + (rz + dz) * math.sin(math.radians(180 - 90 * i / n))) for i in range(n + 1)]

    # ends: a mint panel up to the deck, a curved steel frame round a glass end above it
    for s in (-1, 1):
        a0, a1 = sorted((s * hl, s * xi))
        prism('end_low', [(yb, 0.0), (yf, 0.0), (yf, 0.88), (0.08, 0.88), (0.08, 0.96), (yb, 0.96)], a0, a1, m['mint'], bev=0.008)
        band = curve(0.05, 0.05) + [(0.14, 1.29), (0.14, 1.23)] + list(reversed(curve(-0.01, -0.01)))
        prism('end_frame', band, a0, a1, m['steel'], bev=0.005)
        prism('end_post', [(0.08, 0.88), (0.14, 0.88), (0.14, 1.23), (0.08, 1.23)], a0, a1, m['steel'], bev=0.005)
        g = s * (hl - 0.02)
        prism('end_glass', curve(0.0, 0.0) + [(0.09, 1.235), (0.09, 0.875)], g - 0.004, g + 0.004, m['glass'])
        for (yy, zz) in ((-0.45, 0.06), (0.45, 0.06), (-0.45, 0.8), (0.45, 0.9)):
            screw(s * hl, yy, zz, m['steel'], axis='x', s=s)
    # customer side: plinth, kick plate, the slatted front, the ledge
    tk_.box('plinth', -xi, yf + 0.03, 0.0, xi, yb - 0.03, 0.10, m['dark'], _c())
    bx('kick', -xi, yf + 0.024, 0.008, xi, yf + 0.03, 0.095, m['steel'], bev=0.0015, segs=1)
    for i in range(8):
        screw(-xi + 0.08 + i * (2 * xi - 0.16) / 7, yf + 0.024, 0.05, m['chrome'])
    bx('front_panel', -xi, yf, 0.10, xi, yf + 0.03, 0.80, m['cream'], bev=0.004)
    n = int((2 * xi - 0.04) / 0.075)
    for i in range(n):
        x = -xi + 0.02 + (2 * xi - 0.04) * (i + 0.5) / n
        bx('slat', x - 0.027, yf - 0.016, 0.13, x + 0.027, yf, 0.77, m['oak'], bev=0.005)
    bx('slat_rail', -xi, yf - 0.02, 0.10, xi, yf, 0.13, m['oak'], bev=0.006)
    bx('ledge', -xi, yf - 0.03, 0.77, xi, -0.47, 0.86, m['steel'], bev=0.012, segs=3)
    price_strip(-xi + 0.02, xi - 0.02, yf - 0.03, 0.845, m, k=2, out=0.012, h=0.04)
    bx('glass_channel', -xi, -0.525, 0.86, xi, -0.47, 0.888, m['steel'], bev=0.004)
    bx('channel_seal', -xi, -0.51, 0.886, xi, -0.49, 0.892, m['rubber'], bev=0.002, segs=1)
    # the curved front glass, the top rails with their lights, the top glass (sneeze guard)
    curved_sheet('front_glass', curve(0.0, 0.0, 16), -xi, xi, 0.01, m['glass'])
    bx('top_rail', -xi, -0.235, 1.225, xi, -0.185, 1.272, m['steel'], bev=0.008)
    bx('top_led', -xi + 0.02, -0.226, 1.219, xi - 0.02, -0.194, 1.226, m['bulb'], bev=0.001, segs=1)
    for x in (-0.8, 0.0, 0.8):
        tk.rod('glass_hinge', (x - 0.04, -0.232, 1.232), (x + 0.04, -0.232, 1.232), 0.01, m['chrome'], _c(), segs=10)
    bx('top_glass', -xi, -0.19, 1.25, xi, 0.095, 1.262, m['glass'], bev=0.002, segs=1)
    bx('rear_rail', -xi, 0.09, 1.225, xi, 0.14, 1.272, m['steel'], bev=0.008)
    bx('rear_led', -xi + 0.02, 0.098, 1.219, xi - 0.02, 0.13, 1.226, m['bulb'], bev=0.001, segs=1)
    tk.rod('rear_stay', (0.0, 0.115, 0.90), (0.0, 0.115, 1.225), 0.012, m['steel'], _c(), segs=10)
    # the chilled deck
    bx('deck_well', -xi, -0.47, 0.78, xi, 0.10, 0.82, m['steel'], bev=0.003)
    bx('deck', -xi, -0.43, 0.82, xi, 0.10, 0.84, m['steel'], bev=0.004)
    bx('deck_grille_hollow', -xi + 0.01, -0.465, 0.826, xi - 0.01, -0.435, 0.836, m['rubber'], bev=0)
    bx('deck_grille_frame', -xi, -0.47, 0.82, xi, -0.43, 0.826, m['grille'], bev=0)
    k = 0
    x = -xi + 0.02
    while x < xi - 0.02:
        bx('deck_rib', x - 0.003, -0.465, 0.826, x + 0.003, -0.435, 0.84, m['grille'], bev=0)
        x += 0.03
    bx('deck_upstand', -xi, 0.10, 0.80, xi, 0.16, 0.90, m['steel'], bev=0.006)
    for i, x in enumerate((-0.9, -0.45, 0.0, 0.45, 0.9)):
        tk.rod('tag_pin', (x, -0.40, 0.84), (x, -0.40, 0.93), 0.0025, m['steel'], _c(), segs=6)
        t = bx('tag', x - 0.045, -0.404, 0.91, x + 0.045, -0.398, 0.965, m['promo'] if i == 2 else m['ticket'], bev=0.002, segs=1)
        tk.rot(t, rx=-15, pivot=(x, -0.40, 0.93))
    K.inside('deck', (-xi + 0.02, -0.42, 0.84), (xi - 0.02, 0.085, 1.12))
    # staff side: the body under the deck, the work shelf, open shelves under it
    tk_.box('body', -xi, yf + 0.03, 0.10, xi, 0.16, 0.78, m['cream'], _c())
    bx('worktop', -xi, 0.16, 0.92, xi, yb + 0.01, 0.955, m['steel'], bev=0.008)
    bx('worktop_lip', -xi, yb - 0.01, 0.90, xi, yb + 0.012, 0.955, m['steel'], bev=0.006)
    bx('under_back', -xi, 0.16, 0.10, xi, 0.18, 0.92, m['cream'], bev=0.003)
    bx('under_floor', -xi, 0.18, 0.10, xi, yb - 0.01, 0.13, m['steel'], bev=0.003)
    bx('under_shelf', -xi, 0.18, 0.49, xi, yb - 0.02, 0.51, m['steel'], bev=0.004)
    for x in (-0.42, 0.42):
        bx('under_divider', x - 0.01, 0.18, 0.13, x + 0.01, yb - 0.01, 0.92, m['cream'], bev=0.004)
    # the scales: a white base, a steel platter, a sloped keypad to the staff side, a display tower
    sx = -0.6
    bx('scale_base', sx - 0.17, 0.2, 0.955, sx + 0.17, 0.53, 1.02, m['white'], bev=0.014, segs=3)
    for (dx, dy) in ((-0.12, 0.23), (0.12, 0.23), (-0.12, 0.37), (0.12, 0.37)):
        tk.cyl('platter_post', sx + dx, dy, 1.02, 1.03, 0.008, 0.008, m['dark'], _c(), segs=8)
    bx('platter', sx - 0.16, 0.19, 1.03, sx + 0.16, 0.41, 1.04, m['steel'], bev=0.004)
    kp = [bx('keypad', sx - 0.15, 0.43, 1.0, sx + 0.15, 0.53, 1.04, m['white'], bev=0.008),
          bx('keypad_face', sx - 0.14, 0.44, 1.04, sx + 0.06, 0.52, 1.044, m['dark'], bev=0.002, segs=1),
          bx('staff_display', sx + 0.07, 0.445, 1.04, sx + 0.14, 0.515, 1.0445, disp, bev=0)]
    for r_ in range(3):
        for c_ in range(6):
            kx, ky = sx - 0.13 + c_ * 0.031, 0.45 + r_ * 0.023
            kp.append(bx('key', kx, ky, 1.044, kx + 0.024, ky + 0.017, 1.05, m['promo'] if (r_, c_) == (0, 5) else m['white'], bev=0.002, segs=1))
    for o in kp:
        tk.rot(o, rx=-14, pivot=(sx, 0.48, 1.02))
    tk.cyl('scale_pole', sx, 0.50, 1.02, 1.17, 0.012, 0.012, m['steel'], _c(), segs=12)
    bx('tower', sx - 0.09, 0.47, 1.15, sx + 0.09, 0.53, 1.235, m['white'], bev=0.01)
    bx('tower_screen', sx - 0.075, 0.466, 1.163, sx + 0.075, 0.47, 1.222, disp, bev=0)
    bx('tower_screen', sx - 0.075, 0.53, 1.163, sx + 0.075, 0.534, 1.222, disp, bev=0)
    # the wrapping paper on its holder, feeding over a serrated cutter
    px0, px1, py, pz = 0.35, 0.85, 0.42, 1.03
    for x in (px0 - 0.012, px1 + 0.004):
        prism('roll_cheek', [(0.30, 0.955), (0.53, 0.955), (0.53, 0.99), (0.47, 1.10), (0.40, 1.10), (0.30, 0.99)], x, x + 0.008, m['steel'], bev=0.002)
    bx('roll_base', px0 - 0.012, 0.30, 0.955, px1 + 0.012, 0.53, 0.962, m['steel'], bev=0.002)
    tk.lathe('paper_roll', [(0.0, px0 + 0.004), (0.06, px0 + 0.004), (0.062, px0 + 0.008), (0.062, px1 - 0.008), (0.06, px1 - 0.004), (0.0, px1 - 0.004)],
             (0, py, pz), paper, _c(), segs=24, axis='x', resample=0)
    tk.rod('roll_spindle', (px0 - 0.016, py, pz), (px1 + 0.016, py, pz), 0.008, m['steel'], _c(), segs=8)
    curved_sheet('paper_feed', [(py - 0.0635 * math.cos(math.radians(a)), pz - 0.0635 * math.sin(math.radians(a))) for a in range(-10, 51, 10)] + [(0.31, 0.9935), (0.297, 0.976), (0.292, 0.94)],
                 px0 + 0.01, px1 - 0.01, 0.0012, paper)
    bx('cutter', px0, 0.30, 0.975, px1, 0.32, 0.99, m['steel'], bev=0.002)
    for i in range(40):
        x = px0 + 0.005 + i * (px1 - px0 - 0.01) / 40
        bx('cutter_tooth', x, 0.296, 0.982, x + 0.006, 0.30, 0.988, m['steel'], bev=0)
    bx('board', -0.1, 0.24, 0.955, 0.25, 0.5, 0.975, m['oak'], bev=0.006)
    K.centre(0, 0)
    K.mark('server', (0, 0.85, 0))
    K.mark('customer', (0, -0.95, 0))


# ---------------------------------------------------------------------------------------------- the checkout

def _number(text, x, y, z, size, mat, back=False):
    """A raised numeral standing on a face at y, looking -y (or +y with back=True)."""
    cu = bpy.data.curves.new('numeral', 'FONT')
    cu.body = text
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
    cu.size = size; cu.extrude = 0.002; cu.bevel_depth = 0.0006
    cu.resolution_u = 4
    ob = bpy.data.objects.new('numeral', cu)
    _c().objects.link(ob)
    ob.rotation_euler = (math.radians(90), 0, math.radians(180) if back else 0)
    ob.location = (x, y, z)
    cu.materials.append(mat)
    return ob


def sm_checkout(tk_):
    """Checkout desk, 2.8 long. From the left: the conveyor belt (rubber over a drum at each end, a steel roller beyond
    each drum, photo-eyes by the far end, a steel rail along the customer's side holding a divider bar, another divider
    lying across the belt), then the scanner (a flatbed with glass and a tower with a second window), the coin tray,
    the card machine on its arm towards the customer, the till screen on a pole towards the cashier (a little display
    on its back for the customer), a receipt printer, the cash drawer under the top; then the bagging well (a steel
    slide down into it, a shelf of folded paper bags under it). A cashier's stool behind the scanner; a light pole on
    the far end with a lit number lamp. Marks: cashier, customer, bag, belt_start, belt_end, lamp."""
    m = mats()
    sg = tk.mat('glass_shop_scanner', '#2B3440', rough=0.1, paint=0.0)
    disp = tk.mat('lamp_sm_display', '#A8F0FF', rough=0.4, paint=0.0, emit='#8FE8FF', emit_strength=2.0)
    laser = tk.mat('lamp_sm_laser', '#FF6A6A', rough=0.4, paint=0.0, emit='#FF4040', emit_strength=3.0)
    screen = tk.mat('pc_screen', '#2F3B55', rough=0.12, paint=0.03, emit='#5A7DB8', emit_strength=0.5)
    seat = tk.mat('fabric_sm_seat', '#9CCBB8', rough=0.85, paint=0.06, scale=7)
    bagm = tk.mat('paper_sm_bag', '#D8B98C', rough=0.9, paint=0.06, scale=8)
    numlamp = tk.mat('lamp_sm_number', '#FFF3C4', rough=0.4, paint=0.0, emit='#FFE9A0', emit_strength=3.0)
    gold = tk.mat('metal_sm_coin_gold', '#E2C06B', rough=0.35, paint=0.02)
    X0, X1 = -1.40, 1.40
    yF, yB = -0.33, 0.33
    zt = 0.86
    xs, xg = -0.05, 0.78          # the scanner section runs xs..xg; the bagging well xg..X1
    # plinths and kick plates
    tk_.box('plinth', X0 + 0.03, yF + 0.03, 0.0, xs, yB - 0.03, 0.10, m['dark'], _c())
    tk_.box('plinth', xs, yF + 0.03, 0.0, xg, -0.02, 0.10, m['dark'], _c())
    tk_.box('plinth', xg, yF + 0.03, 0.0, X1 - 0.04, yB - 0.03, 0.10, m['dark'], _c())
    bx('kick', X0 + 0.03, yF + 0.024, 0.01, X1 - 0.04, yF + 0.03, 0.095, m['steel'], bev=0.0015, segs=1)
    for i in range(10):
        screw(X0 + 0.1 + i * (X1 - X0 - 0.2) / 9, yF + 0.024, 0.052, m['chrome'])
    # the belt section's cabinet
    bx('end', X0, yF, 0.0, X0 + 0.025, yB, 0.84, m['mint'], bev=0.006)
    bx('front', X0 + 0.02, yF, 0.10, xs, yF + 0.02, 0.80, m['mint'], bev=0.005)
    bx('back', X0 + 0.02, yB - 0.02, 0.10, xs, yB, 0.80, m['cream'], bev=0.005)
    tk_.box('belt_body', X0 + 0.02, yF + 0.02, 0.10, xs, yB - 0.02, 0.80, m['cream'], _c())
    for (a, b) in ((X0 + 0.08, -0.75), (-0.69, xs - 0.06)):
        bx('front_inset', a, yF - 0.006, 0.18, b, yF, 0.74, m['cream'], bev=0.004)
        bx('back_inset', a, yB, 0.18, b, yB + 0.006, 0.74, m['mint'], bev=0.004)
    bx('belt_bed', X0, yF, 0.80, xs, yB, 0.83, m['steel'], bev=0.006)
    # the belt over its two drums, a free roller beyond each
    xa, xb = -1.31, -0.13
    ya, yb_ = -0.255, 0.115
    for x in (xa, xb):
        tk.rod('drum', (x, ya, 0.845), (x, yb_, 0.845), 0.021, m['rubber'], _c(), segs=16)
        for yy in (ya - 0.008, yb_ + 0.008):
            tk.rod('drum_cap', (x, yy - 0.004, 0.845), (x, yy + 0.004, 0.845), 0.013, m['steel'], _c(), segs=10)
    bx('belt', xa, ya, 0.86, xb, yb_, 0.866, m['rubber'], bev=0)
    bx('belt_under', xa, ya, 0.824, xb, yb_, 0.83, m['rubber'], bev=0)
    x = xa + 0.03
    while x < xb - 0.02:
        bx('belt_rib', x - 0.004, ya + 0.006, 0.866, x + 0.004, yb_ - 0.006, 0.8672, m['dark'], bev=0)
        x += 0.06
    for x in (-1.356, -0.084):
        tk.rod('roller', (x, ya, 0.853), (x, yb_, 0.853), 0.011, m['chrome'], _c(), segs=12)
    bx('guard_back', X0 + 0.02, yb_ + 0.002, 0.83, xs, 0.16, 0.90, m['steel'], bev=0.006)
    bx('guard_front', X0 + 0.02, -0.29, 0.83, xs, ya - 0.002, 0.885, m['steel'], bev=0.005)
    bx('rail_floor', X0 + 0.02, -0.333, 0.83, xs - 0.03, -0.29, 0.842, m['steel'], bev=0.003)
    bx('rail_lip', X0 + 0.02, -0.346, 0.80, xs - 0.03, -0.333, 0.866, m['steel'], bev=0.004)
    for yy, face in ((0.115, -1), (-0.257, 1)):
        bx('eye', -0.24, yy - 0.012 if face < 0 else yy, 0.865, -0.20, yy if face < 0 else yy + 0.012, 0.888, m['dark'], bev=0.004)
        bx('eye_lens', -0.226, yy - 0.0135 if face < 0 else yy + 0.012, 0.871, -0.214, yy - 0.012 if face < 0 else yy + 0.0135, 0.882, laser, bev=0)
    # the divider bars: one resting in the rail, one lying across the belt
    prism('divider', [(-0.33, 0.842), (-0.292, 0.842), (-0.311, 0.876)], -1.18, -0.78, m['sage'], axis='x', bev=0.004)
    for x in (-1.18, -0.78):
        prism('divider_cap', [(-0.332, 0.841), (-0.29, 0.841), (-0.311, 0.878)], x - 0.006, x + 0.006, m['dark'], axis='x', bev=0.003)
    prism('divider', [(-0.64, 0.866), (-0.60, 0.866), (-0.62, 0.902)], -0.235, 0.095, m['sage'], axis='y', bev=0.004)
    for yy in (-0.235, 0.095):
        prism('divider_cap', [(-0.642, 0.865), (-0.598, 0.865), (-0.62, 0.904)], yy - 0.006, yy + 0.006, m['dark'], axis='y', bev=0.003)
    # the scanner section: a cabinet on the customer's half, knee room for the cashier under the top
    bx('scan_front', xs, yF, 0.10, xg, yF + 0.02, 0.82, m['mint'], bev=0.005)
    bx('scan_front_inset', xs + 0.06, yF - 0.006, 0.18, xg - 0.06, yF, 0.74, m['cream'], bev=0.004)
    tk_.box('scan_body', xs, yF + 0.02, 0.10, xg, -0.02, 0.82, m['cream'], _c())
    bx('modesty', xs, -0.02, 0.10, xg, 0.0, 0.82, m['cream'], bev=0.004)
    bx('bumper', X0 + 0.02, yF - 0.025, 0.36, xg, yF + 0.002, 0.42, m['bumper'], bev=0.012, segs=3)
    bx('bumper_insert', X0 + 0.03, yF - 0.03, 0.382, xg - 0.01, yF - 0.02, 0.398, m['rubber'], bev=0.004)
    bx('scan_top', xs - 0.02, yF - 0.02, 0.82, xg + 0.02, yB + 0.06, zt, m['steel'], bev=0.01)
    # flatbed and tower, with their red scan lines
    bx('flatbed', 0.0, -0.24, zt - 0.004, 0.42, 0.10, zt + 0.005, m['dark'], bev=0.003)
    bx('flatbed_glass', 0.025, -0.215, zt + 0.004, 0.395, 0.075, zt + 0.0075, sg, bev=0.001, segs=1)
    for a in (-28, 28, 90):
        ln = bx('scan_line', 0.21 - 0.14, -0.071, zt + 0.0075, 0.21 + 0.14, -0.069, zt + 0.0079, laser, bev=0)
        tk.rot(ln, rz=a, pivot=(0.21, -0.07, zt))
    bx('tower', 0.0, 0.10, zt - 0.004, 0.42, 0.19, 1.03, m['dark'], bev=0.014)
    bx('tower_glass', 0.04, 0.094, 0.885, 0.38, 0.1005, 1.0, sg, bev=0.001, segs=1)
    bx('tower_line', 0.06, 0.0935, 0.941, 0.36, 0.0945, 0.944, laser, bev=0)
    bx('tower_cap', -0.005, 0.095, 1.02, 0.425, 0.195, 1.04, m['mint'], bev=0.01)
    # coin tray with a few coins in it
    tk.lathe('coin_tray', [(0.0, 0.004), (0.06, 0.006), (0.068, 0.012), (0.074, 0.018), (0.078, 0.016), (0.078, 0.0), (0.0, 0.0)],
             (0.56, -0.17, zt), m['white'], _c(), segs=28, resample=0)
    for (dx, dy, mm) in ((-0.02, 0.01, gold), (0.015, -0.012, m['steel']), (0.022, 0.02, gold)):
        tk.cyl('coin', 0.56 + dx, -0.17 + dy, zt + 0.006, zt + 0.0085, 0.011, 0.011, mm, _c(), segs=14)
    # the card machine on its arm, tilted towards the customer
    cx, cy = 0.66, -0.27
    tk.lathe('arm_base', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.006), (0.02, 0.012), (0.0, 0.013)], (cx, cy, zt), m['dark'], _c(), segs=18, resample=0)
    tk.cyl('arm_post', cx, cy, zt + 0.01, zt + 0.12, 0.011, 0.011, m['chrome'], _c(), segs=12)
    tk.blob('arm_swivel', (cx, cy, zt + 0.125), (0.016, 0.016, 0.014), m['dark'], _c(), segs=12, rings=8)
    z0 = zt + 0.11
    term = [bx('card_bracket', cx - 0.03, cy + 0.024, z0, cx + 0.03, cy + 0.034, z0 + 0.12, m['dark'], bev=0.004),
            bx('card_machine', cx - 0.041, cy - 0.024, z0, cx + 0.041, cy + 0.024, z0 + 0.175, m['dark'], bev=0.012, segs=3),
            bx('card_screen', cx - 0.032, cy - 0.0255, z0 + 0.1, cx + 0.032, cy - 0.023, z0 + 0.16, disp, bev=0),
            bx('card_slot', cx - 0.03, cy - 0.006, z0 - 0.002, cx + 0.03, cy + 0.006, z0 + 0.002, m['rubber'], bev=0)]
    for r_ in range(4):
        for c_ in range(3):
            kx, kz = cx - 0.03 + c_ * 0.021, z0 + 0.016 + r_ * 0.019
            km = m['promo'] if (r_, c_) == (0, 2) else (m['steel'] if r_ > 0 else m['white'])
            term.append(bx('card_key', kx, cy - 0.0285, kz, kx + 0.017, cy - 0.023, kz + 0.013, km, bev=0.002, segs=1))
    for o in term:
        tk.rot(o, rx=-38, pivot=(cx, cy + 0.03, z0 + 0.01))
    # the till screen on its pole, facing the cashier; a little customer display on its back
    px, py = 0.62, 0.2
    tk.lathe('pole_foot', [(0.0, 0.0), (0.05, 0.0), (0.052, 0.006), (0.025, 0.014), (0.0, 0.015)], (px, py, zt), m['dark'], _c(), segs=18, resample=0)
    tk.cyl('till_pole', px, py, zt + 0.01, 1.14, 0.017, 0.017, m['chrome'], _c(), segs=14)
    till = [bx('till_case', px - 0.17, py + 0.02, 1.03, px + 0.17, py + 0.06, 1.28, m['dark'], bev=0.01),
            bx('till_screen', px - 0.155, py + 0.06, 1.045, px + 0.155, py + 0.0635, 1.265, screen, bev=0),
            bx('till_mount', px - 0.04, py - 0.005, 1.11, px + 0.04, py + 0.02, 1.19, m['dark'], bev=0.004),
            bx('cust_display', px - 0.09, py + 0.0165, 1.06, px + 0.09, py + 0.02, 1.12, disp, bev=0)]
    for o in till:
        tk.rot(o, rx=14, pivot=(px, py, 1.15))
    # the receipt printer, its slip curling out; the cash drawer under the top
    bx('printer', 0.47, 0.22, zt, 0.6, 0.36, 0.94, m['white'], bev=0.012)
    bx('printer_slot', 0.49, 0.272, 0.938, 0.58, 0.278, 0.9405, m['rubber'], bev=0)
    curved_sheet('receipt', [(0.275, 0.94), (0.273, 0.965), (0.28, 0.985), (0.295, 0.99), (0.31, 0.982)], 0.5, 0.57, 0.0008, m['ticket'])
    bx('cash_drawer', 0.3, 0.03, 0.7, 0.76, 0.36, 0.815, m['dark'], bev=0.006)
    bx('drawer_front', 0.31, 0.36, 0.705, 0.75, 0.37, 0.81, m['grille'], bev=0.004)
    bx('drawer_pull', 0.47, 0.37, 0.735, 0.59, 0.378, 0.75, m['chrome'], bev=0.003)
    tk.lathe('drawer_lock', [(0.0, 0.0), (0.009, 0.0), (0.01, 0.004), (0.007, 0.007), (0.0, 0.008)], (0.7, 0.37, 0.785), m['chrome'], _c(), segs=12, axis='y', resample=0)
    # the bagging well: a slide down from the scanner, a low lip to the customer, a shelf of paper bags under it
    bx('bag_end', X1 - 0.04, yF, 0.0, X1, yB, 0.93, m['mint'], bev=0.006)
    bx('bag_partition', xg, yF, 0.10, xg + 0.02, yB, 0.82, m['cream'], bev=0.004)
    bx('bag_back', xg, yB - 0.03, 0.10, X1 - 0.02, yB, 0.93, m['mint'], bev=0.006)
    bx('bag_back_cap', xg, yB - 0.04, 0.92, X1, yB + 0.005, 0.94, m['steel'], bev=0.006)
    bx('bag_floor', xg + 0.02, yF + 0.02, 0.69, X1 - 0.04, yB - 0.03, 0.72, m['steel'], bev=0.004)
    prism('bag_slide', [(xg, zt - 0.012), (xg, zt), (0.97, 0.722), (0.97, 0.71)], -0.27, 0.27, m['steel'], axis='y', bev=0.002)
    bx('bag_lip', xg + 0.02, yF, 0.68, X1 - 0.04, yF + 0.03, 0.765, m['steel'], bev=0.008)
    bx('bag_bottom', xg + 0.02, yF + 0.02, 0.10, X1 - 0.04, yB - 0.03, 0.12, m['steel'], bev=0.003)
    bx('bag_shelf', xg + 0.02, yF + 0.02, 0.33, X1 - 0.04, yB - 0.03, 0.35, m['steel'], bev=0.003)
    for k, (bx0, by0) in enumerate(((0.86, -0.24), (1.08, -0.22))):
        for j in range(6):
            o = 0.004 * ((j * 7 + k) % 3)
            bx('folded_bag', bx0 + o, by0 + o, 0.35 + j * 0.012, bx0 + 0.2 + o, by0 + 0.3 + o, 0.35 + j * 0.012 + 0.011, bagm, bev=0.002, segs=1)
    # the light pole with the number lamp
    lx, ly = 1.3, yB - 0.015
    tk.lathe('pole_flange', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.008), (0.022, 0.016), (0.0, 0.017)], (lx, ly, 0.94), m['steel'], _c(), segs=16, resample=0)
    tk.cyl('light_pole', lx, ly, 0.95, 1.98, 0.019, 0.017, m['steel'], _c(), segs=14)
    lz = 2.06
    # (the lamp faces along the belt, up the shop and down it; the game prints each till's number on its faces)
    tk.lathe('number_lamp', [(0.0, -0.032), (0.098, -0.032), (0.1, -0.03), (0.1, 0.03), (0.098, 0.032), (0.0, 0.032)], (lx, ly, lz), numlamp, _c(), segs=32, axis='x', resample=0)
    tk.lathe('lamp_rim', [(0.097, -0.036), (0.112, -0.036), (0.114, -0.03), (0.114, 0.03), (0.112, 0.036), (0.097, 0.036), (0.1, 0.0)],
             (lx, ly, lz), m['dark'], _c(), segs=32, axis='x', resample=0, closed=True)
    tk.cyl('lamp_neck', lx, ly, 1.97, lz - 0.1, 0.022, 0.022, m['dark'], _c(), segs=12)
    # the cashier's stool behind the scanner
    sx, sy = 0.33, 0.72
    tk.lathe('stool_hub', [(0.0, 0.06), (0.045, 0.06), (0.05, 0.08), (0.035, 0.11), (0.0, 0.11)], (sx, sy, 0), m['dark'], _c(), segs=16, resample=0)
    for k in range(5):
        a = math.radians(90 + k * 72)
        fx, fy_ = sx + 0.25 * math.cos(a), sy + 0.25 * math.sin(a)
        tk.rod('stool_leg', (sx + 0.03 * math.cos(a), sy + 0.03 * math.sin(a), 0.085), (fx, fy_, 0.03), 0.014, m['chrome'], _c(), segs=8)
        tk.lathe('glide', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.008), (0.012, 0.022), (0.0, 0.024)], (fx, fy_, 0), m['dark'], _c(), segs=12, resample=0)
    tk.cyl('gas_cover', sx, sy, 0.1, 0.32, 0.034, 0.03, m['dark'], _c(), segs=16)
    tk.cyl('gas_column', sx, sy, 0.32, 0.585, 0.024, 0.024, m['chrome'], _c(), segs=16)
    tk.arc('foot_ring', (sx, sy, 0.34), 0.21, 0, 360, 0.01, m['chrome'], _c(), plane='xy', steps=28, segs=8)
    for k in range(3):
        a = math.radians(30 + k * 120)
        tk.rod('ring_spoke', (sx, sy, 0.34), (sx + 0.21 * math.cos(a), sy + 0.21 * math.sin(a), 0.34), 0.007, m['chrome'], _c(), segs=6)
    tk.cyl('ring_clamp', sx, sy, 0.325, 0.355, 0.032, 0.032, m['dark'], _c(), segs=14)
    bx('seat_plate', sx - 0.09, sy - 0.09, 0.575, sx + 0.09, sy + 0.09, 0.595, m['dark'], bev=0.005)
    tk.rod('seat_lever', (sx + 0.08, sy - 0.02, 0.585), (sx + 0.17, sy - 0.04, 0.58), 0.005, m['dark'], _c(), segs=6)
    tk.lathe('seat_shell', [(0.0, 0.59), (0.17, 0.59), (0.185, 0.605), (0.0, 0.605)], (sx, sy, 0), m['dark'], _c(), segs=32, resample=0)
    tk.lathe('seat', [(0.0, 0.6), (0.172, 0.6), (0.19, 0.612), (0.196, 0.635), (0.188, 0.66), (0.16, 0.674), (0.08, 0.68), (0.0, 0.681)],
             (sx, sy, 0), seat, _c(), segs=32, resample=3)
    K.centre(0, 0)
    K.mark('cashier', (sx, sy, 0))
    K.mark('customer', (0.3, -0.8, 0))
    K.mark('bag', (1.09, 0.0, 0.72))
    K.mark('belt_start', (-1.28, -0.07, 0.866))
    K.mark('belt_end', (-0.16, -0.07, 0.866))
    K.mark('lamp', (lx, ly, lz))


# ---------------------------------------------------------------------------------------------- the doors

def _framed_pane(name, x0, x1, z0, z1, y0, y1, m, stile=0.05, top=0.08, bottom=0.12, bands=True, meet=None):
    """An aluminium-framed glass panel (a door leaf or a fixed side light) from y0 to y1: four bevelled frame
    members, the glass in the middle with rubber glazing gaskets on both faces, a frosted band and a row of mint
    diamonds on the glass at eye height so nobody walks into it. meet = 'L' or 'R': that side is a meeting stile with
    a rubber fin on its edge. Returns the objects."""
    t = y1 - y0
    yc = (y0 + y1) / 2
    q = [bx(name, x0, y0, z0, x0 + stile, y1, z1, m['alu'], bev=0.004),
         bx('stile', x1 - stile, y0, z0, x1, y1, z1, m['alu'], bev=0.004),
         bx('rail_top', x0 + stile - 0.003, y0, z1 - top, x1 - stile + 0.003, y1, z1, m['alu'], bev=0.004),
         bx('rail_bottom', x0 + stile - 0.003, y0, z0, x1 - stile + 0.003, y1, z0 + bottom, m['alu'], bev=0.004)]
    gx0, gx1, gz0, gz1 = x0 + stile - 0.012, x1 - stile + 0.012, z0 + bottom - 0.012, z1 - top + 0.012
    q.append(bx('glass', gx0, yc - 0.005, gz0, gx1, yc + 0.005, gz1, m['glass'], bev=0.0015, segs=1))
    for f in (-1, 1):
        yy0, yy1 = sorted((yc + f * 0.005, yc + f * 0.009))
        for (u0, u1, v0, v1) in ((gx0 + 0.012, gx1 - 0.012, gz0 + 0.012, gz0 + 0.018), (gx0 + 0.012, gx1 - 0.012, gz1 - 0.018, gz1 - 0.012),
                                 (gx0 + 0.012, gx0 + 0.018, gz0 + 0.012, gz1 - 0.012), (gx1 - 0.018, gx1 - 0.012, gz0 + 0.012, gz1 - 0.012)):
            q.append(bx('gasket', u0, yy0, v0, u1, yy1, v1, m['rubber'], bev=0))
    if bands:
        yy0, yy1 = yc - 0.0058, yc - 0.005
        q.append(bx('frost_band', gx0 + 0.02, yy0, 1.0, gx1 - 0.02, yy1, 1.05, m['white'], bev=0))
        n = max(2, int((gx1 - gx0 - 0.06) / 0.09))
        for i in range(n):
            x = gx0 + 0.03 + (gx1 - gx0 - 0.06) * (i + 0.5) / n
            d = bx('diamond', x - 0.018, yy0, 1.5 - 0.018, x + 0.018, yy1, 1.5 + 0.018, m['mint'], bev=0)
            tk.rot(d, ry=45, pivot=(x, yc, 1.5))
            q.append(d)
    if meet:
        ex = x1 if meet == 'R' else x0
        s = 1 if meet == 'R' else -1
        q.append(bx('meeting_fin', ex, yc - 0.006, z0 + 0.02, ex + s * 0.0035, yc + 0.006, z1 - 0.02, m['rubber'], bev=0.001, segs=1))
    q.append(bx('brush', x0 + 0.01, yc - 0.006, z0 - 0.01, x1 - 0.01, yc + 0.006, z0 + 0.001, m['dark'], bev=0))
    return q


def sm_sliding_doors(tk_):
    """Automatic sliding glass entrance doors in an aluminium frame 2.6 wide and 2.4 high, to stand in a 2.6 m wall
    opening (the wall's middle is y = 0, outside towards -y). Jambs, a deep header holding the operator, a radar
    sensor box on each face of the header (the outside one with a green ready light), two fixed side lights on the
    outer track, two leaves on the inner track that slide 0.55 m behind them (parts door_l and door_r), rubber
    glazing gaskets, meeting fins and brush seals, floor guides, a threshold, and a sunk entrance mat in front."""
    m = mats()
    sg = tk.mat('glass_shop_scanner', '#2B3440', rough=0.1, paint=0.0)
    ready = tk.mat('lamp_sm_ready', '#9EF0B0', rough=0.4, paint=0.0, emit='#7BE896', emit_strength=2.0)
    mat_ = tk.mat('fabric_sm_mat', '#5B544F', rough=0.95, paint=0.06, scale=12)
    W, H, zh = 2.6, 2.4, 2.2
    hw = W / 2
    jw = 0.06
    xi = hw - jw
    # the frame
    for s in (-1, 1):
        bx('jamb', s * hw, -0.06, 0.0, s * xi, 0.06, zh, m['alu'], bev=0.004)
        bx('jamb_seal', s * xi, -0.05, 0.02, s * (xi - 0.006), -0.01, zh - 0.02, m['rubber'], bev=0.001, segs=1)
        for zz in (0.3, 1.1, 1.9):
            screw(s * (xi + 0.03), -0.06, zz, m['steel'], r=0.003)
    bx('header', -hw, -0.10, zh, hw, 0.10, H, m['alu'], bev=0.006)
    for f in (-1, 1):
        y0 = f * 0.10
        bx('header_cover', -hw + 0.02, y0, zh + 0.025, hw - 0.02, y0 + f * 0.004, H - 0.025, m['alu'], bev=0.002)
        for x in (-0.7, 0.7):
            bx('cover_joint', x - 0.002, y0 + f * 0.004, zh + 0.025, x + 0.002, y0 + f * 0.0045, H - 0.025, m['dark'], bev=0)
        for x in (-hw + 0.05, -0.75, -0.65, 0.65, 0.75, hw - 0.05):
            for zz in (zh + 0.045, H - 0.045):
                screw(x, y0 + f * 0.004, zz, m['steel'], s=f, r=0.003)
    for s in (-1, 1):
        bx('header_end', s * hw, -0.103, zh - 0.002, s * (hw - 0.012), 0.103, H + 0.002, m['dark'], bev=0.004)
    bx('header_slot', -xi, -0.004, zh - 0.003, xi, 0.07, zh + 0.001, m['dark'], bev=0)
    # the radar sensors
    for f in (-1, 1):
        y0 = f * 0.104
        bx('sensor', -0.12, y0, zh + 0.04, 0.12, y0 + f * 0.05, zh + 0.13, m['dark'], bev=0.014, segs=3)
        bx('sensor_lens', -0.1, y0 + f * 0.05, zh + 0.055, 0.1, y0 + f * 0.0525, zh + 0.112, sg, bev=0.002, segs=1)
        if f < 0:
            tk.cyl('ready_light', 0.105, y0 - 0.051, zh + 0.115, zh + 0.121, 0.004, 0.004, ready, _c(), segs=8)
    # the fixed side lights (outer track) and the leaves (inner track)
    for s in (-1, 1):
        a, b = sorted((s * xi, s * 0.58))
        _framed_pane('side_light', a, b, 0.0, zh - 0.005, -0.055, -0.005, m, meet=None)
    for name, s in (('door_l', -1), ('door_r', 1)):
        a, b = sorted((s * 0.002, s * 0.622))
        q = _framed_pane(name, a, b, 0.012, zh - 0.015, 0.005, 0.055, m, stile=0.05, top=0.09, bottom=0.14,
                         meet='R' if s < 0 else 'L')
        K.part(name, q, kind='drawer', slide=(s * 0.55, 0, 0))
    # floor guides, threshold
    for s in (-1, 1):
        x = s * 0.6
        bx('floor_guide', x - 0.03, 0.022, 0.0, x + 0.03, 0.038, 0.03, m['dark'], bev=0.004)
        bx('guide_plate', x - 0.045, 0.012, 0.0, x + 0.045, 0.048, 0.004, m['steel'], bev=0.0015, segs=1)
        for dx in (-0.035, 0.035):
            screw(x + dx, 0.03, 0.004, m['chrome'], axis='z', s=1, r=0.0028)
    prism('threshold', [(-0.075, 0.0), (-0.06, 0.006), (0.06, 0.006), (0.075, 0.0)], -xi, xi, m['alu'], axis='x', bev=0.001, segs=1)
    # the sunk entrance mat in its aluminium matwell
    mx, my0, my1 = 1.1, -1.25, -0.09
    for (u0, u1, v0, v1) in ((-mx, mx, my0, my0 + 0.025), (-mx, mx, my1 - 0.025, my1), (-mx, -mx + 0.025, my0, my1), (mx - 0.025, mx, my0, my1)):
        bx('matwell', u0, v0, 0.0, u1, v1, 0.006, m['alu'], bev=0.0015, segs=1)
    bx('mat', -mx + 0.025, my0 + 0.025, 0.0, mx - 0.025, my1 - 0.025, 0.004, mat_, bev=0)
    y = my0 + 0.06
    while y < my1 - 0.05:
        bx('mat_rib', -mx + 0.03, y - 0.004, 0.004, mx - 0.03, y + 0.004, 0.006, m['alu'], bev=0.001, segs=1)
        y += 0.06
    K.centre(0, 0)


def sm_swing_doors(tk_):
    """The stock room's double swing doors in a frame 1.6 wide and 2.1 high (architraves included; the wall's middle
    is y = 0): two sage leaves on double-action pivots at their outer edges (parts door_l and door_r, opening either
    way in the room, modelled to swing out to -y), each with a round porthole (stainless ring, rubber gasket, glass),
    stainless kick plates and push plates on both faces, a rubber fin down the meeting edge; floor-spring cover
    plates and top pivots."""
    m = mats()
    fr = m['frame']
    hw = 0.80
    aw = 0.06
    xi = hw - aw - 0.02          # the opening's half width (inside the lining)
    zo = 2.03                    # the opening's height
    for f in (-1, 1):
        y0, y1 = sorted((f * 0.06, f * 0.078))
        for s in (-1, 1):
            bx('architrave', s * hw, y0, 0.0, s * (hw - aw), y1, 2.1, fr, bev=0.005)
        bx('architrave', -hw, y0, 2.1 - aw, hw, y1, 2.1, fr, bev=0.005)
    for s in (-1, 1):
        bx('lining', s * (hw - aw), -0.06, 0.0, s * xi, 0.06, zo + 0.02, fr, bev=0.004)
    bx('lining_head', -(hw - aw), -0.06, zo, hw - aw, 0.06, zo + 0.02, fr, bev=0.004)
    leaf_t = 0.0225
    z0, z1 = 0.012, zo - 0.006
    for name, s in (('door_l', -1), ('door_r', 1)):
        a, b = sorted((s * 0.004, s * (xi - 0.003)))
        outer = a if s < 0 else b
        meet = b if s < 0 else a
        xc = (a + b) / 2
        leaf = bx(name, a, -leaf_t, z0, b, leaf_t, z1, m['sage'], bev=0.004)
        cutter = tk.lathe('hole', [(0.0, -0.06), (0.156, -0.06), (0.156, 0.06), (0.0, 0.06)], (xc, 0, 1.5), None, _c(), segs=40, axis='y', resample=0)
        tk.cut(leaf, cutter)
        q = [leaf,
             tk.lathe('porthole_ring', [(0.146, -0.029), (0.18, -0.029), (0.188, -0.026), (0.19, -0.0225), (0.156, -0.0225), (0.156, 0.0225),
                                        (0.19, 0.0225), (0.188, 0.026), (0.18, 0.029), (0.146, 0.029)], (xc, 0, 1.5), m['steel'], _c(), segs=40, axis='y',
                      resample=0, closed=True, smooth_angle=50),
             tk.lathe('porthole_glass', [(0.0, -0.004), (0.152, -0.004), (0.152, 0.004), (0.0, 0.004)], (xc, 0, 1.5), m['glass'], _c(), segs=40, axis='y', resample=0)]
        for f in (-1, 1):
            q.append(tk.lathe('porthole_gasket', [(0.138, f * 0.004), (0.147, f * 0.004), (0.147, f * 0.0105), (0.138, f * 0.0065)], (xc, 0, 1.5),
                              m['rubber'], _c(), segs=40, axis='y', resample=0, closed=True))
            yk0, yk1 = sorted((f * leaf_t, f * (leaf_t + 0.0015)))
            q.append(bx('kick_plate', a + 0.015, yk0, 0.03, b - 0.015, yk1, 0.33, m['steel'], bev=0.0007, segs=1))
            for x in (a + 0.035, xc, b - 0.035):
                for zz in (0.05, 0.31):
                    q.append(screw(x, f * (leaf_t + 0.0015), zz, m['chrome'], s=f, r=0.0028))
            px = meet + s * 0.11
            q.append(bx('push_plate', px - 0.05, yk0, 1.0, px + 0.05, yk1, 1.32, m['steel'], bev=0.0007, segs=1))
            for (dx, zz) in ((-0.035, 1.02), (0.035, 1.02), (-0.035, 1.30), (0.035, 1.30)):
                q.append(screw(px + dx, f * (leaf_t + 0.0015), zz, m['chrome'], s=f, r=0.0025))
        q.append(bx('meeting_fin', meet, -0.007, z0 + 0.03, meet + (0.0035 if s < 0 else -0.0035), 0.007, z1 - 0.03, m['rubber'], bev=0.001, segs=1))
        for (za, zb) in ((z0, z0 + 0.05), (z1 - 0.05, z1)):
            q.append(bx('pivot_strap', outer, -leaf_t - 0.002, za, outer - s * 0.07, leaf_t + 0.002, zb, m['steel'], bev=0.002))
        K.part(name, q, kind='door', hinge=(outer + (0.03 if s < 0 else -0.03), 0.0, z0), angle=95)
        # what stays on the frame: the floor spring's cover plate and the top pivot
        hx = outer + (0.03 if s < 0 else -0.03)
        bx('floor_spring', hx - 0.05, -0.16, 0.0, hx + 0.05, 0.16, 0.004, m['steel'], bev=0.0015, segs=1)
        for (dx, dy) in ((-0.035, -0.14), (0.035, -0.14), (-0.035, 0.14), (0.035, 0.14)):
            screw(hx + dx, dy, 0.004, m['chrome'], axis='z', s=1, r=0.0028)
        tk.cyl('top_pivot', hx, 0.0, z1 + 0.001, zo, 0.012, 0.012, m['steel'], _c(), segs=12)
    K.centre(0, 0)
