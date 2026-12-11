import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('ukhvat_rack')
M = tk.mat
c = tk.col('item')
random.seed(131)

# The stove tools that stand in the corner by the pechka: two ukhvats (long birch poles ending in an iron
# two-horned fork that grips a chugunok under its belly), a kocherga (iron poker with a hooked end), a wooden
# bread peel (lopata) with a broad blade for loaves, and a goose-wing brush; all standing in a simple wooden
# rack fixed to the wall, the poles leaning back against it. Each tool can be taken.
pole = M('wood_birch_pole', '#D2B48A', rough=0.55, paint=0.06, scale=4)
pole_dk = M('wood_pole_worn', '#A8865A', rough=0.55, paint=0.05)
iron = M('metal_forged_iron', '#2E2C2B', rough=0.55, paint=0.08, scale=5)
peel = M('wood_peel_aspen', '#D8BE90', rough=0.6, paint=0.06, scale=4)
scorch = M('wood_scorched', '#4A3220', rough=0.7, paint=0.05)
feather = M('fabric_goose_feather', '#EDE8DC', rough=0.8, paint=0.04, scale=6)
rack = M('wood_pine_old', '#B98A56', rough=0.6, paint=0.08, scale=4)

RZ = 1.1
parts = [W.bevbox('rack_bar', -0.35, 0.0, RZ - 0.04, 0.35, 0.03, RZ + 0.04, rack, bevel=0.006, segs=2)]
for k in range(5):
    x = -0.28 + k * 0.14
    parts.append(W.bevbox('rack_peg', x - 0.01, -0.06, RZ - 0.01, x + 0.01, 0.0, RZ + 0.03, rack, bevel=0.003, segs=1))
parts.append(W.bevbox('floor_rail', -0.35, -0.12, 0.0, 0.35, -0.06, 0.04, rack, bevel=0.006, segs=1))
def tool(x, top_z, name, head):
    lean = (x, 0.02, top_z)
    foot = (x, -0.09, 0.03)
    out = [tk.rod(name + '_pole', foot, lean, 0.016, pole, c, segs=8)]
    out.append(tk.rod(name + '_grip', (x, -0.06, 0.3), (x, -0.03, 0.6), 0.0165, pole_dk, c, segs=8))
    out += head(lean)
    return out
def ukhvat(p):
    x, y, z = p
    out = [tk.lathe('ferrule', [(0.0, 0.0), (0.019, 0.0), (0.019, 0.06), (0.0, 0.06)], (x, y, z - 0.02), iron, c, segs=10, resample=0)]
    out.append(tk.arc('horns', (x, y, z + 0.14), 0.1, 200, 340, 0.008, iron, c, plane='xz', steps=14, segs=6))
    out.append(tk.rod('neck', (x, y, z + 0.04), (x, y, z + 0.1), 0.01, iron, c, segs=6))
    for s in (-1, 1):
        out.append(tk.blob('horn_tip', (x + s * 0.094, y, z + 0.175), (0.01, 0.01, 0.012), iron, c, segs=6, rings=4))
    return out
def kocherga(p):
    x, y, z = p
    return [tk.tube_path('poker', [(x, y, z - 0.02), (x, y, z + 0.25), (x + 0.04, y, z + 0.3), (x + 0.06, y, z + 0.26)], 0.008, iron, c, segs=6)]
def lopata(p):
    x, y, z = p
    out = [W.slab('peel_blade', [(-0.12, 0.0), (0.12, 0.0), (0.14, 0.2), (0.12, 0.3), (-0.12, 0.3), (-0.14, 0.2)], (x, y + 0.006, z), (1, 0, 0), (0, 0, 1), 0.012, peel, bev=0.003)]
    out.append(W.flat('peel_scorch', (x, y - 0.0065, z + 0.2), (1, 0, 0), (0, 0, 1), [('disc', 0.02, 0.0, 0.08, 0.06, scorch), ('disc', -0.05, 0.05, 0.04, 0.03, scorch)], c))
    return out
def krylo(p):
    x, y, z = p
    out = []
    for k in range(14):
        a = math.radians(-50 + k * 7)
        out.append(K.sweep('feather', [(x, y, z), (x + math.sin(a) * 0.12, y - 0.01, z + math.cos(a) * 0.12), (x + math.sin(a) * 0.22, y - 0.02, z + math.cos(a) * 0.22)], [0.004, 0.022, 0.005], [0.001] * 3, feather, c, n=4, resample=2))
    return out
for k, (head, top, name) in enumerate(((ukhvat, 1.45, 'ukhvat_1'), (ukhvat, 1.5, 'ukhvat_2'), (kocherga, 1.35, 'kocherga'), (lopata, 1.3, 'lopata'))):
    x = -0.28 + k * 0.14 + (0.06 if k == 3 else 0)
    if head is lopata:
        top = 1.15
    K.piece(name, tool(x, top, name, head))
br = [tk.rod('brush_handle', (0.3, -0.04, 0.9), (0.3, -0.04, 1.05), 0.01, pole, c, segs=6)] + krylo((0.3, -0.04, 0.88))
for o in br[1:]:
    tk.rot(o, rx=180, pivot=(0.3, -0.04, 0.9))
K.piece('goose_wing', br)
tk.join(parts, 'ukhvat_rack')
K.finish()
