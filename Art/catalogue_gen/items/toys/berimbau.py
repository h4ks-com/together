import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('berimbau')
M = tk.mat
c = tk.col('item')

# A berimbau for capoeira, standing upright against the wall: the verga (a bow of biriba wood, bark stripped,
# polished) bent by a steel wire (arame) tied at the bottom with a leather cap; the cabaça (gourd resonator, cut
# open at the front and painted with stripes of the Brazilian colours) tied near the bottom with a cord loop; and
# hanging from it the baqueta (stick), the caxixi (a little woven basket rattle with a gourd base) and the dobrão
# (the coin or stone pressed against the wire).
wood = M('wood_biriba', '#A9804E', rough=0.45, paint=0.06, scale=4)
wire = M('metal_wire', '#9A9EA2', rough=0.3, paint=0.03)
leather = M('fabric_leather_brown', '#5A3620', rough=0.6, paint=0.06)
gourd = M('wood_cabaca', '#B5843E', rough=0.45, paint=0.06, scale=4)
gourd_in = M('wood_cabaca_inside', '#E2C99A', rough=0.7, paint=0.04)
green = M('paint_brazil_green', '#1E8A3A', rough=0.5, paint=0.03)
yellow = M('paint_brazil_yellow', '#F2C624', rough=0.5, paint=0.03)
blue = M('paint_brazil_blue', '#1E3E8A', rough=0.5, paint=0.03)
cord = M('fabric_cord_natural', '#D8C9A6', rough=0.8, paint=0.04)
straw = M('fabric_straw', '#D6BC82', rough=0.8, paint=0.08, scale=8)
coin = M('metal_copper_coin', '#B5703E', rough=0.35, paint=0.04)

H = 1.5
BOW = 0.08     # how far the middle bows out from the wire
pts = []
for i in range(17):
    t = i / 16
    pts.append((0.0, BOW * math.sin(math.pi * t) * 1.0, 0.0 + t * H))
parts = [tk.tube_path('verga', pts, [0.012 - 0.003 * abs(0.5 - i / 16) for i in range(17)], wood, c, segs=10)]
parts.append(tk.rod('arame', (0.0, -0.0, 0.01), (0.0, -0.0, H - 0.01), 0.0009, wire, c, segs=4))
parts.append(tk.lathe('cap', [(0.0, 0.0), (0.016, 0.0), (0.015, 0.035), (0.0, 0.04)], (0, 0.0, 0.0), leather, c, segs=12, resample=2))
# cabaça tied about 0.25 m up, opening facing the player's belly (-y)
GZ = 0.24
G = (0.0, BOW * math.sin(math.pi * GZ / H) + 0.075, GZ)
parts.append(tk.lathe('cabaca', [(0.0, 0.0), (0.05, 0.004), (0.08, 0.04), (0.085, 0.07), (0.07, 0.11), (0.06, 0.12)], (G[0], G[1] - 0.12, G[2]), gourd, c, segs=28, axis='y', resample=3))
parts.append(W.flat('cabaca_inside', (G[0], G[1] - 0.12 + 0.118, G[2]), (1, 0, 0), (0, 0, 1), [('disc', 0, 0, 0.058, 0.058, gourd_in)], c))
gr = lambda y: 0.085
for k, m in enumerate((green, yellow, blue, yellow, green)):
    yy = G[1] - 0.12 + 0.03 + k * 0.014
    parts.append(tk.arc('stripe', (G[0], yy, G[2]), 0.083, 0, 360, 0.004, m, c, plane='xz', steps=28, segs=4))
parts.append(tk.arc('cord_loop', (0.0, 0.0, GZ), 0.012, 0, 360, 0.002, cord, c, plane='xy', steps=10, segs=4))
parts.append(tk.rod('cord_to_gourd', (0.0, 0.0, GZ), (G[0], G[1] - 0.12, G[2]), 0.002, cord, c, segs=4))
# hanging bits: stick, caxixi, coin, on a cord from the gourd's cord
hx = 0.05
parts.append(tk.rod('hang_cord', (0.0, 0.01, GZ + 0.01), (hx, 0.02, GZ + 0.13), 0.0015, cord, c, segs=4))
st = [tk.rod('baqueta', (hx, 0.02, GZ + 0.13), (hx + 0.01, 0.02, GZ - 0.043), 0.0035, wood, c, segs=6)]
K.piece('baqueta', st)
cx = [tk.lathe('caxixi', [(0.0, 0.0), (0.03, 0.0), (0.032, 0.008), (0.025, 0.05), (0.012, 0.08), (0.0, 0.085)], (hx + 0.04, 0.025, GZ - 0.04), straw, c, segs=16, resample=3, pleats=(14, 0.04))]
cx.append(tk.lathe('caxixi_base', [(0.0, 0.0), (0.031, 0.0), (0.031, 0.008), (0.0, 0.008)], (hx + 0.04, 0.025, GZ - 0.04), gourd, c, segs=16, resample=0))
cx.append(tk.arc('caxixi_handle', (hx + 0.04, 0.025, GZ - 0.04 + 0.09), 0.012, 0, 180, 0.003, straw, c, plane='xz', steps=8, segs=4))
cx.append(tk.rod('caxixi_cord', (hx + 0.04, 0.025, GZ - 0.04 + 0.1), (hx, 0.02, GZ + 0.13), 0.0015, cord, c, segs=4))
K.piece('caxixi', cx)
dc = [tk.lathe('dobrao', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.003), (0.0, 0.003)], (hx - 0.01, 0.02, GZ + 0.08), coin, c, segs=18, axis='y', resample=0)]
K.piece('dobrao', dc)
K.mark('play', (0.0, -0.4, 0.0))
tk.join(parts, 'berimbau')
K.finish()
