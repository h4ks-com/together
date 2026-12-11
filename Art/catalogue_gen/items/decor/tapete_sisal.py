import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('tapete_sisal')
M = tk.mat
c = tk.col('item')
random.seed(71)

# A sisal rug from Bahia: a big rectangle of natural sisal fibre in a tight boucle weave (rows of little loops,
# shown as fine alternating bands), the colour pale straw with a few darker fibres, bound all round with a
# wide border of tan cotton tape, sewn with a visible stitch line.
sisal = M('fabric_sisal', '#D7C39A', rough=0.9, paint=0.08, scale=10)
sisal_dk = M('fabric_sisal_shade', '#BFA878', rough=0.9, paint=0.05)
tape = M('fabric_cotton_tape_tan', '#A67C52', rough=0.85, paint=0.05, scale=6)
stitch = M('fabric_stitch', '#E6D4B0', rough=0.6, paint=0.03)

L, Wd = 2.0, 1.4
B = 0.05
parts = [W.bevbox('rug', -L / 2 + B, -Wd / 2 + B, 0.0, L / 2 - B, Wd / 2 - B, 0.008, sisal, bevel=0.001, segs=1)]
sh = []
for j in range(int((Wd - 2 * B) / 0.012)):
    y = -Wd / 2 + B + 0.006 + j * 0.012
    if j % 2 == 0:
        sh.append(('rect', 0, y, L - 2 * B, 0.004, sisal_dk))
for k in range(40):
    sh.append(('rect', random.uniform(-0.8, 0.8), random.uniform(-0.55, 0.55), random.uniform(0.05, 0.2), 0.0015, M('fabric_sisal_dark', '#8E7A52', rough=0.9)))
parts.append(W.flat('weave', (0, 0, 0.0082), (1, 0, 0), (0, 1, 0), sh, c, step=0.0002))
for s in (-1, 1):
    parts.append(W.bevbox('border', -L / 2, s * (Wd / 2 - B / 2) - B / 2, 0.0, L / 2, s * (Wd / 2 - B / 2) + B / 2, 0.01, tape, bevel=0.002, segs=1))
    parts.append(W.bevbox('border', s * (L / 2 - B / 2) - B / 2, -Wd / 2 + B, 0.0, s * (L / 2 - B / 2) + B / 2, Wd / 2 - B, 0.01, tape, bevel=0.002, segs=1))
st = []
for k in range(160):
    x = -L / 2 + 0.03 + k * (L - 0.06) / 159
    for s in (-1, 1):
        st.append(('rect', x, s * (Wd / 2 - B + 0.008), 0.006, 0.0012, stitch))
for k in range(110):
    y = -Wd / 2 + 0.03 + k * (Wd - 0.06) / 109
    for s in (-1, 1):
        st.append(('rect', s * (L / 2 - B + 0.008), y, 0.0012, 0.006, stitch))
parts.append(W.flat('stitching', (0, 0, 0.0102), (1, 0, 0), (0, 1, 0), st, c))
tk.join(parts, 'tapete_sisal')
K.finish()
