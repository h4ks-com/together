"""Confetti blaster (60 shots, rapid). A chunky two-handed blower: a round fan housing with a vented grille at the back,
a clear dome hopper on top packed with confetti, a wide bell-mouthed barrel ringed with coloured bands, a pistol grip
with a big trigger under the housing, and a carry handle along the top for the other hand. Upright, mouth at -y."""
import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('confetti_blaster')
M = tk.mat
c = tk.col('item')

body = M('plastic_teal', '#6CC7C0', paint=0.04, rough=0.45)
accent = M('plastic_bubblegum', '#F7A8CF', paint=0.04, rough=0.45)
butter = M('plastic_butter', '#F6DE8D', paint=0.04, rough=0.45)
dark = M('rubber_charcoal', '#3A3A44', paint=0.05, rough=0.85)
metal = M('metal_steel', '#A9B0BA', rough=0.3)
glass = M('glass_clear', '#DDEEF5', rough=0.05)
flakes = [M('paper_confetti_%d' % i, h, paint=0.03, rough=0.8) for i, h in enumerate(('#FF6FAE', '#FFD84A', '#4CB7F5', '#9BE15D', '#9B6CF2', '#FF9A3C', '#F4F4F4', '#2EC4B6'))]

ZB = 0.15
# the fan housing: a fat drum lying along y, a grille at the back
YH0, YH1, RH = -0.02, 0.12, 0.062
tk.lathe('housing', [(0.0, YH0 - 0.01), (RH - 0.02, YH0 - 0.012), (RH, YH0 + 0.01), (RH + 0.002, YH1 - 0.02), (RH - 0.006, YH1), (0.0, YH1)],
         (0, 0, ZB), body, c, segs=48, axis='y')
tk.lathe('grille_rim', [(RH - 0.012, YH1), (RH - 0.004, YH1), (RH - 0.004, YH1 + 0.008), (RH - 0.012, YH1 + 0.008)], (0, 0, ZB), accent, c, segs=48, axis='y', resample=0)
for k in range(5):
    r = 0.01 + k * 0.01
    tk.lathe('grille', [(r - 0.0018, YH1 + 0.004), (r + 0.0018, YH1 + 0.004), (r + 0.0018, YH1 + 0.007), (r - 0.0018, YH1 + 0.007)], (0, 0, ZB), metal, c, segs=40, axis='y', resample=0)
