import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('kadka_cabbage')
M = tk.mat
c = tk.col('item')
random.seed(113)

# A kadka: an oak tub of sauerkraut fermenting in the cool corner: coopered staves (each a slightly different
# tone) bound by three iron hoops, tapering a little towards the top, two staves rising as handles with holes;
# inside, the shredded cabbage with carrot pressed under a round wooden board, held down by a big smooth river
# stone (the 'gnet'), a linen cloth tucked round the rim. The board and stone lift off.
oak = [M('wood_oak_stave_%d' % i, h, rough=0.6, paint=0.08, scale=4) for i, h in enumerate(('#8A6440', '#7A5634', '#9A7048'))]
iron = M('metal_iron_hoop', '#3A3634', rough=0.55, paint=0.08, scale=5)
cab = M('plant_sauerkraut', '#E8DFA6', rough=0.6, paint=0.06, scale=8)
carrot = M('plant_carrot_shred', '#E8862A', rough=0.6, paint=0.03)
board = M('wood_press_board', '#C9A06A', rough=0.6, paint=0.06, scale=4)
stone = M('ceramic_river_stone', '#7E7A72', rough=0.5, paint=0.08, scale=6)
linen = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)

R0, R1, H = 0.24, 0.21, 0.5
N = 18
parts = []
for k in range(N):
    a0 = 2 * math.pi * k / N
    a1 = 2 * math.pi * (k + 1) / N - 0.006
    m = oak[k % 3]
    top = H + (0.1 if k in (0, N // 2) else 0.0)
    import bmesh
    bm = bmesh.new()
    vs = []
    for (r, z) in ((R0, 0.0), (R1 + (R0 - R1) * (1 - top / H) if top > H else R1, top)):
        pass
    def P(a, r, z):
        return (math.cos(a) * r, math.sin(a) * r, z)
    rt = R1 - (R0 - R1) * (top - H) / H
    o = [bm.verts.new(P(a0, R0, 0.0)), bm.verts.new(P(a1, R0, 0.0)), bm.verts.new(P(a1, rt, top)), bm.verts.new(P(a0, rt, top))]
    i_ = [bm.verts.new(P(a0, R0 - 0.022, 0.0)), bm.verts.new(P(a1, R0 - 0.022, 0.0)), bm.verts.new(P(a1, rt - 0.022, top)), bm.verts.new(P(a0, rt - 0.022, top))]
    bm.faces.new(o)
    bm.faces.new(list(reversed(i_)))
    for j in range(4):
        bm.faces.new((o[j], o[(j + 1) % 4], i_[(j + 1) % 4], i_[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    parts.append(W._ob('stave', bm, m))
    if top > H:
        am = (a0 + a1) / 2
        parts.append(tk.lathe('handle_hole', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.026), (0.0, 0.026)], P(am, rt - 0.024, H + 0.05), M('paint_hole_dark', '#1E140C'), c, segs=12, axis='x', resample=0))
        tk.rot(parts[-1], rz=math.degrees(am), pivot=P(am, rt - 0.024, H + 0.05))
parts.append(tk.lathe('bottom', [(0.0, 0.03), (R0 - 0.015, 0.03), (R0 - 0.015, 0.05), (0.0, 0.05)], (0, 0, 0), oak[0], c, segs=N, resample=0))
for z in (0.06, 0.25, 0.44):
    r = R0 - (R0 - R1) * z / H + 0.004
    parts.append(tk.lathe('hoop', [(r - 0.002, -0.018), (r + 0.003, -0.018), (r + 0.003, 0.018), (r - 0.002, 0.018)], (0, 0, z), iron, c, segs=36, resample=0, closed=True))
CZ = H - 0.08
parts.append(W.flat('cabbage', (0, 0, CZ), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, R1 - 0.02, R1 - 0.02, cab)] + [('rect', random.uniform(-0.15, 0.15), random.uniform(-0.15, 0.15), 0.03, 0.003, carrot) for _ in range(40)], c))
for k in range(28):
    a = 2 * math.pi * k / 28
    parts.append(K.sweep('cloth', [(math.cos(a) * (R1 - 0.03), math.sin(a) * (R1 - 0.03), CZ + 0.005), (math.cos(a) * (R1 - 0.02), math.sin(a) * (R1 - 0.02), H + 0.01), (math.cos(a) * (R1 + 0.005), math.sin(a) * (R1 + 0.005), H - 0.03)], [0.05] * 3, [0.002] * 3, linen, c, n=4, resample=2))
press = [tk.lathe('press_board', [(0.0, 0.0), (0.15, 0.0), (0.15, 0.025), (0.0, 0.025)], (0, 0, CZ + 0.003), board, c, segs=32, resample=0)]
press.append(W.bevbox('board_batten', -0.12, -0.02, CZ + 0.028, 0.12, 0.02, CZ + 0.045, board, bevel=0.004, segs=1))
K.piece('press_board', press)
K.piece('stone', [tk.blob('stone', (0.02, 0.0, CZ + 0.1), (0.12, 0.1, 0.07), stone, c, segs=20, rings=12)])
tk.join(parts, 'kadka_cabbage')
K.finish()
