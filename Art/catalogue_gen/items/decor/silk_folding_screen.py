import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
from mathutils import Vector
tk = K.start('silk_folding_screen')
M = tk.mat
c = tk.col('item')

# A Chinese folding screen: four tall panels standing in a zigzag, each a black-lacquered frame with a gilt inner
# moulding round a painted silk panel (cream silk: a gnarled plum tree in blossom running across all four, cranes
# flying and standing), a pierced lattice band at the top and bottom of each panel, brass hinges between them, and
# little bracket feet.
black = M('paint_lacquer_black', '#1E1514', rough=0.25, paint=0.04, scale=4)
gilt = M('paint_gilt', '#D7A944', rough=0.35, paint=0.05, scale=8)
silk = M('fabric_silk_cream', '#EFE3C4', rough=0.7, paint=0.04, scale=8)
bark = M('paint_ink_bark', '#3B2A22', rough=0.8, paint=0.04)
blossom = M('paint_plum_blossom', '#E9A1AE', rough=0.8, paint=0.03)
white = M('paint_crane_white', '#FBFAF6', rough=0.8, paint=0.02)
red = M('paint_crane_red', '#C42A2A', rough=0.8, paint=0.02)
brass = M('metal_brass_bright', '#D2AE55', rough=0.3, paint=0.03, scale=6)

PW, PH, Z0 = 0.46, 1.72, 0.06      # panel width, height, raised off the floor
ANG = 28                             # each panel's turn from the screen's line
FR = 0.035
random.seed(5)
parts = []
# the zigzag: panel k's left edge at x_k, turned +ANG or -ANG
cur = Vector((-2 * PW * math.cos(math.radians(ANG)), 0, Z0))
for k in range(4):
    a = math.radians(ANG if k % 2 == 0 else -ANG)
    right = Vector((math.cos(a), math.sin(a), 0))
    nrm = Vector((-math.sin(a), math.cos(a), 0)) * -1      # towards the viewer
    left = cur.copy()
    centre = left + right * (PW / 2) + Vector((0, 0, PH / 2))
    obs = []
    # frame: four bevelled members round the panel, lying in its plane
    def member(u0, v0, u1, v1, mat=black, d=0.03):
        o = tk.box('member', u0, -d / 2, v0, u1, d / 2, v1, mat, c, bevel=0.005, segs=2)
        for v in o.data.vertices:
            p = v.co.copy()
            v.co = left + right * p.x + Vector((0, 0, p.z)) + Vector((-math.sin(a), math.cos(a), 0)) * p.y
        return o
    obs += [member(0, 0, PW, FR), member(0, PH - FR, PW, PH), member(0, 0, FR, PH), member(PW - FR, 0, PW, PH)]
    obs += [member(FR, 0.24, PW - FR, 0.26), member(FR, PH - 0.26, PW - FR, PH - 0.24)]
    # silk and its painting
    sc = left + right * (PW / 2) + Vector((0, 0, PH / 2))
    up = Vector((0, 0, 1))
    sh = [('rect', 0, 0, PW - 2 * FR, PH - 0.52, gilt), ('rect', 0, 0, PW - 2 * FR - 0.012, PH - 0.532, silk)]
    # the plum tree: a trunk on the first panel, branches running on across the others
    if k == 0:
        for i in range(8):
            sh.append(('disc', -0.08 + i * 0.012, -0.5 + i * 0.09, 0.035 - i * 0.002, 0.06, bark))
    for i in range(10):
        u = -PW / 2 + 0.05 + i * (PW - 0.1) / 9
        v = 0.2 + 0.18 * math.sin((k * 9 + i) * 0.45) + (0.1 if k == 0 else 0)
        sh.append(('disc', u, v, 0.03, 0.009, bark))
        if i % 2 == 0:
            for j in range(3):
                bu, bv = u + random.uniform(-0.04, 0.04), v + random.uniform(-0.05, 0.06)
                sh += W.flower_flat(bu, bv, 0.016, blossom, white, n=5)
    # cranes on panels 1 and 2: body, neck, red crown, black-tipped wings
    if k in (1, 2):
        cu, cv = (0.0, -0.25) if k == 1 else (0.02, 0.45)
        sh += [('disc', cu, cv, 0.06, 0.03, white), ('rect', cu + 0.05, cv + 0.06, 0.008, 0.1, white), ('disc', cu + 0.055, cv + 0.115, 0.014, 0.012, white),
               ('disc', cu + 0.057, cv + 0.124, 0.006, 0.005, red), ('disc', cu - 0.05, cv + 0.012, 0.04, 0.012, bark),
               ('rect', cu - 0.01, cv - 0.09, 0.004, 0.12, bark), ('rect', cu + 0.015, cv - 0.09, 0.004, 0.12, bark)]
    obs.append(W.flat('silk', tuple(sc + Vector((-math.sin(a), math.cos(a), 0)) * -0.0, ), tuple(right), tuple(up), sh, c))
    # lattice bands top and bottom
    for vz in (0.125, PH - 0.125):
        obs += W.lattice('lattice', tuple(left + right * (PW / 2) + Vector((0, 0, vz))), tuple(right), (0, 0, 1), PW - 2 * FR, 0.21, 0.05, 0.008, black, depth=0.014, frame=0.006)
    # bracket feet
    for u in (0.04, PW - 0.04):
        p = left + right * u
        obs.append(tk.box('foot', p.x - 0.03, p.y - 0.03, -Z0, p.x + 0.03, p.y + 0.03, 0.0, black, c, bevel=0.006, segs=2))
        for v in obs[-1].data.vertices:
            v.co.z += Z0
    parts += obs
    # hinges to the next panel
    if k < 3:
        hp = left + right * PW
        for z in (0.35, PH / 2, PH - 0.35):
            parts.append(tk.box('hinge', hp.x - 0.008, hp.y - 0.02, Z0 + z - 0.03, hp.x + 0.008, hp.y + 0.02, Z0 + z + 0.03, brass, c, bevel=0.003, segs=1))
    cur = left + right * PW

tk.join(parts, 'silk_folding_screen')
K.finish()
