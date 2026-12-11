import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('mahjong_table')
M = tk.mat
c = tk.col('item')

# A traditional Chinese mahjong table: hongmu (rosewood) frame, a green baize well with a raised rim so the tiles
# can't slide off, a waisted apron with a shallow drawer on every side (each player keeps their counters in it),
# square legs ending in inward-turned horse-hoof feet, humpback stretchers.
wood = M('wood_hongmu', '#5B2A1F', rough=0.45, paint=0.05, scale=4)
wood_lt = M('wood_hongmu_bead', '#74382A', rough=0.4, paint=0.04, scale=5)
wood_in = M('wood_drawer_inside', '#A9754E', rough=0.7, paint=0.04, scale=4)
baize = M('fabric_baize_green', '#2E6A47', rough=1.0, paint=0.05, scale=14)
brass = M('metal_brass_old', '#C29A45', rough=0.35, paint=0.03, scale=6)

A = 0.46          # half the top's outer width
H = 0.78          # height to the top of the rim
TOP0 = 0.725      # underside of the top frame
WELL = 0.752      # the baize surface
RIM_IN = 0.405    # half width of the baize well
APRON0 = 0.64     # bottom of the apron
LEG = 0.026       # half thickness of a leg
LX = A - 0.045    # leg centre, in from the corner

parts = []

# --- the top: a mitred frame round a baize well, the rim standing proud of the cloth
parts.append(tk.box('top_bed', -A + 0.02, -A + 0.02, TOP0, A - 0.02, A - 0.02, WELL - 0.004, wood, c, bevel=0.004, segs=2))
for n, (x0, y0, x1, y1) in {
        's': (-A, -A, A, -RIM_IN), 'n': (-A, RIM_IN, A, A),
        'w': (-A, -RIM_IN, -RIM_IN, RIM_IN), 'e': (RIM_IN, -RIM_IN, A, RIM_IN)}.items():
    parts.append(tk.box('rim_' + n, x0, y0, TOP0, x1, y1, H, wood, c, bevel=0.008, segs=3))
# a beaded edge (a small round moulding) running round the rim's outer lip and the top's underside
lip = [(-A, -A, H - 0.006), (A, -A, H - 0.006), (A, A, H - 0.006), (-A, A, H - 0.006)]
parts.append(tk.tube_path('rim_bead', lip, 0.006, wood_lt, c, segs=8, closed=True))
low = [(-A + 0.004, -A + 0.004, TOP0 + 0.004), (A - 0.004, -A + 0.004, TOP0 + 0.004),
       (A - 0.004, A - 0.004, TOP0 + 0.004), (-A + 0.004, A - 0.004, TOP0 + 0.004)]
parts.append(tk.tube_path('top_bead', low, 0.005, wood_lt, c, segs=8, closed=True))
# the baize, slightly padded, and a fine inner cove where cloth meets rim
parts.append(tk.soft('baize', -RIM_IN, -RIM_IN, WELL - 0.006, RIM_IN, RIM_IN, WELL, baize, c, r=0.004, puff=0.001, cuts=6))
cove = [(-RIM_IN, -RIM_IN, WELL), (RIM_IN, -RIM_IN, WELL), (RIM_IN, RIM_IN, WELL), (-RIM_IN, RIM_IN, WELL)]
parts.append(tk.tube_path('cove', cove, 0.004, wood_lt, c, segs=6, closed=True))

# --- legs: square, slightly tapered, each ending in a horse-hoof foot that turns in towards the middle
for sx in (-1, 1):
    for sy in (-1, 1):
        cx, cy = sx * LX, sy * LX
        ix, iy = -sx, -sy                 # inward
        secs = [
            ((cx + ix * 0.012, cy + iy * 0.012, 0.0), LEG + 0.006, LEG + 0.006),
            ((cx + ix * 0.014, cy + iy * 0.014, 0.012), LEG + 0.009, LEG + 0.009),
            ((cx + ix * 0.010, cy + iy * 0.010, 0.035), LEG + 0.006, LEG + 0.006),
            ((cx + ix * 0.004, cy + iy * 0.004, 0.06), LEG - 0.002, LEG - 0.002),
            ((cx, cy, 0.09), LEG - 0.003, LEG - 0.003),
            ((cx, cy, 0.35), LEG - 0.001, LEG - 0.001),
            ((cx, cy, TOP0 - 0.002), LEG + 0.001, LEG + 0.001),
        ]
        parts.append(tk.loft('leg', secs, wood, c, n=20, p=4.0))

