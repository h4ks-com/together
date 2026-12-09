"""Retro fridge-freezer, pastel mint. A real one: a rounded shell with two lined compartments, glass shelves on runners,
two crisper drawers that slide, and two thick doors on the right-hand hinges, each with its gasket, its inner liner and
its racks. The doors and the crispers are moving parts (K.part); the shelf bays, the racks and the crispers are places
things can be put (K.inside)."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('fridge_retro')
M = tk.mat
c = tk.col('item')
import bpy

mint = M('paint_mint', '#BFE8D6', rough=0.4, paint=0.04)
chrome = M('metal_chrome', '#DDE2E6', rough=0.25, paint=0.03)
dark = M('plastic_black', '#2B2730', rough=0.6, paint=0.02)
liner = M('plastic_white', '#F6F4EE', rough=0.5, paint=0.02)
trim = M('plastic_cream', '#EFE6D6', rough=0.5, paint=0.02)
gasket = M('rubber_grey', '#B9B6B2', rough=0.8, paint=0.02)
glass = M('glass_clear', '#DDEFF0', rough=0.1, paint=0.0)
crisp = M('glass_crisper', '#CFE9DF', rough=0.15, paint=0.0)
bulb = M('lamp_bulb', '#FFF3D0', rough=0.4, paint=0.0, emit='#FFF3D0', emit_strength=2.0)
peach = M('paint_peach', '#F7C5A8', rough=0.5, paint=0.03)
pink = M('paint_pink', '#F5B8C8', rough=0.5, paint=0.03)
paper = M('paper_note', '#FFF8E8', rough=0.9, paint=0.02)

W2 = 0.31            # half width of the shell
YF, YB = -0.29, 0.31  # the shell's front face and its back
Z0, Z1 = 0.05, 1.585
CX = 0.262           # half width of the compartments
CYB = 0.25           # their back wall
FZ0, FZ1 = 0.105, 1.125     # the fridge compartment
ZZ0, ZZ1 = 1.2, 1.545       # the freezer above it

body = []


def hollow(shell, x0, y0, z0, x1, y1, z1):
    """Cut a lined compartment out of the shell: the cut faces take the liner's colour."""
    if liner.name not in [m.name for m in shell.data.materials]:
        shell.data.materials.append(liner)
    idx = [m.name for m in shell.data.materials].index(liner.name)
    k = tk.box('cutter', x0, y0, z0, x1, y1, z1, None, c, bevel=0.012, segs=2)
    for m in shell.data.materials:
        k.data.materials.append(m)
    for p in k.data.polygons:
        p.material_index = idx
    tk.cut(shell, k)


# ---------------------------------------------------------------- the shell, hollowed
shell = tk.soft('shell', -W2, YF, Z0, W2, YB, Z1, mint, c, r=0.055, cuts=6)
hollow(shell, -CX, YF - 0.08, FZ0, CX, CYB, FZ1)
hollow(shell, -CX, YF - 0.08, ZZ0, CX, CYB, ZZ1)
body.append(shell)
# chrome band round the top, and the turned feet
body.append(tk.box('top_band', -W2 - 0.004, YF - 0.002, Z1 - 0.012, W2 + 0.004, YB + 0.004, Z1 + 0.012, chrome, c, bevel=0.01, segs=3))
FOOT = [(0.0, 0.0), (0.022, 0.0), (0.026, 0.006), (0.02, 0.018), (0.024, 0.034), (0.03, 0.05), (0.0, 0.05)]
for x in (-0.24, 0.24):
    for y in (YF + 0.07, YB - 0.07):
        body.append(tk.lathe('foot', FOOT, (x, y, 0), chrome, c, segs=18))
# kick grille under the fridge door
body.append(tk.box('kick', -0.25, YF - 0.004, Z0 + 0.004, 0.25, YF + 0.01, 0.068, dark, c, bevel=0.003, segs=1))
for i in range(9):
    x = -0.22 + i * 0.055
    body.append(tk.box('kick_slot', x, YF - 0.007, Z0 + 0.012, x + 0.035, YF - 0.003, 0.06, chrome, c, bevel=0.002, segs=1))
