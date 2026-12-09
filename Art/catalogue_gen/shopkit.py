"""The corner shop's fittings: shelving, the counter, a brass till, a self-checkout, a shopping basket, the sign board
over the door and the striped awning over the window. Real sizes in metres, standing on z = 0 with the foot at the
origin (the sign and the awning hang from the origin, on the wall): x across, front towards -y, z up.

    import cat_kit as K, shopkit
    tk = K.start('shop_shelf'); shopkit.shop_shelf(tk); K.finish()
"""
import bpy, bmesh, math, random
from mathutils import Vector
import cat_kit as K
import tk as _tk
import streetkit as S

tk = _tk


def _c():
    return tk.col('item')


def _woods(tk):
    return (tk.mat('wood_shop_oak', '#C99A66', rough=0.6, paint=0.06, scale=5), tk.mat('paint_shop_cream', '#FBF3E4', rough=0.6, paint=0.03, scale=5),
            tk.mat('paint_shop_mint', '#BFE3D0', rough=0.6, paint=0.04, scale=5))


def shop_shelf(tk):
    """A shop's shelving: four shelves between two shaped ends, a boarded back, a little cornice. Shelves at 0.27, 0.67, 1.07 and 1.44."""
    c = _c()
    oak, cream, mint = _woods(tk)
    W, D, H = 0.8, 0.42, 1.72
    for sx in (-1, 1):
        side = [(0.0, 0.0), (D, 0.0), (D, 1.5), (D - 0.05, 1.62), (D - 0.14, H), (0.0, H)]
        S.prism('end', [(-u, v) for u, v in side], sx * W - 0.015, sx * W + 0.015, mint, c, axis='x')
    for i in range(10):
        x0 = -W + i * (2 * W / 10)
        tk.box('board', x0 + 0.003, -0.02, 0.08, x0 + 2 * W / 10 - 0.003, 0.0, H - 0.02, cream, c, bevel=0.004, segs=1)
    tk.box('plinth', -W, -D + 0.04, 0.0, W, -0.02, 0.09, mint, c, bevel=0.006, segs=2)
    for k, z in enumerate((0.27, 0.67, 1.07, 1.44)):
        d = D - (0.0 if k < 3 else 0.1)
        tk.box('shelf', -W + 0.015, -d, z - 0.03, W - 0.015, -0.02, z, oak, c, bevel=0.006, segs=2)
        tk.box('lip', -W + 0.015, -d - 0.008, z - 0.03, W - 0.015, -d, z + 0.018, mint, c, bevel=0.004, segs=2)
    tk.box('cornice', -W - 0.03, -0.2, H - 0.03, W + 0.03, 0.01, H + 0.02, mint, c, bevel=0.012, segs=3)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))


def shop_counter(tk):
    """The shop counter: a panelled front, an oak top with a rounded edge. Top at 0.95."""
    c = _c()
    oak, cream, mint = _woods(tk)
    W, D = 1.0, 0.33
    tk.box('carcass', -W, -D, 0.08, W, D, 0.9, mint, c, bevel=0.008, segs=2)
    tk.box('plinth', -W + 0.03, -D + 0.04, 0.0, W - 0.03, D, 0.08, cream, c, bevel=0.004, segs=1)
    for i in range(3):
        x0 = -W + 0.08 + i * ((2 * W - 0.16) / 3)
        x1 = x0 + (2 * W - 0.16) / 3 - 0.06
        tk.box('panel_frame', x0, -D - 0.012, 0.16, x1, -D, 0.82, cream, c, bevel=0.006, segs=2)
        tk.box('panel', x0 + 0.05, -D - 0.018, 0.21, x1 - 0.05, -D - 0.01, 0.77, mint, c, bevel=0.008, segs=2)
    tk.box('top', -W - 0.04, -D - 0.05, 0.9, W + 0.04, D + 0.02, 0.95, oak, c, bevel=0.02, segs=4)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))


