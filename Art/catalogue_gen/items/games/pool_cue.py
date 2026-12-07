"""Pool cue, 1.47 m: leather tip, white ferrule, maple shaft tapering to a brass joint, a dark forearm with four
inlaid points, a linen wrap, a butt sleeve with rings and a rubber bumper. Lies along x, tip at -x."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('pool_cue')
M = tk.mat
c = tk.col('item')

LEN = 1.47
Z = 0.0145                      # lying on the floor: the axis at the butt's radius
x0 = -LEN / 2

tip = M('fabric_leather_tip', '#3C6FB0', paint=0.05)          # chalked blue
ferrule = M('plastic_ivory', '#F3EEE2', rough=0.35)
maple = M('wood_maple', '#E9CFA4', paint=0.05, scale=6, rough=0.45)
ebony = M('wood_ebony', '#3A2418', paint=0.06, scale=6, rough=0.4)
brass = M('metal_brass', '#D9B36A', rough=0.3)
linen = M('fabric_linen_wrap', '#EDE6D6', paint=0.1, scale=40)
inlay = M('plastic_pearl', '#F4EFE6', rough=0.3)
rubber = M('rubber_black', '#25242A', rough=0.8)


def turn(name, prof, mat, segs=24):
    # prof: (radius, distance from the tip)
    return tk.lathe(name, [(r, x0 + d) for (r, d) in prof], (0, 0, Z), mat, c, segs=segs, axis='x', resample=3)


turn('tip', [(0.0, 0.0), (0.0045, 0.0012), (0.0062, 0.004), (0.0064, 0.011), (0.0, 0.011)], tip)
turn('ferrule', [(0.0, 0.011), (0.0064, 0.011), (0.0066, 0.035), (0.0, 0.035)], ferrule)
turn('shaft', [(0.0, 0.035), (0.0066, 0.035), (0.0072, 0.15), (0.0085, 0.4), (0.0098, 0.62), (0.0106, 0.735), (0.0, 0.735)], maple)
turn('collar', [(0.0, 0.735), (0.0106, 0.735), (0.0112, 0.742), (0.0112, 0.752), (0.0, 0.752)], brass)
turn('joint', [(0.0, 0.752), (0.0114, 0.752), (0.0116, 0.766), (0.0, 0.766)], ebony)
turn('ring', [(0.0, 0.766), (0.0117, 0.766), (0.0117, 0.771), (0.0, 0.771)], brass)
turn('forearm', [(0.0, 0.771), (0.0117, 0.771), (0.0124, 0.9), (0.0129, 1.03), (0.0, 1.03)], ebony, segs=32)
turn('band', [(0.0, 1.03), (0.0131, 1.03), (0.0131, 1.036), (0.0, 1.036)], inlay)
# the wrap: slightly proud, with fine ridges where the linen is wound
wrap = [(0.0, 1.036)]
for k in range(56):
    d = 1.036 + k * (0.26 / 55)
    wrap.append((0.0136 + (0.00025 if k % 2 else 0.0), d))
wrap.append((0.0, 1.296))
tk.lathe('wrap', [(r, x0 + d) for (r, d) in wrap], (0, 0, Z), linen, c, segs=28, axis='x', resample=0)
turn('band2', [(0.0, 1.296), (0.0138, 1.296), (0.0138, 1.302), (0.0, 1.302)], inlay)
turn('butt', [(0.0, 1.302), (0.0139, 1.302), (0.0144, 1.43), (0.0, 1.43)], ebony, segs=32)
turn('rings', [(0.0, 1.43), (0.0145, 1.43), (0.0145, 1.436), (0.0, 1.436)], brass)
turn('cap', [(0.0, 1.436), (0.0145, 1.436), (0.0144, 1.452), (0.0, 1.452)], ebony)
turn('bumper', [(0.0, 1.452), (0.0138, 1.452), (0.0136, 1.466), (0.012, 1.47), (0.0, 1.47)], rubber)

# four long pointed inlays running up the forearm into the shaft wood colour (the classic "points")
for k in range(4):
    a = math.pi / 4 + k * math.pi / 2
    r = 0.0121
    cx = x0 + 0.9
    tk.blob('point', (cx, math.cos(a) * r, Z + math.sin(a) * r), (0.11, 0.0035, 0.0012), maple, c,
            rx=math.degrees(a) - 90, segs=12, rings=6)
    tk.blob('veneer', (cx + 0.01, math.cos(a) * (r + 0.0002), Z + math.sin(a) * (r + 0.0002)), (0.085, 0.0016, 0.0009), inlay, c,
            rx=math.degrees(a) - 90, segs=10, rings=5)

K.finish()