# condenser coil on the back
pts = []
for i in range(9):
    z = 0.3 + i * 0.1
    xs = (-0.22, 0.22) if i % 2 == 0 else (0.22, -0.22)
    pts += [(xs[0], YB + 0.016, z), (xs[1], YB + 0.016, z)]
body.append(tk.tube_path('coil', pts, 0.006, dark, c, segs=6))
for x in (-0.15, 0.0, 0.15):
    body.append(tk.rod('coil_bar', (x, YB + 0.024, 0.27), (x, YB + 0.024, 1.13), 0.003, dark, c, segs=5))
# hinge caps down the right-hand edge (the doors turn on these)
HX, HY = W2 - 0.012, YF - 0.03
for z in (0.062, 1.163, 1.187, 1.563):
    body.append(tk.cyl('hinge', HX, HY, z - 0.009, z + 0.009, 0.017, 0.017, chrome, c, segs=14, bevel=0.003))
    body.append(tk.box('hinge_leaf', HX - 0.016, HY, z - 0.007, HX + 0.012, YF + 0.004, z + 0.007, chrome, c, bevel=0.002, segs=1))

# ---------------------------------------------------------------- inside the fridge
# cold plate on the back wall, the light and its dial
body.append(tk.box('cold_plate', -CX + 0.03, CYB - 0.008, FZ0 + 0.3, CX - 0.03, CYB + 0.002, FZ1 - 0.06, trim, c, bevel=0.004, segs=2))
body.append(tk.box('light_house', CX - 0.075, YF + 0.16, FZ1 - 0.05, CX - 0.004, YF + 0.3, FZ1 - 0.006, trim, c, bevel=0.008, segs=2))
body.append(tk.blob('light', (CX - 0.04, YF + 0.23, FZ1 - 0.055), (0.022, 0.05, 0.012), bulb, c, segs=12, rings=8))
body.append(tk.lathe('dial', [(0.0, 0.0), (0.022, 0.0), (0.024, 0.006), (0.018, 0.012), (0.0, 0.013)], (CX - 0.004, YF + 0.1, FZ1 - 0.07), trim, c, segs=18, axis='x'))
# runners on both walls, and three sheets of glass with moulded edges resting on them
SHELF_F, SHELF_B = YF + 0.115, CYB - 0.012      # the shelves stop short of the door's racks
shelf_z = [0.385, 0.615, 0.855]
for z in shelf_z:
    for sx in (-1, 1):
        body.append(tk.box('runner', sx * CX - (0.012 if sx > 0 else 0), SHELF_F, z - 0.012, sx * CX + (0.012 if sx < 0 else 0), SHELF_B, z - 0.002, liner, c, bevel=0.003, segs=1))
    body.append(tk.box('glass', -CX + 0.006, SHELF_F + 0.012, z, CX - 0.006, SHELF_B - 0.01, z + 0.006, glass, c))
    body.append(tk.box('edge_front', -CX + 0.004, SHELF_F, z - 0.004, CX - 0.004, SHELF_F + 0.014, z + 0.012, trim, c, bevel=0.004, segs=2))
    body.append(tk.box('edge_back', -CX + 0.004, SHELF_B - 0.012, z - 0.004, CX - 0.004, SHELF_B, z + 0.016, trim, c, bevel=0.004, segs=2))
tops = shelf_z[1:] + [FZ1 - 0.06]
for i, z in enumerate(shelf_z):
    K.inside('shelf_%d' % (i + 1), (-CX + 0.012, SHELF_F + 0.015, z + 0.006), (CX - 0.012, SHELF_B - 0.012, tops[i] - 0.014))