def shop_till(tk):
    """An old brass cash register on a marble slab: rows of round keys, a glass-topped box where the price pops up, a
    crank at the side, the drawer under."""
    c = _c()
    brass = tk.mat('metal_shop_brass', '#D9B36A', rough=0.3, paint=0.04, scale=9)
    dark = tk.mat('metal_shop_dark', '#4A3A2E', rough=0.5, paint=0.04)
    marble = tk.mat('stone_shop_marble', '#EFEAE4', rough=0.4, paint=0.05, scale=4)
    key = tk.mat('paint_shop_key', '#FBF3E4', rough=0.5, paint=0.0)
    flag = tk.mat('paint_shop_flag', '#F6A6BE', rough=0.5, paint=0.0)
    glass = tk.mat('glass_shop_till', '#DDEFF2', rough=0.15, paint=0.0)
    tk.box('slab', -0.23, -0.22, 0.0, 0.23, 0.22, 0.03, marble, c, bevel=0.008, segs=3)
    tk.box('drawer_case', -0.21, -0.2, 0.03, 0.21, 0.2, 0.13, brass, c, bevel=0.01, segs=3)
    tk.box('drawer', -0.19, -0.208, 0.045, 0.19, -0.2, 0.118, dark, c, bevel=0.004, segs=2)
    tk.lathe('pull', [(0.0, 0.0), (0.012, 0.0), (0.016, 0.01), (0.01, 0.018), (0.0, 0.02)], (0, -0.208, 0.08), brass, c, segs=14, axis='y')
    # the body: a slope of keys rising to the back, bulging sides
    tk.loft('body', [((0, 0.0, 0.13), 0.2, 0.19), ((0, 0.02, 0.22), 0.195, 0.17), ((0, 0.07, 0.31), 0.185, 0.12), ((0, 0.1, 0.36), 0.18, 0.09)], brass, c, n=28, p=5)
    for row in range(4):
        for col in range(7):
            x = -0.135 + col * 0.045
            y = -0.15 + row * 0.045
            z = 0.2 + row * 0.042
            tk.cyl('stem', x, y, z - 0.03, z, 0.004, 0.004, dark, c, segs=6)
            tk.cyl('key', x, y, z, z + 0.008, 0.015, 0.014, key if (row + col) % 5 else flag, c, segs=12, bevel=0.002)
    tk.box('window_case', -0.17, 0.02, 0.36, 0.17, 0.17, 0.47, brass, c, bevel=0.012, segs=3)
    tk.box('window', -0.15, 0.012, 0.375, 0.15, 0.02, 0.455, glass, c, bevel=0.003, segs=1)
    for i, x in enumerate((-0.09, -0.03, 0.03, 0.09)):
        tk.box('price', x - 0.022, 0.022, 0.385, x + 0.022, 0.03, 0.445, key if i != 1 else flag, c, bevel=0.002, segs=1)
    S.prism('crest', [(-0.17, 0.47), (0.17, 0.47), (0.15, 0.485), (0.08, 0.5), (0.03, 0.525), (0.0, 0.535), (-0.03, 0.525), (-0.08, 0.5), (-0.15, 0.485)], 0.03, 0.16, brass, c)
    tk.rod('crank_axle', (0.19, 0.03, 0.25), (0.25, 0.03, 0.25), 0.01, brass, c)
    tk.rod('crank_arm', (0.25, 0.03, 0.25), (0.25, -0.05, 0.31), 0.008, brass, c)
    tk.rod('crank_grip', (0.25, -0.05, 0.31), (0.3, -0.05, 0.31), 0.012, dark, c)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))


