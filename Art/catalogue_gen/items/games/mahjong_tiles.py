import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('mahjong_tiles')
M = tk.mat
c = tk.col('item')

# The Hong Kong set: 34 kinds (four of each in play) and the 8 flowers and seasons. Each kind is a piece of its own
# ('mahjong_tiles__<kind>'), a tile standing up with its face to the front (-y): a bone-white face layer on a jade
# green back, the face's art in the classic red, green, blue and black. The game makes the 144 tiles from these.
ivory = M('plastic_tile_ivory', '#F4EEDC', rough=0.3, paint=0.02, scale=10)
jade = M('plastic_tile_jade', '#2F8A5E', rough=0.3, paint=0.03, scale=10)
red = M('paint_tile_red', '#C42A2A', rough=0.4, paint=0.02)
green = M('paint_tile_green', '#1F7A45', rough=0.4, paint=0.02)
blue = M('paint_tile_blue', '#24489A', rough=0.4, paint=0.02)
black = M('paint_tile_black', '#1C1A1A', rough=0.4, paint=0.02)
gold = M('paint_tile_gold', '#C9962F', rough=0.4, paint=0.02)

TW, TD, TH = 0.030, 0.022, 0.040     # width, thickness, height
FACE_Y = -TD / 2


def tile_body(x):
    """The blank tile at x: ivory face part and jade back, softly rounded."""
    front = tk.box('face', x - TW / 2, -TD / 2, 0, x + TW / 2, TD * 0.18, TH, ivory, c, bevel=0.0028, segs=2)
    back = tk.box('back', x - TW / 2, TD * 0.16, 0, x + TW / 2, TD / 2, TH, jade, c, bevel=0.0028, segs=2)
    return [front, back]


def art(x, shapes):
    return W.flat('art', (x, FACE_Y - 0.0002, TH / 2), (1, 0, 0), (0, 0, 1), shapes, c)


def glyph(x, text, h, mat, dz=0.0, dx=0.0, font='kai'):
    return W.glyphs('g', text, (x + dx, FACE_Y - 0.0004, TH / 2 + dz), (1, 0, 0), (0, 0, 1), h, mat, depth=0.0, font=font)


# where the dots go for 1..9 (in tile units of the face, -1..1)
DOTS = {
    1: [(0, 0, 0.62)],
    2: [(0, 0.45, 0.36), (0, -0.45, 0.36)],
    3: [(-0.48, 0.58, 0.3), (0, 0, 0.3), (0.48, -0.58, 0.3)],
    4: [(-0.42, 0.45, 0.3), (0.42, 0.45, 0.3), (-0.42, -0.45, 0.3), (0.42, -0.45, 0.3)],
    5: [(-0.45, 0.55, 0.27), (0.45, 0.55, 0.27), (0, 0, 0.27), (-0.45, -0.55, 0.27), (0.45, -0.55, 0.27)],
    6: [(-0.42, 0.6, 0.25), (0.42, 0.6, 0.25), (-0.42, 0, 0.25), (0.42, 0, 0.25), (-0.42, -0.6, 0.25), (0.42, -0.6, 0.25)],
    7: [(-0.5, 0.7, 0.2), (0, 0.5, 0.2), (0.5, 0.3, 0.2), (-0.42, -0.15, 0.22), (0.42, -0.15, 0.22), (-0.42, -0.65, 0.22), (0.42, -0.65, 0.22)],
    8: [(-0.42, 0.72, 0.2), (0.42, 0.72, 0.2), (-0.42, 0.24, 0.2), (0.42, 0.24, 0.2), (-0.42, -0.24, 0.2), (0.42, -0.24, 0.2), (-0.42, -0.72, 0.2), (0.42, -0.72, 0.2)],
    9: [(-0.5, 0.62, 0.21), (0, 0.62, 0.21), (0.5, 0.62, 0.21), (-0.5, 0, 0.21), (0, 0, 0.21), (0.5, 0, 0.21), (-0.5, -0.62, 0.21), (0, -0.62, 0.21), (0.5, -0.62, 0.21)],
}
DOT_COL = {1: [red], 2: [green, blue], 3: [blue, red, green], 4: [blue, green, green, blue], 5: [blue, green, red, green, blue],
           6: [green, green, red, red, red, red], 7: [green, green, green, red, red, red, red], 8: [blue] * 8, 9: [blue, blue, blue, red, red, red, green, green, green]}
FW, FH = TW * 0.42, TH * 0.42      # half the face's art area


def dots(n):
    sh = []
    for (u, v, r), col in zip(DOTS[n], DOT_COL[n]):
        R = r * FW * (1.0 if n > 1 else 1.25)
        sh += [('disc', u * FW, v * FH, R, R, col), ('disc', u * FW, v * FH, R * 0.72, R * 0.72, ivory),
               ('disc', u * FW, v * FH, R * 0.5, R * 0.5, col), ('disc', u * FW, v * FH, R * 0.18, R * 0.18, ivory)]
        if n == 1:
            for k in range(12):
                a = 2 * math.pi * k / 12
                sh.append(('disc', u * FW + math.cos(a) * R * 0.86, v * FH + math.sin(a) * R * 0.86, R * 0.08, R * 0.08, green))
    return sh


def stick(u, v, h, col):
    """One bamboo stick: a rounded green stem with a node in the middle and at each end."""
    w = FW * 0.17
    return [('rect', u, v, w, h, col), ('disc', u, v + h / 2, w * 0.6, w * 0.45, col), ('disc', u, v - h / 2, w * 0.6, w * 0.45, col),
            ('rect', u, v, w * 1.25, h * 0.08, col), ('rect', u, v, w * 0.25, h * 0.86, ivory)]


