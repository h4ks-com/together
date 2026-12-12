import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('khokhloma_set')
M = tk.mat
c = tk.col('item')
random.seed(79)

# Khokhloma tableware: a turned wooden bowl and three big spoons in the 'golden' Khokhloma style: black lacquer
# outside painted with the 'travka' (grass) ornament: sweeping red stems curling into tendrils, red berries
# (rowan and strawberries), small gold leaves; the inside all gold. The spoons lie beside the bowl and one rests in
# it; each can be picked up.
black = M('paint_khokhloma_black', '#16110F', rough=0.2, paint=0.04, scale=5)
gold = M('paint_khokhloma_gold', '#D9A83A', rough=0.25, paint=0.05, scale=5)
red = M('paint_khokhloma_red', '#C8202A', rough=0.25, paint=0.03)
green = M('paint_khokhloma_green', '#3A7A2E', rough=0.3, paint=0.03)

prof = [(0.0, 0.0), (0.045, 0.0), (0.05, 0.012), (0.09, 0.04), (0.11, 0.07), (0.115, 0.085)]
bowl = [tk.lathe('bowl', prof + [(0.11, 0.087), (0.105, 0.075), (0.085, 0.045), (0.0, 0.02)], (0, 0, 0), black, c, segs=40, resample=3)]
bowl.append(tk.lathe('bowl_inside', [(0.0, 0.0205), (0.084, 0.0455), (0.104, 0.0755), (0.109, 0.0875)], (0, 0, 0.0005), gold, c, segs=40, resample=2))
bowl.append(tk.lathe('foot', [(0.0, 0.0), (0.045, 0.0), (0.047, 0.012), (0.0, 0.012)], (0, 0, 0), gold, c, segs=32, resample=0))
r_at = W.radius_fn(prof[2:])
for k in range(8):
    a = 2 * math.pi * k / 8
    sh = []
    # a curling red stem with tendrils, berries and gold leaves
    for j in range(8):
        t = j / 7
        sh.append(('disc', -0.03 + 0.06 * t, 0.012 * math.sin(t * 5), 0.004, 0.0025, red))
    sh += [('disc', 0.034, 0.012, 0.006, 0.006, red), ('disc', 0.026, 0.02, 0.005, 0.005, red), ('disc', 0.04, 0.02, 0.005, 0.005, red)]
    sh += [('disc', -0.01, 0.012, 0.008, 0.003, gold), ('disc', 0.005, -0.01, 0.008, 0.003, gold), ('disc', -0.02, -0.008, 0.007, 0.003, green)]
    bowl.append(W.on_turned('travka', r_at, (0, 0, 0), a, 0.055, sh, step=0.0002))
bowl.append(tk.arc('rim', (0, 0, 0.086), 0.1125, 0, 360, 0.002, gold, c, plane='xy', steps=40, segs=4))
K.piece('bowl', bowl)
def spoon(name, base, ang, lie=True, tilt=0):
    ca, sa = math.cos(ang), math.sin(ang)
    out = [tk.blob(name + '_bowl', (base[0], base[1], base[2] + 0.012), (0.03, 0.022, 0.01), black, c, segs=14, rings=8)]
    out.append(W.flat(name + '_gold', (base[0], base[1], base[2] + 0.0215), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.024, 0.017, gold)], c))
    handle = [(base[0] + 0.03, base[1], base[2] + 0.014), (base[0] + 0.09, base[1], base[2] + 0.02), (base[0] + 0.17, base[1], base[2] + 0.022)]
    out.append(tk.tube_path(name + '_handle', handle, [0.007, 0.0055, 0.008], black, c, segs=8))
    for j in range(4):
        out.append(tk.blob(name + '_berry', (base[0] + 0.07 + j * 0.025, base[1], base[2] + 0.027), (0.003, 0.003, 0.0015), red if j % 2 else gold, c, segs=6, rings=4))
    for o in out:
        tk.rot(o, rz=math.degrees(ang), pivot=base)
        if tilt:
            tk.rot(o, ry=tilt, pivot=base)
    return out
for k, (x, y, a) in enumerate(((0.05, -0.15, 0.1), (0.07, -0.19, -0.1), (0.04, 0.15, 0.3))):
    K.piece('spoon_%d' % (k + 1), spoon('spoon', (x, y, 0.0), a))
# the bowl's gold floor and rim: what is served into it shows there
K.mark('floor', (0.0, 0.0, 0.022))
K.mark('rim', (0.104, 0.0, 0.085))
tk.join([W.floor_anchor('anchor', black)], 'khokhloma_set')
K.finish()
