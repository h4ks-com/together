import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('bandeirinhas')
M = tk.mat
c = tk.col('item')
random.seed(73)

# Bandeirinhas for festa junina: a string of little paper flags across a room, three metres long, sagging in a
# gentle curve between two small hooks; each flag a rectangle of coloured tissue paper with a V notch cut in the
# bottom, folded over the string, in the bright mixed colours of the São João festas; each one tilted and fluttering
# a little differently. Hung at the ceiling: the hooks are the top.
cols = ['#E03030', '#F2C230', '#2F6FD0', '#2E9A4A', '#F27A2A', '#8A3AB0', '#E04A8A', '#4AB8D8', '#7AC04A']
mats = [M('fabric_tissue_%d' % i, h, rough=0.7, paint=0.04, scale=6) for i, h in enumerate(cols)]
string = M('fabric_string_white', '#EDE8DC', rough=0.8, paint=0.03)
hook = M('metal_brass', '#B48C3C', rough=0.35, paint=0.05)

L = 3.0
SAG = 0.18
TZ = 0.3
def at(x):
    u = x / (L / 2)
    return TZ - SAG * (1 - u * u)
pts = [(x, 0.0, at(x)) for x in [-L / 2 + i * L / 40 for i in range(41)]]
parts = [tk.tube_path('string', pts, 0.0012, string, c, segs=4)]
for s in (-1, 1):
    parts.append(tk.arc('hook', (s * L / 2, 0.0, TZ + 0.012), 0.012, -90, 200, 0.0022, hook, c, plane='xz', steps=10, segs=4))
FW, FH = 0.12, 0.16
n = 20
for k in range(n):
    x = -L / 2 + 0.1 + k * (L - 0.2) / (n - 1)
    z = at(x)
    slope = math.atan2(at(x + 0.01) - at(x - 0.01), 0.02)
    m = mats[k % len(mats)]
    tilt = random.uniform(-12, 12)
    outline = [(-FW / 2, 0.0), (FW / 2, 0.0), (FW / 2, -FH), (0.0, -FH + 0.04), (-FW / 2, -FH)]
    f = W.slab('flag', outline, (x, 0.0004, z), (math.cos(slope), 0, math.sin(slope)), (-math.sin(slope), 0, math.cos(slope)), 0.0008, m, bev=0.0)
    tk.rot(f, rx=tilt, pivot=(x, 0.0, z))
    parts.append(f)
    parts.append(tk.rod('fold', (x - FW / 2, 0.0, z + 0.002), (x + FW / 2, 0.0, z + 0.002), 0.002, m, c, segs=4))
tk.join(parts, 'bandeirinhas')
K.finish()