# --- the waisted apron: a recessed waist band under the top, then the apron board with a drawer opening
FACE = LX - LEG + 0.004           # outer face of the apron, flush with the legs' outer faces
DW = 0.16                         # half width of each drawer
DD = 0.225                        # how deep each drawer is (four meet in the middle without touching)
D0, D1 = APRON0 + 0.012, TOP0 - 0.032
WAIST0 = TOP0 - 0.02
for k in range(4):
    obs = []
    # waist (a recessed band) and the bead under it
    obs.append(tk.box('waist', -LX + LEG, -FACE + 0.012, WAIST0, LX - LEG, -FACE + 0.03, TOP0, wood, c, bevel=0.002, segs=1))
    obs.append(tk.rod('waist_bead', (-LX + LEG, -FACE + 0.008, WAIST0), (LX - LEG, -FACE + 0.008, WAIST0), 0.004, wood_lt, c, segs=8))
    # apron board either side of the drawer opening, and a strip under it with a carved ogee-shaped bottom edge
    obs.append(tk.box('apron_l', -LX + LEG, -FACE, APRON0, -DW - 0.004, -FACE + 0.02, WAIST0, wood, c, bevel=0.003, segs=2))
    obs.append(tk.box('apron_r', DW + 0.004, -FACE, APRON0, LX - LEG, -FACE + 0.02, WAIST0, wood, c, bevel=0.003, segs=2))
    obs.append(tk.box('apron_top', -DW - 0.004, -FACE, D1 + 0.002, DW + 0.004, -FACE + 0.02, WAIST0, wood, c, bevel=0.002, segs=1))
    obs.append(tk.box('apron_low', -DW - 0.004, -FACE, APRON0, DW + 0.004, -FACE + 0.02, D0 - 0.002, wood, c, bevel=0.002, segs=1))
    # the cusped (kunmen) profile hanging below the apron between the legs: a gentle double curve, then a beaded edge
    curve = []
    span = LX - LEG
    for i in range(25):
        t = -1 + 2 * i / 24
        x = t * span
        dip = 0.024 * (1 - abs(t) ** 2.2) + 0.006 * math.cos(t * math.pi * 3) * (1 - abs(t))
        curve.append((x, -FACE + 0.01, APRON0 - dip))
    for i in range(len(curve) - 1):
        (xa, ya, za), (xb, yb, zb) = curve[i], curve[i + 1]
        obs.append(tk.box('kunmen', xa, -FACE + 0.002, min(za, zb), xb, -FACE + 0.018, APRON0 + 0.001, wood, c))
    obs.append(tk.tube_path('kunmen_bead', [(x, -FACE + 0.004, z) for x, y, z in curve], 0.0035, wood_lt, c, segs=6))
    # inside rail that carries the drawer
    obs.append(tk.box('runner', -DW, -FACE + 0.02, D0 - 0.012, DW, -FACE + DD + 0.02, D0 - 0.002, wood_in, c))
    for o in obs:
        tk.rot(o, rz=90 * k, pivot=(0, 0, 0))
    parts += obs

    # the drawer: a front with a cock-bead border and a brass drop pull, on a box 0.3 deep
    q = []
    fy = -FACE
    q.append(tk.box('drawer_front', -DW, fy, D0, DW, fy + 0.02, D1, wood, c, bevel=0.003, segs=2))
    border = [(-DW + 0.012, fy - 0.001, D0 + 0.01), (DW - 0.012, fy - 0.001, D0 + 0.01),
              (DW - 0.012, fy - 0.001, D1 - 0.01), (-DW + 0.012, fy - 0.001, D1 - 0.01)]
    q.append(tk.tube_path('drawer_bead', border, 0.0025, wood_lt, c, segs=6, closed=True))
    q.append(tk.box('drawer_floor', -DW + 0.01, fy + 0.02, D0 + 0.004, DW - 0.01, fy + DD, D0 + 0.012, wood_in, c))
    q.append(tk.box('drawer_side_l', -DW + 0.01, fy + 0.02, D0 + 0.004, -DW + 0.02, fy + DD, D1 - 0.012, wood_in, c))
    q.append(tk.box('drawer_side_r', DW - 0.02, fy + 0.02, D0 + 0.004, DW - 0.01, fy + DD, D1 - 0.012, wood_in, c))
    q.append(tk.box('drawer_back', -DW + 0.02, fy + DD - 0.01, D0 + 0.004, DW - 0.02, fy + DD, D1 - 0.012, wood_in, c))
    pz = (D0 + D1) / 2
    # brass back plate (a round rosette) and a drop ring hanging from it
    q.append(tk.lathe('pull_plate', [(0.0, 0.0), (0.014, 0.0), (0.015, 0.002), (0.012, 0.004), (0.004, 0.006), (0.0, 0.0065)],
                      (0, fy, pz + 0.004), brass, c, segs=20, axis='y', resample=3))
    tk.rot(q[-1], rx=180, pivot=(0, fy, pz + 0.004))
    q.append(tk.arc('pull_ring', (0, fy - 0.008, pz - 0.006), 0.011, 0, 360, 0.0022, brass, c, plane='xz', steps=20, segs=8))
    for o in q:
        tk.rot(o, rz=90 * k, pivot=(0, 0, 0))
    ang = math.radians(90 * k)
    slide = (0.17 * math.sin(ang), -0.17 * math.cos(ang), 0)
    name = ['drawer_south', 'drawer_east', 'drawer_north', 'drawer_west'][k]
    K.part(name, q, kind='drawer', slide=slide)
    # the drawer's tray, turned with it
    lo = (-DW + 0.02, fy + 0.025, D0 + 0.012)
    hi = (DW - 0.02, fy + DD - 0.01, D1 - 0.012)
    def turn(p):
        return (p[0] * math.cos(ang) - p[1] * math.sin(ang), p[0] * math.sin(ang) + p[1] * math.cos(ang), p[2])
    K.inside(name, turn(lo), turn(hi), part=name)

# --- humpback stretchers (luoguo chen) between the legs, low down, rising in the middle
for k in range(4):
    pts = []
    for i in range(13):
        t = -1 + 2 * i / 12
        x = t * (LX - LEG)
        z = 0.16 + 0.035 * (1 - t * t) ** 1.4 if abs(t) < 0.75 else 0.16 + 0.035 * (1 - 0.5625) ** 1.4 * (1 - (abs(t) - 0.75) / 0.25 * 0.2)
        pts.append((x, -LX, z))
    o = tk.tube_path('stretcher', pts, 0.012, wood, c, segs=10)
    tk.rot(o, rz=90 * k, pivot=(0, 0, 0))
    parts.append(o)

# where the four players' tiles stand and the wall is built: the game lays tiles on the baize
K.mark('well_lo', (-RIM_IN, -RIM_IN, WELL))
K.mark('well_hi', (RIM_IN, RIM_IN, WELL))

tk.join(parts, 'mahjong_table')
K.finish()
