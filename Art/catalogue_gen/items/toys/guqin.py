import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('guqin')
M = tk.mat
c = tk.col('item')

# A guqin on its low table: the long, slender body in black lacquer worn to a faint crackle (duanwen), its top
# gently arched across and along, the head end wider with the bridge (yueshan) in rosewood, two waisted notches
# along each side (the 'Zhongni' shape), the thirteen mother-of-pearl hui dots along the player's side, seven silk
# strings running from the bridge to the dragon's gums at the tail and round under to the two goose feet; the
# tuning tassels hang off the head end. It rests on a low narrow rosewood qin table.
lacq = M('paint_lacquer_black', '#16110F', rough=0.3, paint=0.05, scale=4)
crack = M('paint_lacquer_crackle', '#2E2420', rough=0.35, paint=0.03)
rose = M('wood_rosewood', '#4E2518', rough=0.45, paint=0.05, scale=4)
pearl = M('ceramic_mother_of_pearl', '#EDEBE3', rough=0.15, paint=0.03, scale=5)
silk = M('fabric_silk_string', '#E8DDB8', rough=0.6, paint=0.03)
jade = M('ceramic_jade', '#7FB59A', rough=0.25, paint=0.04, scale=5)
tassel = M('fabric_tassel_blue', '#2E4E7E', rough=0.8, paint=0.04, scale=8)
table = M('wood_qin_table', '#3E1E14', rough=0.45, paint=0.05, scale=4)

L = 1.22
TZ = 0.68       # qin table top
parts = []
# the qin table: a long narrow top on four square legs with a plain apron
parts.append(W.bevbox('table_top', -0.62, -0.2, TZ - 0.035, 0.62, 0.2, TZ, table, bevel=0.006, segs=2))
for sx in (-1, 1):
    for sy in (-1, 1):
        parts.append(W.bevbox('table_leg', sx * 0.57 - 0.022, sy * 0.16 - 0.022, 0.0, sx * 0.57 + 0.022, sy * 0.16 + 0.022, TZ - 0.035, table, bevel=0.004, segs=1))
    parts.append(W.bevbox('stretcher', sx * 0.57 - 0.012, -0.16, 0.08, sx * 0.57 + 0.012, 0.16, 0.11, table, bevel=0.003, segs=1))
for sy in (-1, 1):
    parts.append(W.bevbox('apron', -0.55, sy * 0.17 - 0.01, TZ - 0.09, 0.55, sy * 0.17 + 0.01, TZ - 0.035, table, bevel=0.003, segs=1))
# the qin body: a lofted shell whose width follows the Zhongni outline, arched on top, flat below
def half_w(t):    # t 0 (head, +x end) .. 1 (tail)
    w = 0.1 - 0.03 * t
    if 0.12 < t < 0.18:
        w -= 0.012 * math.sin(math.pi * (t - 0.12) / 0.06)    # neck notch
    if 0.62 < t < 0.7:
        w -= 0.01 * math.sin(math.pi * (t - 0.62) / 0.08)     # waist notch
    if t < 0.03:
        w *= 0.85 + 5 * t
    return w
B = TZ + 0.03   # underside of the qin (it sits on its two goose feet and the bridge foot)
N = 60
NS = 14
import bmesh, bpy
bm = bmesh.new()
rows = []
for i in range(N + 1):
    t = i / N
    x = L / 2 - t * L
    hw = half_w(t)
    th = 0.05 - 0.012 * t
    row = []
    for j in range(NS + 1):
        u = -1 + 2 * j / NS
        y = u * hw
        z = B + 0.008 + th * (1 - 0.55 * u * u) * (0.94 + 0.06 * math.sin(math.pi * t))
        row.append(bm.verts.new((x, y, z)))
    row.append(bm.verts.new((x, hw, B)))
    row.append(bm.verts.new((x, -hw, B)))
    rows.append(row)
