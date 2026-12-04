"""Headless job: the worn state of each jacket. The same sewn pattern that hangs on the rail is closed around a
T-pose body by the cloth solver, weighted to the arm and spine bones, and exported with a small skeleton whose bone
names match the VRM humanoid, so the game can put it on any avatar.
Run:  blender -b -P job_worn.py -- [names...]"""
import bpy, bmesh, sys, os, time, math

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.append(HERE)
import tk, cloth, garments, folds
from garments import Spec

only = [a for a in sys.argv[sys.argv.index('--') + 1:]] if '--' in sys.argv else []
M = tk.mat
V = tk.Vector
c = tk.col('Worn')
T0 = time.time()
OUT = os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Art', 'Jackets')
os.makedirs(OUT, exist_ok=True)


def log(msg):
    print('[worn] %5.0fs  %s' % (time.time() - T0, msg), flush=True)


# The fitting body, at the pattern's own scale. It faces -y; its left arm is +x. Joint positions are exported so the
# game can scale each jacket bone to the avatar wearing it.
NECK_Z = 1.48
JOINTS = {
    'Hips': (0, 0, 0.98), 'Spine': (0, 0, 1.1), 'Chest': (0, 0, 1.26), 'Neck': (0, 0, NECK_Z),
    'LeftUpperArm': (0.17, 0, 1.335), 'LeftLowerArm': (0.45, 0, 1.273), 'LeftHand': (0.72, 0, 1.214),
    'RightUpperArm': (-0.17, 0, 1.335), 'RightLowerArm': (-0.45, 0, 1.273), 'RightHand': (-0.72, 0, 1.214),
}


def mannequin():
    parts = [tk.loft('torso', [((0, 0, 0.7), 0.13, 0.1), ((0, 0, 0.95), 0.14, 0.1), ((0, 0, 1.1), 0.115, 0.085), ((0, 0, 1.3), 0.135, 0.095),
                               ((0, 0, 1.39), 0.15, 0.085), ((0, 0, 1.45), 0.1, 0.06), ((0, 0, 1.5), 0.055, 0.05), ((0, 0, 1.56), 0.05, 0.05)], None, c, n=32, p=2.3),
             tk.blob('head', (0, -0.01, 1.66), (0.095, 0.105, 0.12), None, c, segs=24, rings=14)]
    for s in (-1, 1):
        # arms follow the line the sleeves are cut on: a little below horizontal, as a jacket is cut
        pts = [V((s * (0.11 + 0.066 * i), 0, 1.345 - 0.0145 * i)) for i in range(11)]
        parts.append(tk.tube_path("arm", pts, [0.04 - 0.001 * i for i in range(11)], None, c, segs=16))
    body = tk.join(parts, 'tmp_mannequin')
    return cloth.collider(body, 0.014)


MATS = {
    'coat': ('#C98B7A', '#9E6253', '#B77A69', '#F2DCC4'),
    'hoodie': ('#E8B64C', '#C9963A', '#DBA640', '#F6E7C0'),
    'rain': ('#5FA8A0', '#3E7F7A', '#4F958E', '#D9EEE9'),
    'fleece': ('#E9D8BF', '#C9A77E', '#DDC7A6', '#F6EFE2'),
    'denim': ('#5B6FA3', '#F2DCC4', '#4D5E94', '#8E9BC4'),
}
# Worn patterns: the same garments, cut with a little more room in the body, hoods left off (worn hoods-down are a
# separate collar piece) so the head is free.
SPECS = {
    'coat': Spec(sleeve_width=0.105, length=0.98, shoulder=0.23, flare=0.06, collar=0.055, pockets='patch', thickness=0.012, mass=0.42, bending=2.6, stiffness=12),
    'hoodie': Spec(sleeve_width=0.105, length=0.64, shoulder=0.23, flare=0.0, open_front=False, collar=0.06, pockets='kangaroo', cuff=0.06, hem=0.06, thickness=0.012, mass=0.33, bending=3.0, stiffness=12, neck=0.085),
    'rain': Spec(sleeve_width=0.105, length=0.74, shoulder=0.23, flare=0.04, collar=0.05, pockets=None, cuff=0.03, hem=0.03, placket=0.018, thickness=0.005, mass=0.2, bending=1.2, stiffness=14),
    'fleece': Spec(sleeve_width=0.105, length=0.62, shoulder=0.23, flare=0.02, collar=0.07, pockets='patch', cuff=0.04, hem=0.04, thickness=0.02, mass=0.4, bending=2.2, stiffness=12, cell=0.018),
    'denim': Spec(length=0.56, shoulder=0.23, flare=0.0, collar=0.05, pockets='patch', cuff=0.055, hem=0.055, thickness=0.008, mass=0.42, bending=3.2, stiffness=12, sleeve_width=0.1),
}


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def weights(ob):
    groups = {n: ob.vertex_groups.new(name=n) for n in ('Hips', 'Spine', 'Chest', 'Neck', 'LeftUpperArm', 'LeftLowerArm', 'RightUpperArm', 'RightLowerArm')}
    for v in ob.data.vertices:
        x, z = v.co.x, v.co.z
        ax = abs(x)
        arm = smooth(0.17, 0.26, ax) * smooth(1.0, 1.1, z)            # beyond the body's width, at arm height: a sleeve
        low = smooth(0.39, 0.51, ax)
        side = 'Left' if x > 0 else 'Right'
        w = {side + 'UpperArm': arm * (1 - low), side + 'LowerArm': arm * low}
        t = 1 - arm
        neck = smooth(1.44, 1.5, z)
        chest = smooth(1.12, 1.24, z) * (1 - neck)
        hips = 1 - smooth(0.98, 1.08, z)
        spine = max(0.0, 1 - neck - chest - hips)
        w.update({'Neck': t * neck, 'Chest': t * chest, 'Spine': t * spine, 'Hips': t * hips})
        tot = sum(w.values()) or 1.0
        for k, val in w.items():
            if val > 1e-4:
                groups[k].add([v.index], val / tot, 'REPLACE')


