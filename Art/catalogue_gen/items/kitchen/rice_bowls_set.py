import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('rice_bowls_set')
M = tk.mat
c = tk.col('item')

# A blue-and-white rice set for four on a little tray: four rice bowls (each with a band of cobalt lotus scroll
# and a ring inside the foot), four porcelain spoons, four pairs of lacquered chopsticks on fish-shaped rests, and a
# small covered serving bowl in the middle. Each bowl, spoon and pair of chopsticks can be picked up.
por = M('ceramic_blue_white', '#F2F2EE', rough=0.2, paint=0.03, scale=5)
cobalt = M('paint_cobalt', '#21418F', rough=0.3, paint=0.02)
lacq = M('paint_lacquer_red', '#8E1F1C', rough=0.3, paint=0.04, scale=4)
tip = M('paint_chopstick_tip', '#1E1514', rough=0.4, paint=0.03)
tray = M('wood_bamboo_tray', '#C9A66B', rough=0.5, paint=0.05, scale=5)

parts = [W.bevbox('tray', -0.17, -0.17, 0.0, 0.17, 0.17, 0.012, tray, bevel=0.003, segs=1)]
for s in (-1, 1):
    parts.append(W.bevbox('tray_rim', -0.17, s * 0.17 - 0.006, 0.0, 0.17, s * 0.17 + 0.006, 0.025, tray, bevel=0.003, segs=1))
    parts.append(W.bevbox('tray_rim', s * 0.17 - 0.006, -0.17, 0.0, s * 0.17 + 0.006, 0.17, 0.025, tray, bevel=0.003, segs=1))
Z = 0.012
bp = [(0.0, 0.0), (0.024, 0.0), (0.025, 0.007), (0.03, 0.009), (0.045, 0.025), (0.055, 0.045), (0.058, 0.058), (0.054, 0.058), (0.05, 0.046), (0.04, 0.026), (0.0, 0.014)]
rf = W.radius_fn(bp[:7])
def bowl(x, y, name):
    out = [tk.lathe(name, bp, (x, y, Z), por, c, segs=32, resample=3)]
    for k in range(10):
        a = 2 * math.pi * k / 10
        out.append(W.on_turned('lotus', lambda z: rf(z - Z), (x, y, 0), a, Z + 0.035, [('disc', 0, 0, 0.007, 0.007, cobalt), ('disc', 0.011, 0.003, 0.006, 0.0025, cobalt), ('disc', -0.011, -0.003, 0.006, 0.0025, cobalt)]))
    for z in (Z + 0.012, Z + 0.053):
        out.append(tk.arc('band', (x, y, z), rf(z - Z) + 0.0012, 0, 360, 0.0012, cobalt, c, plane='xy', steps=32, segs=4))
    out.append(W.flat('inner_ring', (x, y, Z + 0.0145), (1, 0, 0), (0, 1, 0), [('ring', 0, 0, 0.018, 0.002, cobalt)], c))
    return out
for k, (x, y) in enumerate(((-0.09, -0.09), (0.09, -0.09), (-0.09, 0.09), (0.09, 0.09))):
    K.piece('bowl_%d' % (k + 1), bowl(x, y, 'bowl'))
    # a pair of chopsticks laid across the bowl's rim, tips towards the middle of the tray
    sx = 1 if x > 0 else -1
    cs = []
    for d in (-0.007, 0.007):
        cx = x + d
        if y < 0:      # thick end out at the tray's edge, tips pointing +y
            cs.append(tk.lathe('chopstick', [(0.0, 0.0), (0.0035, 0.0), (0.0025, 0.16), (0.0, 0.16)], (cx, y - 0.1, Z + 0.06), lacq, c, segs=8, axis='y', resample=0))
            cs.append(tk.lathe('chopstick_tip', [(0.0, 0.0), (0.0025, 0.0), (0.0015, 0.06), (0.0, 0.061)], (cx, y + 0.06, Z + 0.06), tip, c, segs=8, axis='y', resample=0))
        else:          # tips first, pointing -y, thick end at the far edge
            cs.append(tk.lathe('chopstick_tip', [(0.0, 0.0), (0.0015, 0.001), (0.0025, 0.06), (0.0, 0.06)], (cx, y - 0.12, Z + 0.06), tip, c, segs=8, axis='y', resample=0))
            cs.append(tk.lathe('chopstick', [(0.0, 0.0), (0.0025, 0.0), (0.0035, 0.16), (0.0, 0.16)], (cx, y - 0.06, Z + 0.06), lacq, c, segs=8, axis='y', resample=0))
    K.piece('chopsticks_%d' % (k + 1), cs)
    sp = [tk.lathe('spoon', [(0.0, 0.0), (0.012, 0.0), (0.016, 0.006), (0.0, 0.003)], (x + sx * 0.03, y + (0.045 if y < 0 else -0.045), Z), por, c, segs=16, resample=0)]
    sp.append(tk.rod('spoon_handle', (x + sx * 0.03, y + (0.045 if y < 0 else -0.045), Z + 0.006), (x + sx * 0.075, y + (0.045 if y < 0 else -0.045), Z + 0.02), 0.004, por, c, segs=6))
    K.piece('spoon_%d' % (k + 1), sp)
# covered bowl in the middle
cb = [tk.lathe('server', [(0.0, 0.0), (0.03, 0.0), (0.05, 0.02), (0.055, 0.04), (0.0, 0.03)], (0, 0, Z), por, c, segs=32, resample=3)]
cb.append(tk.lathe('server_lid', [(0.0, Z + 0.058), (0.056, Z + 0.04), (0.054, Z + 0.036), (0.04, Z + 0.046), (0.012, Z + 0.06), (0.014, Z + 0.07), (0.0, Z + 0.07)], (0, 0, 0), por, c, segs=32, resample=3))
for k in range(8):
    cb.append(W.on_turned('server_flower', W.radius_fn([(0.03, 0.0), (0.05, 0.02), (0.055, 0.04)]), (0, 0, Z), 2 * math.pi * k / 8, 0.022, W.flower_flat(0, 0, 0.008, cobalt, cobalt, n=5)))
parts += cb
# a meal served onto the set shows in each of the four bowls; something let go over the tray goes in
K.mark('floor', (0.0, 0.0, Z + 0.016))
K.mark('rim', (0.155, 0.0, Z + 0.06))
for k, (x, y) in enumerate(((-0.09, -0.09), (0.09, -0.09), (-0.09, 0.09), (0.09, 0.09))):
    K.mark('cup_%d' % (k + 1), (x, y, Z + 0.0155))
K.mark('cuprim', (-0.09 + 0.05, -0.09, Z + 0.056))
tk.join(parts, 'rice_bowls_set')
K.finish()