def shop_selfcheckout(tk):
    """A self-checkout: a cabinet with a glass scanning bed, a tilted screen on a post, a card reader, a shelf with a
    paper bag standing open on it, and a light on a pole that shows green."""
    c = _c()
    oak, cream, mint = _woods(tk)
    dark = tk.mat('metal_shop_dark', '#4A3A2E', rough=0.5, paint=0.04)
    steel = tk.mat('metal_shop_steel', '#C9CED2', rough=0.35, paint=0.03)
    screen = tk.mat('lamp_shop_screen', '#CFEFFF', rough=0.3, paint=0.0, emit='#BFE8FF', emit_strength=1.0)
    bed = tk.mat('glass_shop_scanner', '#2B3440', rough=0.1, paint=0.0)
    green = tk.mat('lamp_shop_green', '#9EF0B0', rough=0.4, paint=0.0, emit='#7BE896', emit_strength=1.2)
    paper = tk.mat('paper_shop_bag', '#D8B98C', rough=0.9, paint=0.06, scale=8)
    tk.box('cabinet', -0.55, -0.3, 0.06, 0.05, 0.3, 0.9, mint, c, bevel=0.012, segs=3)
    tk.box('plinth', -0.53, -0.27, 0.0, 0.03, 0.28, 0.06, dark, c)
    tk.box('top', -0.57, -0.33, 0.9, 0.07, 0.31, 0.94, steel, c, bevel=0.012, segs=3)
    tk.box('scan_bed', -0.47, -0.25, 0.938, -0.03, 0.12, 0.944, bed, c, bevel=0.002, segs=1)
    tk.box('door', -0.5, -0.306, 0.14, 0.0, -0.3, 0.82, cream, c, bevel=0.008, segs=2)
    # the bagging shelf, lower, with a paper bag
    tk.box('bag_shelf', 0.05, -0.3, 0.52, 0.55, 0.3, 0.56, steel, c, bevel=0.01, segs=3)
    tk.box('bag_leg', 0.47, -0.26, 0.0, 0.53, 0.26, 0.52, mint, c, bevel=0.008, segs=2)
    bag = [(-0.13, 0.0), (0.13, 0.0), (0.135, 0.3), (0.12, 0.34), (-0.12, 0.34), (-0.135, 0.3)]
    b = S.prism('bag', [(0.3 + u, 0.56 + v) for u, v in bag], -0.09, 0.09, paper, c)
    for hx in (0.24, 0.36):
        tk.arc('bag_handle', (hx, 0.0, 0.9), 0.045, 0, 180, 0.004, paper, c, plane='xz', steps=10, segs=5)
    # the screen on its post, tilted towards whoever stands at the front
    tk.cyl('post', -0.25, 0.22, 0.94, 1.32, 0.025, 0.022, steel, c, segs=14)
    s1 = tk.box('screen_case', -0.45, 0.19, 1.2, -0.05, 0.23, 1.5, dark, c, bevel=0.01, segs=3)
    s2 = tk.box('screen', -0.43, 0.184, 1.22, -0.07, 0.19, 1.48, screen, c, bevel=0.002, segs=1)
    for s in (s1, s2):
        tk.rot(s, rx=-16, pivot=(-0.25, 0.21, 1.35))
    # the card reader on a little arm
    tk.rod('reader_arm', (0.02, -0.2, 0.94), (0.02, -0.24, 1.08), 0.012, steel, c)
    r1 = tk.box('reader', -0.03, -0.29, 1.05, 0.07, -0.2, 1.2, dark, c, bevel=0.008, segs=2)
    r2 = tk.box('reader_screen', -0.02, -0.294, 1.15, 0.06, -0.289, 1.19, screen, c)
    keys = [tk.box('reader_key', -0.02 + (i % 3) * 0.03, -0.294, 1.06 + (i // 3) * 0.028, -0.0 + (i % 3) * 0.03, -0.289, 1.08 + (i // 3) * 0.028, steel, c) for i in range(9)]
    for s in [r1, r2] + keys:
        tk.rot(s, rx=-28, pivot=(0.02, -0.245, 1.12))
    # the light on its pole
    tk.cyl('pole', -0.5, 0.25, 0.94, 1.72, 0.012, 0.012, steel, c, segs=10)
    tk.lathe('light', [(0.0, 1.72), (0.03, 1.72), (0.035, 1.76), (0.03, 1.82), (0.0, 1.84)], (-0.5, 0.25, 0), green, c, segs=16)
    K.centre(0, 0)
    K.mark('front', (0, -0.7, 0))
    K.mark('bag', (0.3, 0, 0.56))


def shop_basket(tk):
    """A wicker shopping basket: woven rings round upright stakes, two hooped handles."""
    c = _c()
    wicker = tk.mat('wood_shop_wicker', '#C9A26B', rough=0.75, paint=0.08, scale=14)
    wicker2 = tk.mat('wood_shop_wicker_dark', '#A9814F', rough=0.75, paint=0.08, scale=14)
    A, B, H = 0.2, 0.14, 0.2

    def ring(z, grow, wob, mat, r):
        pts = []
        n = 44
        for i in range(n):
            a = i * math.tau / n
            k = 1 + grow + wob * math.sin(a * 11)
            # a rounded rectangle, not an ellipse
            ca, sa = math.cos(a), math.sin(a)
            px = A * k * (abs(ca) ** 0.55) * (1 if ca >= 0 else -1)
            py = B * k * (abs(sa) ** 0.55) * (1 if sa >= 0 else -1)
            pts.append((px, py, z))
        tk.tube_path('weave', pts, r, mat, c, segs=6, closed=True)

    tk.box('floor', -A + 0.03, -B + 0.03, 0.0, A - 0.03, B - 0.03, 0.012, wicker2, c, bevel=0.02, segs=3)
    rows = 11
    for i in range(rows):
        t = i / (rows - 1)
        ring(0.012 + t * H, 0.12 * t, 0.012 * (1 if i % 2 else -1), wicker if i % 2 else wicker2, 0.0085)
    ring(0.012 + H + 0.008, 0.13, 0.0, wicker2, 0.012)
    for i in range(22):
        a = i * math.tau / 22
        ca, sa = math.cos(a), math.sin(a)
        px = A * (abs(ca) ** 0.55) * (1 if ca >= 0 else -1)
        py = B * (abs(sa) ** 0.55) * (1 if sa >= 0 else -1)
        tk.rod('stake', (px, py, 0.005), (px * 1.12, py * 1.12, H + 0.015), 0.005, wicker2, c, segs=5)
    for sy in (-1, 1):
        pts = [(-0.11 * math.cos(math.radians(a)), sy * B * (1.1 - 0.6 * math.sin(math.radians(a))), H + 0.01 + 0.17 * math.sin(math.radians(a))) for a in range(0, 181, 12)]
        tk.tube_path('handle', pts, 0.008, wicker2, c, segs=7)
    K.centre(0, 0)


def shop_sign(tk):
    """The shop's name board for over the door: raised letters in a moulded frame. It hangs from its middle, on the wall (y = 0), facing -y."""
    c = _c()
    oak, cream, mint = _woods(tk)
    ink = tk.mat('paint_shop_sign_ink', '#C7577C', rough=0.5, paint=0.03)
    gold = tk.mat('metal_shop_brass', '#D9B36A', rough=0.3, paint=0.04, scale=9)
    W, H = 1.5, 0.26
    tk.box('board', -W, -0.035, -H, W, 0.0, H, cream, c, bevel=0.008, segs=2)
    for x0, z0, x1, z1 in ((-W - 0.03, H, W + 0.03, H + 0.05), (-W - 0.03, -H - 0.05, W + 0.03, -H), (-W - 0.03, -H, -W, H), (W, -H, W + 0.03, H)):
        tk.box('frame', x0, -0.06, z0, x1, 0.0, z1, mint, c, bevel=0.012, segs=3)
    cu = bpy.data.curves.new('letters', 'FONT')
    cu.body = 'CORNER  SHOP'
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
    cu.size = 0.3; cu.extrude = 0.012; cu.bevel_depth = 0.003
    ob = bpy.data.objects.new('letters', cu)
    c.objects.link(ob)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.location = (0, -0.047, -0.01)
    cu.materials.append(ink)
    for sx in (-1, 1):
        tk.lathe('boss', [(0.0, 0.0), (0.035, 0.0), (0.04, 0.012), (0.02, 0.028), (0.0, 0.032)], (sx * (W - 0.12), -0.035, 0), gold, c, segs=16, axis='y')
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))


def shop_awning(tk):
    """A striped awning, pink and cream, sloping out over the shop window on two iron stays, its edge scalloped.
    It hangs from the middle of its top edge, on the wall (y = 0), reaching out towards -y."""
    c = _c()
    a = tk.mat('cloth_shop_awning_pink', '#F6A6BE', rough=0.8, paint=0.05, scale=6)
    b = tk.mat('cloth_shop_awning_cream', '#FBF3E4', rough=0.8, paint=0.04, scale=6)
    iron = S._iron(tk)
    W, OUT, DROP, n = 1.8, 1.05, 0.5, 12
    sw = 2 * W / n
    for i in range(n):
        x0, x1 = -W + i * sw, -W + (i + 1) * sw
        m = a if i % 2 == 0 else b
        bm = bmesh.new()
        # the slope, sagging a little between wall and rail
        rows = 6
        grid = []
        for r in range(rows + 1):
            t = r / rows
            y = -OUT * t
            z = -DROP * t - 0.03 * math.sin(math.pi * t)
            grid.append((bm.verts.new((x0, y, z)), bm.verts.new((x1, y, z))))
        for r in range(rows):
            bm.faces.new((grid[r][0], grid[r][1], grid[r + 1][1], grid[r + 1][0]))
        # the scalloped valance hanging from the rail
        steps = 8
        top = [bm.verts.new((x0 + sw * k / steps, -OUT, -DROP)) for k in range(steps + 1)]
        low = [bm.verts.new((x0 + sw * k / steps, -OUT - 0.005, -DROP - 0.1 - 0.07 * math.sin(math.pi * k / steps))) for k in range(steps + 1)]
        for k in range(steps):
            bm.faces.new((top[k], top[k + 1], low[k + 1], low[k]))
        S._mesh('stripe', bm, m, c, angle=60)
    tk.rod('rail', (-W, -OUT, -DROP), (W, -OUT, -DROP), 0.014, iron, c)
    tk.rod('wall_rail', (-W, -0.01, 0.0), (W, -0.01, 0.0), 0.016, iron, c)
    for sx in (-1, 1):
        tk.rod('arm', (sx * W, -0.01, 0.0), (sx * W, -OUT, -DROP), 0.012, iron, c)
        tk.rod('stay', (sx * W, -0.01, -DROP - 0.35), (sx * W, -OUT, -DROP), 0.01, iron, c)
        # the cloth cheek at each end
        bm = bmesh.new()
        v = [bm.verts.new(p) for p in ((sx * W, 0, 0), (sx * W, -OUT, -DROP), (sx * W, 0, -DROP))]
        bm.faces.new(v)
        S._mesh('cheek', bm, a, c, angle=0)
    K.centre(0, 0)
    K.mark('front', (0, -0.6, 0))