# two crisper drawers under the lowest sheet of glass
CR_Z0, CR_Z1 = FZ0 + 0.012, shelf_z[0] - 0.02
CR_YF, CR_YB = YF + 0.035, CYB - 0.02
body.append(tk.box('crisper_floor', -CX + 0.004, CR_YF, FZ0, CX - 0.004, CYB, FZ0 + 0.008, liner, c))
body.append(tk.box('crisper_divider', -0.006, CR_YF + 0.01, FZ0, 0.006, CR_YB, CR_Z1 + 0.004, liner, c, bevel=0.003, segs=1))
for n, (x0, x1) in enumerate(((-CX + 0.008, -0.01), (0.01, CX - 0.008))):
    t = 0.005
    obs = [tk.box('tray_floor', x0, CR_YF, CR_Z0, x1, CR_YB, CR_Z0 + t, crisp, c),
           tk.box('tray_left', x0, CR_YF, CR_Z0, x0 + t, CR_YB, CR_Z1, crisp, c),
           tk.box('tray_right', x1 - t, CR_YF, CR_Z0, x1, CR_YB, CR_Z1, crisp, c),
           tk.box('tray_back', x0, CR_YB - t, CR_Z0, x1, CR_YB, CR_Z1, crisp, c),
           tk.box('tray_front', x0, CR_YF, CR_Z0, x1, CR_YF + 0.008, CR_Z1, crisp, c, bevel=0.003, segs=2),
           tk.box('tray_lip', x0 + 0.02, CR_YF - 0.016, CR_Z1 - 0.045, x1 - 0.02, CR_YF + 0.004, CR_Z1 - 0.018, trim, c, bevel=0.007, segs=3)]
    name = 'crisper_%s' % ('left' if n == 0 else 'right')
    K.part(name, obs, kind='drawer', slide=(0, -0.3, 0))
    K.inside(name, (x0 + t, CR_YF + 0.008, CR_Z0 + t), (x1 - t, CR_YB - t, CR_Z1 - 0.01), part=name)

# ---------------------------------------------------------------- inside the freezer
for i in range(9):
    x = -CX + 0.03 + i * (2 * CX - 0.06) / 8
    body.append(tk.rod('wire', (x, YF + 0.03, 1.36), (x, CYB - 0.01, 1.36), 0.0028, chrome, c, segs=5))
for y in (YF + 0.03, (YF + CYB) / 2, CYB - 0.012):
    body.append(tk.rod('wire_cross', (-CX + 0.004, y, 1.357), (CX - 0.004, y, 1.357), 0.004, chrome, c, segs=6))
K.inside('freezer_floor', (-CX + 0.012, YF + 0.02, ZZ0 + 0.004), (CX - 0.012, CYB - 0.012, 1.35))
K.inside('freezer_shelf', (-CX + 0.012, YF + 0.02, 1.364), (CX - 0.012, CYB - 0.012, ZZ1 - 0.01))
# an ice tray left on the wire shelf
ix, iy, iz = -0.13, 0.12, 1.365
body.append(tk.box('ice_tray', ix - 0.11, iy - 0.05, iz, ix + 0.11, iy + 0.05, iz + 0.028, pink, c, bevel=0.006, segs=2))
for a in range(6):
    for b in range(2):
        body.append(tk.box('ice', ix - 0.1 + a * 0.034, iy - 0.04 + b * 0.042, iz + 0.012, ix - 0.1 + a * 0.034 + 0.028, iy - 0.04 + b * 0.042 + 0.036, iz + 0.032, glass, c, bevel=0.004, segs=1))

tk.join(body, 'fridge_retro')


# ---------------------------------------------------------------- the doors
def handle(x, z0, z1, y):
    """Chrome pull: a bar swept between two turned standoffs."""
    out = [tk.tube_path('pull', [(x, y - 0.012, z0 - 0.012), (x, y - 0.042, z0 + 0.02), (x, y - 0.046, (z0 + z1) / 2), (x, y - 0.042, z1 - 0.02), (x, y - 0.012, z1 + 0.012)],
                        [0.011, 0.012, 0.014, 0.012, 0.011], chrome, c, segs=12)]
    for z in (z0 - 0.012, z1 + 0.012):
        out.append(tk.lathe('standoff', [(0.0, 0.0), (0.02, 0.0), (0.021, 0.004), (0.013, 0.01), (0.012, 0.016), (0.0, 0.016)], (x, y, z), chrome, c, segs=16, axis='y'))
        tk.rot(out[-1], rz=180, pivot=(x, y, z))
    return out


