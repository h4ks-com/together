import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('karavai')
M = tk.mat
c = tk.col('item')
random.seed(151)

# A karavai, the welcome bread: a big round domed loaf with a glossy golden-brown egg-washed crust, decorated
# with dough work: a plaited rim round the base, ears of wheat and leaves round the sides, a pair of birds and a
# rose on top, and the little salt cellar sunk into the very top; it sits on an embroidered rushnyk laid on a
# round wooden board. The bread can be taken (and broken).
crust = M('plant_bread_crust', '#B8702E', rough=0.35, paint=0.06, scale=6)
crust_lt = M('plant_bread_gloss', '#D8963E', rough=0.3, paint=0.05)
crust_dk = M('plant_bread_dark', '#8A4A1E', rough=0.4, paint=0.04)
linen = M('fabric_linen_white', '#F1ECE0', rough=0.85, paint=0.04, scale=6)
red = M('fabric_cross_stitch_red', '#B8202A', rough=0.8, paint=0.03)
wood = M('wood_board_oak', '#9A7048', rough=0.5, paint=0.06, scale=4)
salt_m = M('ceramic_salt_cellar', '#F4F2EC', rough=0.2, paint=0.03)
salt = M('paint_salt', '#FBFAF4', rough=0.9, paint=0.03)
cob = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)

parts = [tk.lathe('board', [(0.0, 0.0), (0.2, 0.0), (0.205, 0.015), (0.2, 0.022), (0.0, 0.022)], (0, 0, 0), wood, c, segs=40, resample=0)]
# rushnyk under the bread, ends hanging over the board both sides
parts.append(W.bevbox('rushnyk', -0.2, -0.12, 0.022, 0.2, 0.12, 0.025, linen, bevel=0.001, segs=1))
for s in (-1, 1):
    # the ends slope down off the board onto the table
    end = W.bevbox('rushnyk_end', min(s * 0.2, s * 0.36), -0.12, 0.022, max(s * 0.2, s * 0.36), 0.12, 0.025, linen, bevel=0.001, segs=1)
    tk.rot(end, ry=s * 9, pivot=(s * 0.2, 0, 0.0235))
    parts.append(end)
    sh = []
    for k in range(7):
        y = -0.1 + k * 0.033
        sh += [('disc', 0, y, 0.012, 0.012, red), ('disc', 0, y, 0.006, 0.006, linen)]
    parts.append(W.flat('rushnyk_stitch', (s * 0.17, 0, 0.0255), (1, 0, 0), (0, 1, 0), sh + [('rect', 0.0, 0, 0.004, 0.23, red)], c))
B = 0.025
prof = [(0.0, 0.0), (0.15, 0.0), (0.165, 0.02), (0.165, 0.05), (0.15, 0.09), (0.11, 0.125), (0.05, 0.145), (0.0, 0.15)]
br = [tk.lathe('loaf', prof, (0, 0, B), crust, c, segs=48, resample=4)]
r_at = W.radius_fn([(r, z + B) for r, z in prof])
for k in range(30):
    a = random.uniform(0, 6.28)
    br.append(W.on_turned('gloss', r_at, (0, 0, 0), a, B + random.uniform(0.04, 0.11), [('disc', 0, 0, random.uniform(0.02, 0.04), random.uniform(0.01, 0.02), crust_lt)]))
# plaited rim: two twisted ropes
for s in (0, 1):
    pts = []
    for k in range(73):
        a = 2 * math.pi * k / 72
        r = 0.168 + 0.007 * math.sin(a * 18 + s * math.pi)
        pts.append((math.cos(a) * r, math.sin(a) * r, B + 0.012 + 0.006 * math.cos(a * 18 + s * math.pi)))
    br.append(tk.tube_path('plait', pts, 0.011, crust_lt if s else crust, c, segs=8))
# wheat ears and leaves round the side
for k in range(8):
    a = 2 * math.pi * k / 8
    ca, sa = math.cos(a), math.sin(a)
    r0 = 0.166
    for j in range(5):
        z = B + 0.035 + j * 0.011
        rr = r_at(z) + 0.004
        for t in (-1, 1):
            br.append(tk.blob('grain', (ca * rr - sa * t * 0.006, sa * rr + ca * t * 0.006, z), (0.006, 0.005, 0.008), crust_dk, c, segs=6, rings=4))
    br.append(tk.blob('leaf', (math.cos(a + 0.35) * (r_at(B + 0.06) + 0.003), math.sin(a + 0.35) * (r_at(B + 0.06) + 0.003), B + 0.06), (0.022, 0.006, 0.01), crust_lt, c, segs=8, rings=5))
# birds and a rose on top
for s in (-1, 1):
    bx = s * 0.06
    bz = B + 0.135
    br.append(tk.blob('bird', (bx, 0.02, bz), (0.03, 0.014, 0.012), crust_lt, c, segs=10, rings=6))
    br.append(tk.blob('bird_head', (bx - s * 0.03, 0.02, bz + 0.008), (0.012, 0.011, 0.011), crust_lt, c, segs=8, rings=5))
    br.append(tk.blob('bird_wing', (bx + s * 0.004, 0.032, bz + 0.006), (0.02, 0.008, 0.008), crust_dk, c, segs=8, rings=5))
for k in range(7):
    a = 2 * math.pi * k / 7
    br.append(tk.blob('rose_petal', (math.cos(a) * 0.016, -0.06 + math.sin(a) * 0.016, B + 0.135), (0.014, 0.01, 0.008), crust_lt, c, segs=8, rings=5))
br.append(tk.blob('rose_heart', (0, -0.06, B + 0.142), (0.01, 0.01, 0.009), crust, c, segs=8, rings=5))
K.piece('karavai', br)
# salt cellar on top, centre
sc = [tk.lathe('salt_cellar', [(0.0, 0.0), (0.022, 0.0), (0.026, 0.012), (0.024, 0.022), (0.021, 0.022), (0.0, 0.01)], (0, 0.0, B + 0.146), salt_m, c, segs=20, resample=2)]
sc.append(W.flat('salt', (0, 0, B + 0.165), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.02, 0.02, salt)], c))
sc.append(tk.arc('salt_band', (0, 0, B + 0.164), 0.025, 0, 360, 0.0015, cob, c, plane='xy', steps=20, segs=3))
K.piece('salt_cellar', sc)
tk.join(parts, 'karavai')
K.finish()