for k in range(6):
    b = tk.box('spoke', -0.0015, YH1 + 0.003, 0.0, 0.0015, YH1 + 0.0075, RH - 0.008, metal, c)
    tk.rot(b, ry=k * 60, pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co.z += ZB
tk.lathe('hub', [(0.0, YH1 + 0.012), (0.012, YH1 + 0.012), (0.014, YH1 + 0.004), (0.0, YH1 + 0.004)], (0, 0, ZB), accent, c, segs=24, axis='y', resample=0)
for k in range(3):        # coloured bands round the housing
    y = YH0 + 0.025 + k * 0.035
    tk.lathe('band', [(RH, y - 0.006), (RH + 0.0045, y - 0.006), (RH + 0.0045, y + 0.006), (RH, y + 0.006)], (0, 0, ZB), [accent, butter, accent][k], c, segs=48, axis='y', resample=0)
# the barrel: narrowing from the housing, then a wide bell mouth
tk.lathe('barrel', [(0.0, YH0 - 0.008), (0.04, YH0 - 0.008), (0.026, -0.1), (0.024, -0.25), (0.03, -0.3), (0.05, -0.34), (0.056, -0.35), (0.0, -0.33)],
         (0, 0, ZB), body, c, segs=48, axis='y')
tk.lathe('bell_lip', [(0.05, -0.345), (0.058, -0.347), (0.058, -0.356), (0.05, -0.356)], (0, 0, ZB), butter, c, segs=48, axis='y', resample=0)
for k, y in enumerate((-0.12, -0.17, -0.22)):
    tk.lathe('ring', [(0.0235, y - 0.008), (0.0285, y - 0.008), (0.0285, y + 0.008), (0.0235, y + 0.008)], (0, 0, ZB), [accent, butter, accent][k], c, segs=40, axis='y', resample=0)
# confetti in the bell's mouth
rnd = random.Random(11)
for k in range(24):
    a, r = rnd.uniform(0, 2 * math.pi), rnd.uniform(0.0, 0.042)
    b = tk.box('flake', -0.004, -0.0004, -0.003, 0.004, 0.0004, 0.003, flakes[k % len(flakes)], c)
    tk.rot(b, rx=rnd.uniform(0, 180), ry=rnd.uniform(0, 180), rz=rnd.uniform(0, 180), pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co += __import__('mathutils').Vector((math.cos(a) * r, -0.335 + rnd.uniform(-0.006, 0.004), ZB + math.sin(a) * r))
# the hopper: a clear dome on top of the housing, full of confetti
ZH = ZB + RH + 0.035
tk.lathe('hopper_base', [(0.0, ZB + RH - 0.01), (0.04, ZB + RH - 0.01), (0.045, ZB + RH + 0.004), (0.0, ZB + RH + 0.006)], (0, 0.03, 0), accent, c, segs=40, resample=0)
tk.blob('hopper', (0, 0.03, ZH - 0.004), (0.047, 0.047, 0.04), glass, c, segs=36, rings=18)
for k in range(140):
    for _ in range(50):
        x, y, z = rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), rnd.uniform(-0.034, 0.02)
        if (x / 0.042) ** 2 + (y / 0.042) ** 2 + (z / 0.035) ** 2 < 1:
            break
    b = tk.box('flake', -0.0035, -0.0003, -0.0025, 0.0035, 0.0003, 0.0025, flakes[k % len(flakes)], c)
    tk.rot(b, rx=rnd.uniform(0, 180), ry=rnd.uniform(0, 180), rz=rnd.uniform(0, 180), pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co.x += x
        v.co.y += 0.03 + y
        v.co.z += ZH - 0.004 + z
tk.lathe('hopper_cap', [(0.0, ZH + 0.034), (0.016, ZH + 0.034), (0.017, ZH + 0.042), (0.0, ZH + 0.046)], (0, 0.03, 0), butter, c, segs=24)
# carry handle over the top, from the housing to the barrel, for the front hand
tk.tube_path('handle', [(0, -0.01, ZB + RH - 0.004), (0, -0.04, ZB + RH + 0.04), (0, -0.09, ZB + RH + 0.05), (0, -0.15, ZB + RH + 0.04), (0, -0.17, ZB + 0.03)],
             [0.009, 0.01, 0.011, 0.01, 0.009], body, c, segs=14)
for k in range(5):
    y = -0.07 - k * 0.012
    tk.lathe('handle_grip', [(0.0, y - 0.004), (0.012, y - 0.004), (0.012, y + 0.004), (0.0, y + 0.004)], (0, 0, ZB + RH + 0.05), dark, c, segs=16, axis='y', resample=0)
# pistol grip and trigger under the housing
rake = 0.3
def gy(z):
    return 0.06 + (ZB - RH + 0.01 - z) * rake
tk.loft('grip', [((0, gy(0.0), 0.0), 0.017, 0.022), ((0, gy(0.03), 0.03), 0.0175, 0.021), ((0, gy(ZB - RH + 0.01), ZB - RH + 0.01), 0.02, 0.028)], dark, c, n=28, p=2.8)
tk.blob('grip_end', (0, gy(0.0), 0.0), (0.019, 0.024, 0.007), accent, c, segs=20, rings=10)
tk.tube_path('guard', [(0, 0.045, ZB - RH + 0.004), (0, 0.015, ZB - RH - 0.01), (0, 0.005, 0.03), (0, gy(0.02) - 0.018, 0.015)], 0.0045, butter, c, segs=10)
tk.tube_path('trigger', [(0, 0.03, ZB - RH + 0.002), (0, 0.022, ZB - RH - 0.012), (0, 0.022, 0.05), (0, 0.027, 0.04)], [0.004, 0.0046, 0.0046, 0.004], accent, c, segs=10)

K.mark('grip', (0, gy(0.04), 0.04))
K.mark('fore', (0, -0.09, ZB + RH + 0.05))
K.mark('muzzle', (0, -0.356, ZB))
K.finish()