def skeleton(name):
    arm = bpy.data.armatures.new(name + '_Rig')
    ob = bpy.data.objects.new(name + '_Rig', arm)
    c.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    tails = {'Hips': 'Spine', 'Spine': 'Chest', 'Chest': 'Neck', 'LeftUpperArm': 'LeftLowerArm', 'LeftLowerArm': 'LeftHand',
             'RightUpperArm': 'RightLowerArm', 'RightLowerArm': 'RightHand'}
    parents = {'Spine': 'Hips', 'Chest': 'Spine', 'Neck': 'Chest', 'LeftUpperArm': 'Chest', 'LeftLowerArm': 'LeftUpperArm',
               'RightUpperArm': 'Chest', 'RightLowerArm': 'RightUpperArm'}
    made = {}
    for b in ('Hips', 'Spine', 'Chest', 'Neck', 'LeftUpperArm', 'LeftLowerArm', 'RightUpperArm', 'RightLowerArm'):
        eb = arm.edit_bones.new(b)
        eb.head = JOINTS[b]
        eb.tail = JOINTS[tails[b]] if b in tails else (0, 0, JOINTS[b][2] + 0.08)
        made[b] = eb
    for b, p in parents.items():
        made[b].parent = made[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob


body = mannequin()
for name in ('coat', 'hoodie', 'rain', 'fleece', 'denim'):
    if only and name not in only:
        continue
    s = SPECS[name]
    a, b, p, l = MATS[name]
    ms = [M('jacket_%s' % name, a, paint=0.06, scale=6), M('jacket_%s_trim' % name, b, paint=0.05, scale=6), M('jacket_%s_pocket' % name, p, paint=0.05, scale=6)]
    lining = M('jacket_%s_lining' % name, l, paint=0.04, scale=6)
    nm = 'Jacket_%s_Worn' % name.capitalize()
    # back panel behind the body, front panel in front; the sewing springs pull them closed around it
    g = garments.cut_and_sew(nm, s, (0, 0.13, NECK_Z + 0.005), (1, 0, 0), (0, -1, 0), c, ms, gap=0.26)
    held = garments.pin_where(g, lambda fr, u, d: (not fr) and 0.08 < abs(u) < 0.13 and d < 0.035)   # the back of the collar, either side of the neck
    log('%s: %d verts, %d seams, %d held' % (name, len(g.data.vertices), g['seams'], held))
    garments.drape(g, s, 130, sew_frames=45)
    garments.tailor(g, s, lining)
    folds.bake([g])
    weights(g)
    rig = skeleton(nm)
    g.parent = rig
    md = g.modifiers.new('Armature', 'ARMATURE')
    md.object = rig
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    g.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(OUT, nm + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=False,
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP', colors_type='SRGB', use_armature_deform_only=True)
    log('%s exported: %d polys -> %s' % (name, len(g.data.polygons), path))

import json
with open(os.path.join(OUT, 'fitting_body.json'), 'w') as f:
    json.dump({'joints': JOINTS, 'note': 'Blender metres; body faces -y, its left is +x'}, f, indent=1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'out', 'worn_%s.blend' % ('_'.join(only) or 'all')))
log('all done')