for a, b in zip(rows[:-1], rows[1:]):
    for j in range(NS):
        bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    bm.faces.new((a[NS], a[NS + 1], b[NS + 1], b[NS]))        # side +y
    bm.faces.new((a[NS + 1], a[NS + 2], b[NS + 2], b[NS + 1]))  # bottom
    bm.faces.new((a[NS + 2], a[0], b[0], b[NS + 2]))          # side -y
for r in (rows[0], rows[-1]):
    bm.faces.new(r)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
body = W._ob('qin_body', bm, lacq)
mo = body.modifiers.new('bev', 'BEVEL')
mo.width = 0.004
mo.segments = 2
parts.append(body)
def top_z(x, u=0.0):
    t = (L / 2 - x) / L
    th = 0.05 - 0.012 * t
    return B + 0.008 + th * (1 - 0.55 * u * u) * (0.94 + 0.06 * math.sin(math.pi * t))
# crackle: faint short streaks across the top
for k in range(26):
    x = L / 2 - 0.08 - k * 0.042
    parts.append(W.flat('crackle', (x, 0.0, top_z(x) + 0.0006), (0, 1, 0), (1, 0, 0), [('rect', (k % 3 - 1) * 0.02, 0, 0.06 + 0.03 * (k % 2), 0.0012, crack)], c))
# bridge (yueshan) near the head and the dragon gums at the tail
xh = L / 2 - 0.035
parts.append(W.bevbox('yueshan', xh - 0.012, -0.08, top_z(xh) - 0.01, xh + 0.006, 0.08, top_z(xh) + 0.012, rose, bevel=0.003, segs=1))
xt = -L / 2 + 0.03
parts.append(W.bevbox('longyin', xt - 0.006, -0.055, top_z(xt) - 0.01, xt + 0.012, 0.055, top_z(xt) + 0.008, rose, bevel=0.003, segs=1))
# hui: thirteen pearl dots on the player's side (-y), at the harmonic points
for k in range(1, 14):
    f = [1/8, 1/6, 1/5, 1/4, 1/3, 2/5, 1/2, 3/5, 2/3, 3/4, 4/5, 5/6, 7/8][k - 1]
    x = xh - f * (xh - xt)
    u = -0.82
    hw = half_w((L / 2 - x) / L)
    parts.append(W.flat('hui', (x, u * hw, top_z(x, u) + 0.0008), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.0045 if k == 7 else 0.0035, 0.0045 if k == 7 else 0.0035, pearl)], c))
# seven strings, fanning a little from the bridge to the tail
for s in range(7):
    y0 = -0.054 + s * 0.018
    y1 = -0.033 + s * 0.011
    z0 = top_z(xh) + 0.013
    z1 = top_z(xt) + 0.009
    parts.append(tk.rod('string', (xh, y0, z0), (xt, y1, z1), 0.0006 + 0.00012 * (6 - s), silk, c, segs=5))
    # tuning tassels off the head
    parts.append(tk.rod('tassel_cord', (L / 2 - 0.005, y0 * 0.9, B + 0.02), (L / 2 + 0.012, y0 * 0.9, B - 0.06 - 0.004 * s), 0.0016, tassel, c, segs=4))
    parts.append(tk.blob('tassel_bead', (L / 2 + 0.012, y0 * 0.9, B - 0.065 - 0.004 * s), (0.004, 0.004, 0.004), jade, c, segs=6, rings=4))
# goose feet underneath near the tail, and the bridge foot under the head
for y in (-0.03, 0.03):
    parts.append(tk.lathe('goose_foot', [(0.0, 0.0), (0.01, 0.0), (0.008, 0.015), (0.012, 0.03), (0.0, 0.03)], (-L / 2 + 0.3, y, TZ), rose, c, segs=12, resample=2))
parts.append(W.bevbox('head_foot', L / 2 - 0.07, -0.05, TZ, L / 2 - 0.04, 0.05, B + 0.002, rose, bevel=0.002, segs=1))
K.mark('play', (0.0, -0.45, 0.0))
tk.join(parts, 'guqin')
K.finish()
