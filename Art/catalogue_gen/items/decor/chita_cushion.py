import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('chita_cushion')
M = tk.mat
c = tk.col('item')
random.seed(53)

# A cushion in chita, the bright cheap cotton of the Northeast: a big flower print (red and pink peonies with
# yellow centres and green leaves on a bold blue ground, the classic 'chitão'), plump and a little squashed, with
# a piped edge in plain red and the corners pulled to soft points.
ground = M('fabric_chita_blue', '#1E4EA8', rough=0.8, paint=0.05, scale=6)
red = M('fabric_chita_red', '#D8262E', rough=0.8, paint=0.04)
pink = M('fabric_chita_pink', '#F07A9A', rough=0.8, paint=0.04)
yel = M('fabric_chita_yellow', '#F6C82A', rough=0.8, paint=0.04)
green = M('fabric_chita_green', '#2E9A4A', rough=0.8, paint=0.04)
white = M('fabric_chita_white', '#F4F0E6', rough=0.8, paint=0.04)
pipe = M('fabric_chita_piping', '#C21F27', rough=0.8, paint=0.04)

S = 0.45
Hh = 0.13
import bmesh
bm = bmesh.new()
N = 20
grid = {}
for i in range(N + 1):
    for j in range(N + 1):
        for side in (1, -1):
            u, v = -1 + 2 * i / N, -1 + 2 * j / N
            # corners pulled out, edges pinched, middle puffed
            x = u * S / 2 * (1 + 0.04 * abs(u * v))
            y = v * S / 2 * (1 + 0.04 * abs(u * v))
            puff = (1 - u * u) ** 0.6 * (1 - v * v) ** 0.6
            z = Hh / 2 + side * (Hh / 2) * puff
            grid[(i, j, side)] = bm.verts.new((x, y, z))
for side in (1, -1):
    for i in range(N):
        for j in range(N):
            vs = [grid[(i, j, side)], grid[(i + 1, j, side)], grid[(i + 1, j + 1, side)], grid[(i, j + 1, side)]]
            bm.faces.new(vs if side > 0 else list(reversed(vs)))
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
cush = W._ob('cushion', bm, ground)
# (no subdivision: 16x16 each side is smooth enough with smooth shading)
parts = [cush]
# piping round the edge
edge = []
for k in range(4 * N):
    t = k / N
    side, f = int(t), t - int(t)
    u, v = [(-1 + 2 * f, -1), (1, -1 + 2 * f), (1 - 2 * f, 1), (-1, 1 - 2 * f)][side]
    edge.append((u * S / 2 * (1 + 0.04 * abs(u * v)), v * S / 2 * (1 + 0.04 * abs(u * v)), Hh / 2))
edge.append(edge[0])
parts.append(tk.tube_path('piping', edge, 0.005, pipe, c, segs=6))
# print: big flowers projected onto the puffed top
def z_at(x, y):
    u, v = max(-1, min(1, 2 * x / S)), max(-1, min(1, 2 * y / S))
    return Hh / 2 + (Hh / 2) * (1 - u * u) ** 0.6 * (1 - v * v) ** 0.6 + 0.0015
for k in range(7):
    x, y = random.uniform(-0.17, 0.17), random.uniform(-0.17, 0.17)
    r = random.uniform(0.04, 0.06)
    m = red if k % 2 else pink
    sh = []
    for j in range(3):
        a = random.uniform(0, 6.28)
        sh.append(('disc', math.cos(a) * r * 1.3, math.sin(a) * r * 1.3, r * 0.9, r * 0.4, green))
    sh += W.flower_flat(0, 0, r, m, yel, n=7, rot=random.random())
    sh += W.flower_flat(0, 0, r * 0.55, white if k % 3 == 0 else m, yel, n=6, rot=random.random())
    parts.append(W.flat('flower', (x, y, z_at(x, y) + 0.004), (1, 0, 0), (0, 1, 0), sh, c, step=0.0006))
for k in range(16):
    x, y = random.uniform(-0.2, 0.2), random.uniform(-0.2, 0.2)
    parts.append(W.flat('dot', (x, y, z_at(x, y) + 0.002), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.006, 0.006, white)], c))
tk.join(parts, 'chita_cushion')
K.finish()