def door(name, z0, z1, racks, pull_z, extras=()):
    DF, DB = YF - 0.068, YF - 0.004      # the door's outer face and the face that meets the shell
    obs = [tk.soft('slab', -W2 + 0.004, DF, z0, W2 - 0.004, DB, z1, mint, c, r=0.03, cuts=5)]
    # the gasket: a soft grey frame that seals against the shell
    gx, gz0, gz1 = CX + 0.022, z0 + 0.018, z1 - 0.018
    for (a, b, c0, c1) in ((-gx, gx, gz0, gz0 + 0.016), (-gx, gx, gz1 - 0.016, gz1), (-gx, -gx + 0.016, gz0, gz1), (gx - 0.016, gx, gz0, gz1)):
        obs.append(tk.box('gasket', a, DB - 0.002, c0, b, DB + 0.008, c1, gasket, c, bevel=0.004, segs=2))
    # the liner: a moulded white panel that steps into the compartment
    lx, lz0, lz1 = CX - 0.012, z0 + 0.045, z1 - 0.045
    LB = YF + 0.022
    obs.append(tk.box('liner', -lx, DB - 0.002, lz0, lx, LB, lz1, liner, c, bevel=0.012, segs=3))
    # racks: a moulded tray with cheeks and a chrome rail to hold bottles in
    for i, rz in enumerate(racks):
        RF, RB = LB - 0.004, YF + 0.105
        rx = lx - 0.02
        obs.append(tk.box('rack_floor', -rx, RF, rz, rx, RB, rz + 0.01, liner, c, bevel=0.004, segs=2))
        obs.append(tk.box('rack_lip', -rx, RB - 0.008, rz, rx, RB, rz + 0.03, liner, c, bevel=0.004, segs=2))
        for sx in (-1, 1):
            obs.append(tk.box('rack_cheek', sx * rx - (0.008 if sx > 0 else 0), RF, rz, sx * rx + (0.008 if sx < 0 else 0), RB, rz + 0.075, liner, c, bevel=0.004, segs=2))
        obs.append(tk.rod('rack_rail', (-rx, RB - 0.004, rz + 0.07), (rx, RB - 0.004, rz + 0.07), 0.005, chrome, c, segs=8))
        K.inside('%s_rack_%d' % (name, i + 1), (-rx + 0.01, RF + 0.004, rz + 0.01), (rx - 0.01, RB - 0.01, rz + 0.2), part=name)
    obs += handle(-W2 + 0.07, pull_z[0], pull_z[1], DF)
    obs += list(extras(DF)) if extras else []
    K.part(name, obs, kind='door', hinge=(HX, HY, (z0 + z1) / 2), axis='z', angle=112)


def fridge_extras(DF):
    """What lives on the fridge door: magnets, a shopping note, a chrome badge."""
    out = []
    for (x, z, m, s) in ((0.08, 0.98, pink, 0.02), (0.15, 0.9, peach, 0.017), (0.02, 0.87, chrome, 0.014)):
        out.append(tk.lathe('magnet', [(0.0, 0.0), (s, 0.0), (s * 1.05, 0.003), (s * 0.8, 0.007), (0.0, 0.008)], (x, DF, z), m, c, segs=16, axis='y'))
        tk.rot(out[-1], rz=180, pivot=(x, DF, z))
    out.append(tk.box('note', 0.03, DF - 0.0015, 0.74, 0.15, DF, 0.9, paper, c))
    tk.rot(out[-1], ry=4, pivot=(0.09, DF, 0.9))
    for i in range(4):
        out.append(tk.box('note_line', 0.045, DF - 0.002, 0.86 - i * 0.026, 0.045 + (0.085 if i != 3 else 0.05), DF - 0.0012, 0.864 - i * 0.026, dark, c))
        tk.rot(out[-1], ry=4, pivot=(0.09, DF, 0.9))
    return out


def freezer_extras(DF):
    out = [tk.box('badge', -0.02, DF - 0.006, 1.47, 0.2, DF + 0.002, 1.498, chrome, c, bevel=0.005, segs=3)]
    for i in range(3):
        out.append(tk.box('badge_bar', 0.0 + i * 0.058, DF - 0.008, 1.478, 0.045 + i * 0.058, DF - 0.004, 1.49, mint, c, bevel=0.002, segs=1))
    return out


door('door_fridge', 0.072, 1.158, [0.17, 0.47, 0.8], (0.78, 1.04), fridge_extras)
door('door_freezer', 1.192, 1.572, [1.26], (1.27, 1.43), freezer_extras)

K.finish()