BAMBOO = {
    2: [(0, 0.45), (0, -0.45)],
    3: [(0, 0.45), (-0.4, -0.45), (0.4, -0.45)],
    4: [(-0.35, 0.45), (0.35, 0.45), (-0.35, -0.45), (0.35, -0.45)],
    5: [(-0.5, 0.45), (0.5, 0.45), (0, 0), (-0.5, -0.45), (0.5, -0.45)],
    6: [(-0.5, 0.45), (0, 0.45), (0.5, 0.45), (-0.5, -0.45), (0, -0.45), (0.5, -0.45)],
    7: [(0, 0.66), (-0.5, 0), (0, 0), (0.5, 0), (-0.5, -0.62), (0, -0.62), (0.5, -0.62)],
    8: [(-0.6, 0.45), (-0.2, 0.45), (0.2, 0.45), (0.6, 0.45), (-0.6, -0.45), (-0.2, -0.45), (0.2, -0.45), (0.6, -0.45)],
    9: [(-0.5, 0.62), (0, 0.62), (0.5, 0.62), (-0.5, 0), (0, 0), (0.5, 0), (-0.5, -0.62), (0, -0.62), (0.5, -0.62)],
}


def bamboo(n):
    if n == 1:      # the one of bamboo is the bird (a peacock on its perch)
        sh = [('disc', 0, -FH * 0.1, FW * 0.55, FH * 0.42, green), ('disc', FW * 0.1, FH * 0.38, FW * 0.28, FW * 0.28, green),
              ('disc', FW * 0.18, FH * 0.42, FW * 0.07, FW * 0.07, ivory), ('disc', FW * 0.38, FH * 0.36, FW * 0.12, FW * 0.06, red)]
        for k in range(5):
            a = math.radians(200 + k * 22)
            sh += [('disc', math.cos(a) * FW * 0.8, -FH * 0.2 + math.sin(a) * FH * 0.7, FW * 0.18, FW * 0.18, blue),
                   ('disc', math.cos(a) * FW * 0.8, -FH * 0.2 + math.sin(a) * FH * 0.7, FW * 0.08, FW * 0.08, red)]
        sh += [('rect', 0, -FH * 0.82, FW * 1.4, FH * 0.08, red)]
        return sh
    h = FH * (0.78 if n in (2, 3, 4, 5, 6, 8) else 0.5)
    if n == 2:
        h = FH * 0.8
    sh = []
    for i, (u, v) in enumerate(BAMBOO[n]):
        col = red if (n in (5, 7, 9) and (i == 2 if n == 5 else i == 0 if n == 7 else i in (1, 4, 7))) else green
        if n == 9:
            col = [green, red, blue][i % 3] if False else (red if u == 0 else green)
        sh += stick(u * FW, v * FH, h, col)
    return sh


NUM = '一二三四五六七八九'
kinds = []
for n in range(1, 10):
    kinds.append(('char_%d' % n, 'char', n))
for n in range(1, 10):
    kinds.append(('dot_%d' % n, 'dot', n))
for n in range(1, 10):
    kinds.append(('bam_%d' % n, 'bam', n))
for i, w in enumerate('東南西北'):
    kinds.append(('wind_%s' % 'eswn'[i], 'wind', w))
kinds += [('dragon_red', 'red', '中'), ('dragon_green', 'green', '發'), ('dragon_white', 'white', None)]
for i, f in enumerate('梅蘭菊竹'):
    kinds.append(('flower_%d' % (i + 1), 'flower', (f, i + 1)))
for i, f in enumerate('春夏秋冬'):
    kinds.append(('season_%d' % (i + 1), 'season', (f, i + 1)))

for k, (name, kind, v) in enumerate(kinds):
    x = (k - len(kinds) / 2) * (TW + 0.012)
    obs = tile_body(x)
    if kind == 'char':
        obs.append(glyph(x, NUM[v - 1], TH * 0.36, black, dz=TH * 0.2))
        obs.append(glyph(x, '萬', TH * 0.46, red, dz=-TH * 0.15))
    elif kind == 'dot':
        obs.append(art(x, dots(v)))
    elif kind == 'bam':
        obs.append(art(x, bamboo(v)))
    elif kind == 'wind':
        obs.append(glyph(x, v, TH * 0.66, black))
    elif kind in ('red', 'green'):
        obs.append(glyph(x, v, TH * 0.66, red if kind == 'red' else green))
    elif kind == 'white':
        obs.append(art(x, [('rect', 0, 0, FW * 1.8, FH * 1.8, blue), ('rect', 0, 0, FW * 1.55, FH * 1.55, ivory),
                           ('rect', 0, 0, FW * 1.3, FH * 1.3, blue), ('rect', 0, 0, FW * 1.12, FH * 1.12, ivory)]))
    else:
        ch, num = v
        col = red if kind == 'flower' else blue
        obs.append(art(x, W.flower_flat(-FW * 0.1, -FH * 0.2, FW * 0.75, col, gold) +
                       [('rect', FW * 0.05, -FH * 0.75, FW * 0.12, FH * 0.55, green)]))
        obs.append(glyph(x, ch, TH * 0.32, black, dz=TH * 0.28, dx=-TW * 0.12))
        obs.append(glyph(x, str(num), TH * 0.26, col, dz=TH * 0.3, dx=TW * 0.3, font='sans'))
    K.piece(name, obs)

# a blank stand-in so the model has a body to measure (the game never shows it)
tk.join(tile_body(0) + [], 'mahjong_tiles')
K.finish()
