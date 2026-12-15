"""The bicycles, boards and scooter:  blender -b --factory-startup -P rides.py -- <id>"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cat_kit as K
from ridekit import Maker, V


def mir(p):
    return (p[0], -p[1], p[2])


def bars(k, half, r=0.0115, m=None):
    """A handlebar from its left half, the points from the middle outwards (the right is its mirror)."""
    half = [tuple(V(p) + k.off) for p in half]
    pts = [mir(p) for p in reversed(half) if abs(p[1]) > 1e-6] + [p for p in half]
    return k.tube(pts, r, m or k.chrome, 12, smooth=6)


def ends(a, b):
    return [(a, b), (mir(a), mir(b))]


def head(k, top, bot, r=0.0195):
    k.rod(bot, top, r, k.paint, 18)
    d = (V(top) - V(bot)).normalized()
    for p in (top, bot):
        k.rod(V(p) - d * 0.006, V(p) + d * 0.006, r * 1.22, k.chrome, 18)


def city():
    k = Maker('bicycle', paint='#8CC9B5', saddle='#7A4F37', grip='#7A4F37')
    cream = k.tk.mat('rubber_ride_cream', '#EFE3CB', rough=0.8, paint=0.02)
    R, t = 0.345, 0.021
    ra, fa, bb = (-0.5, 0, R), (0.58, 0, R), (-0.04, 0, 0.29)
    top, bot = (0.36, 0, 0.83), (0.405, 0, 0.67)
    k.wheel('wheel_b', ra[0], R, t, wall=cream, cog=True); k.wheel('wheel_f', fa[0], R, t, wall=cream)
    st = (-0.235, 0, 0.79)
    k.rod(bb, st, 0.0155, k.paint, 16)
    # the low step-through: two swooping tubes from the head down to the bottom bracket and the seat tube
    k.tube([(0.398, 0, 0.695), (0.27, 0, 0.5), (0.1, 0, 0.33), (bb[0] + 0.01, 0, bb[2])], 0.0175, k.paint, 16)
    k.tube([(0.368, 0, 0.79), (0.24, 0, 0.6), (0.06, 0, 0.45), (-0.12, 0, 0.5)], 0.0135, k.paint, 14)
    k.rod((bb[0], -0.04, bb[2]), (bb[0], 0.04, bb[2]), 0.0235, k.paint, 20)
    head(k, top, bot)
    k.collar(st, V(st) - V(bb))
    k.rear(bb, (-0.2, 0, 0.71), ra)
    k.saddle((-0.265, 0, 0.93), st, wide=0.098, long=0.265, springs=True)
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.082, guard=True)
    k.mudguard(ra[0], R, 8, 190, k.paint); k.rack(-0.76, -0.33, 0.745, (ra[0], R))
    k.tail_light((-0.775, 0, 0.73)); k.stand((-0.16, 0.31))
    s = k.fork((0.412, 0, 0.655), fa, rake=0.012) + k.mudguard(fa[0], R, -28, 150, k.paint)
    k.off = V((-0.1, 0, 0.085)); s.append(k.tube([top, (0.325, 0, 0.96), V((0.335, 0, 0.955)) + k.off], 0.0125, k.chrome, 14))
    half = [(0.34, 0, 0.965), (0.375, 0.07, 0.99), (0.33, 0.2, 1.04), (0.2, 0.275, 1.045), (0.1, 0.285, 1.03)]
    s.append(bars(k, half))
    e = ends((0.22, 0.272, 1.045), (0.1, 0.285, 1.03))
    s += k.grips(e) + k.levers(e, (0.02, -0.03, -0.04)) + k.bell((0.355, 0.13, 1.037)) + k.lamp((0.46, 0, 0.75))
    s.append(k.rod((0.4, 0, 0.72), (0.45, 0, 0.75), 0.005, k.chrome, 8))
    s.append(k.cable([(0.3, 0.235, 1.03), (0.42, 0.14, 0.98), (0.44, 0.03, 0.8), (0.44, 0.03, 0.69)]))
    # the basket: woven willow, flaring towards the rim, hung on the bars and held from below
    wk = k.tk.mat('wood_ride_wicker', '#C99A63', rough=0.85, paint=0.08, scale=14); wd = k.tk.mat('wood_ride_wicker_dark', '#A97B49', rough=0.85, paint=0.08, scale=14)
    cx = 0.6; z0, z1 = 0.82, 1.03
    def rim(z):
        f = (z - z0) / (z1 - z0); a, b, p = 0.1 + 0.03 * f, 0.145 + 0.035 * f, 4
        out = []
        for i in range(40):
            h = i * 2 * math.pi / 40; c, q = math.cos(h), math.sin(h)
            n = (abs(c) ** p + abs(q) ** p) ** (-1 / p)
            out.append((cx + c * n * a, q * n * b, z))
        return out
    for i in range(12):
        z = z0 + (z1 - z0) * i / 11
        ring = [(p[0] + (0.0028 if (j // 2 + i) % 2 else -0.0028) * (1 if p[0] > cx else -1), p[1] + (0.0028 if (j // 2 + i) % 2 else -0.0028) * (1 if p[1] > 0 else -1), p[2]) for j, p in enumerate(rim(z))]
        s.append(k.tk.tube_path('weave', ring, 0.0085, wk if i % 3 else wd, k.c, segs=6, closed=True))
    lo, hi = rim(z0), rim(z1 + 0.008)
    for j in range(0, 40, 2): s.append(k.rod(lo[j], hi[j], 0.0035, wd, 5))
    s.append(k.tk.tube_path('rim', [(p[0], p[1], p[2]) for p in hi], 0.0125, wd, k.c, segs=10, closed=True))
    for y in [i * 0.022 for i in range(-6, 7)]: s.append(k.rod((cx - 0.095, y, z0), (cx + 0.095, y, z0), 0.0065, wk, 6))
    for q in (-1, 1):
        s.append(k.rod((cx, q * 0.06, z0), (fa[0], q * 0.06, R), 0.0035, k.chrome, 6))
        s.append(k.tube([(0.36, q * 0.1, 1.0), (0.42, q * 0.1, 1.02), (0.48, q * 0.1, 1.0)], 0.006, k.saddle_m, 8))
    k.steer(s, top, bot)


def road():
    k = Maker('bike_road', paint='#C8363C', tyre='#26252A', saddle='#222127', grip='#222127', accent='#F3F0E8')
    R, t = 0.335, 0.0125
    ra, fa, bb = (-0.41, 0, R), (0.57, 0, R), (0.0, 0, 0.268)
    top, bot = (0.365, 0, 0.82), (0.402, 0, 0.69); st = (-0.162, 0, 0.79)
    k.wheel('wheel_b', ra[0], R, t, spokes=24, rim=k.dark, cog='gears'); k.wheel('wheel_f', fa[0], R, t, spokes=20, rim=k.dark)
    k.rod(bb, st, 0.0145, k.paint, 16); k.rod((0.395, 0, 0.715), bb, 0.0185, k.paint, 18); k.rod((0.371, 0, 0.798), (-0.155, 0, 0.765), 0.0145, k.paint, 16)
    k.rod(V(bb).lerp(V((0.395, 0, 0.715)), 0.42), V(bb).lerp(V((0.395, 0, 0.715)), 0.72), 0.0189, k.accent, 18)
    k.rod(V(bb).lerp(V(st), 0.55), V(bb).lerp(V(st), 0.72), 0.0149, k.accent, 16)
    k.rod((0, -0.036, bb[2]), (0, 0.036, bb[2]), 0.0225, k.paint, 20); head(k, top, bot, 0.0185); k.collar(st, V(st) - V(bb))
    k.rear(bb, (-0.15, 0, 0.745), ra, r=0.0082)
    k.saddle((-0.19, 0, 0.918), st, wide=0.066, long=0.275, m=k.rubber)
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.1, arm=0.17, cog=0.04, ring_m=k.dark, toeclip=True)
    # the derailleur hanging below the cogs, and a bottle in its cage
    k.tube([(ra[0], -0.056, R - 0.03), (ra[0] + 0.018, -0.056, R - 0.07), (ra[0] + 0.004, -0.053, R - 0.125)], 0.006, k.dark, 8)
    for z in (R - 0.072, R - 0.122): k.disc((ra[0] + 0.012, -0.05, z), 0.016, 0.0025, k.dark, segs=16)
    d = (V((0.395, 0, 0.715)) - V(bb)).normalized(); n = V((-d.z, 0, d.x)); b0 = V(bb) + d * 0.2 + n * 0.056
    k.rod(b0, b0 + d * 0.15, 0.036, k.accent, 24); k.rod(b0 + d * 0.15, b0 + d * 0.172, 0.029, k.rubber, 20); k.rod(b0 + d * 0.172, b0 + d * 0.196, 0.012, k.rubber, 12)
    for f in (0.02, 0.1): 
        c = b0 + d * f; side = V((0, 1, 0))
        k.tk.tube_path('cage', [c + (n * math.cos(a) + side * math.sin(a)) * 0.0385 for a in [i * math.pi / 10 for i in range(20)]], 0.0022, k.chrome, k.c, segs=6, closed=True)
    s = k.fork((0.408, 0, 0.675), fa, gap=0.04, rake=0.015, r=0.011)
    k.off = V((-0.1, 0, 0.06)); o = k.off; stem = (0.455, 0, 0.872); q0 = V(stem) + o
    s += [k.rod(top, (0.345, 0, 0.895), 0.016, k.dark, 16), k.rod((0.346, 0, 0.888), q0, 0.0145, k.dark, 14), k.rod(q0 - V((0, 0.022, 0)), q0 + V((0, 0.022, 0)), 0.0185, k.dark, 16)]
    half = [(stem[0], 0, stem[2]), (stem[0], 0.16, stem[2]), (0.475, 0.2, stem[2]), (0.545, 0.21, stem[2] - 0.005), (0.572, 0.212, 0.825), (0.54, 0.215, 0.765), (0.45, 0.22, 0.742)]
    s.append(bars(k, half, 0.0118, k.dark))
    for q in (1, -1):      # taped from the bend down to the ends; the brake hoods where the hands rest
        tape = [tuple(p[:3]) for p in k.tk.densify([(a + o.x, q * b, c + o.z) for a, b, c in half[1:]], 6)]
        s.append(k.tk.tube_path('tape', tape, [0.0158 + (0.0012 if i % 2 else 0) for i in range(len(tape))], k.grip_m, k.c, segs=12))
        s.append(K.sweep('hood', [V(p) + o for p in ((0.535, q * 0.21, 0.872), (0.575, q * 0.211, 0.885), (0.607, q * 0.212, 0.905), (0.618, q * 0.212, 0.928))], [0.014, 0.0165, 0.0155, 0.011], [0.015, 0.018, 0.016, 0.011], k.rubber, k.c, n=14, side=(0, 1, 0)))
        s.append(k.tube([V(p) + o for p in ((0.608, q * 0.212, 0.895), (0.628, q * 0.213, 0.85), (0.615, q * 0.215, 0.79))], 0.0052, k.chrome, 8))
        K.mark('grip_l' if q > 0 else 'grip_r', V((0.55, q * 0.211, 0.885)) + o)
    k.steer(s, top, bot)


def mountain():
    k = Maker('bike_mountain', paint='#2F6E8E', accent='#F28C28', saddle='#26252B', grip='#26252B')
    R, t = 0.36, 0.029
    ra, fa, bb = (-0.44, 0, R), (0.7, 0, R), (0, 0, 0.325)
    top, bot = (0.36, 0, 0.9), (0.412, 0, 0.775); st = (-0.172, 0, 0.76)
    k.wheel('wheel_b', ra[0], R, t, knobs=True, rim=k.dark, cog='gears', disc=True); k.wheel('wheel_f', fa[0], R, t, knobs=True, rim=k.dark, disc=True)
    k.rod(bb, st, 0.0175, k.paint, 18); k.tube([(0.402, 0, 0.8), (0.33, 0, 0.71), (0.15, 0, 0.5), (0, 0, bb[2])], 0.0245, k.paint, 18); k.tube([(0.372, 0, 0.872), (0.2, 0, 0.8), (0, 0, 0.735), (-0.16, 0, 0.715)], 0.0185, k.paint, 18)
    k.tube([(0.22, 0.0238, 0.575), (0.28, 0.0238, 0.645), (0.33, 0.0238, 0.705)], 0.005, k.accent, 8); k.tube([(0.22, -0.0238, 0.575), (0.28, -0.0238, 0.645), (0.33, -0.0238, 0.705)], 0.005, k.accent, 8)
    k.rod((0, -0.042, bb[2]), (0, 0.042, bb[2]), 0.027, k.paint, 20); head(k, top, bot, 0.024); k.collar(st, V(st) - V(bb))
    k.rear(bb, (-0.15, 0, 0.7), ra, w=0.064, r=0.0115)
    k.saddle((-0.222, 0, 0.94), st, wide=0.072, long=0.275, m=k.rubber)
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.072, arm=0.17, cog=0.04, ring_m=k.dark)
    k.tube([(ra[0], -0.056, R - 0.03), (ra[0] + 0.022, -0.056, R - 0.075), (ra[0] + 0.03, -0.053, R - 0.135)], 0.0075, k.dark, 8)
    k.stand((-0.2, 0.345), 0.31)
    s = k.fork((0.432, 0, 0.765), fa, gap=0.062, susp=True, m=k.dark)
    br = [(0.585 + math.cos(a) * 0.0, math.cos(a) * 0.062, 0.6 + math.sin(a) * 0.055) for a in [i * math.pi / 10 for i in range(11)]]
    k.off = V((-0.075, 0, 0.065)); stem = (0.415, 0, 0.955); q0 = V(stem) + k.off
    s += [k.rod(top, (0.335, 0, 0.985), 0.0185, k.dark, 16), k.rod((0.334, 0, 0.975), q0, 0.0175, k.dark, 14), k.rod(q0 - V((0, 0.026, 0)), q0 + V((0, 0.026, 0)), 0.0205, k.dark, 16)]
    half = [(stem[0], 0, stem[2]), (stem[0], 0.06, stem[2]), (0.405, 0.15, 0.975), (0.385, 0.26, 0.98), (0.36, 0.375, 0.982)]
    s.append(bars(k, half, 0.0125, k.dark)); e = ends((0.385, 0.26, 0.98), (0.36, 0.375, 0.982))
    s += k.grips(e, m=k.rubber, r=0.0175, length=0.125) + k.levers(e, (0.045, 0, -0.03))
    s += [k.cable([(0.4, 0.2, 0.975), (0.5, 0.1, 0.93), (0.53, 0.07, 0.75), (0.66, 0.085, 0.42)]), k.cable([(0.4, -0.2, 0.975), (0.49, -0.08, 0.94), (0.46, -0.03, 0.83), (0.42, -0.024, 0.77)])]
    k.steer(s, top, bot)


def bmx():
    k = Maker('bike_bmx', paint='#F2C230', saddle='#2A292F', grip='#D8473F', accent='#2A292F')
    R, t = 0.255, 0.027
    ra, fa, bb = (-0.36, 0, R), (0.57, 0, R), (0, 0, 0.29)
    top, bot = (0.33, 0, 0.63), (0.366, 0, 0.52); st = (-0.105, 0, 0.535)
    k.wheel('wheel_b', ra[0], R, t, spokes=36, rim=k.accent, cog=True); k.wheel('wheel_f', fa[0], R, t, spokes=36, rim=k.accent)
    k.rod(bb, st, 0.0155, k.paint, 16); k.rod((0.36, 0, 0.54), bb, 0.0195, k.paint, 18); k.rod((0.336, 0, 0.61), (-0.097, 0, 0.508), 0.0165, k.paint, 16)
    k.tk.box('gusset', 0.28, -0.004, 0.535, 0.345, 0.004, 0.6, k.paint, k.c, bevel=0.002, segs=1)
    k.rod((0, -0.04, bb[2]), (0, 0.04, bb[2]), 0.025, k.paint, 20); head(k, top, bot, 0.021); k.collar(st, V(st) - V(bb))
    k.rear(bb, (-0.098, 0, 0.5), ra, r=0.0105)
    k.saddle((-0.135, 0, 0.655), st, wide=0.066, long=0.25, m=k.rubber)
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.07, arm=0.16, cog=0.026, ring_m=k.accent)
    for q in (-1, 1): k.rod((ra[0], q * 0.07, R), (ra[0], q * 0.172, R), 0.0185, k.chrome, 18)      # stunt pegs
    s = k.fork((0.378, 0, 0.505), fa, gap=0.05, rake=0.0, r=0.014)
    for q in (-1, 1): s.append(k.rod((fa[0], q * 0.066, R), (fa[0], q * 0.168, R), 0.0185, k.chrome, 18))
    stem = (0.375, 0, 0.69)
    s += [k.rod(top, (0.318, 0, 0.67), 0.018, k.accent, 16), k.tk.box('stem', 0.3, -0.026, 0.655, 0.392, 0.026, 0.703, k.accent, k.c, bevel=0.008, segs=3)]
    half = [(stem[0], 0, stem[2] + 0.005), (stem[0], 0.055, stem[2] + 0.005), (0.372, 0.12, 0.78), (0.365, 0.185, 0.885), (0.345, 0.26, 0.9), (0.31, 0.355, 0.905)]
    s.append(bars(k, half, 0.0122)); s.append(k.rod((0.368, -0.152, 0.835), (0.368, 0.152, 0.835), 0.0095, k.chrome, 12))
    s.append(k.rod((0.368, -0.07, 0.835), (0.368, 0.07, 0.835), 0.025, k.grip_m, 18))      # the pad on the crossbar
    e = ends((0.345, 0.26, 0.9), (0.31, 0.355, 0.905)); s += k.grips(e, length=0.1, r=0.017, flange=False)
    k.steer(s, top, bot)


def kids():
    k = Maker('bike_kids', paint='#E86A92', tyre='#F4F1EA', saddle='#F4F1EA', grip='#5CB8B2', accent='#5CB8B2')
    R, t = 0.2, 0.022
    ra, fa, bb = (-0.3, 0, R), (0.43, 0, R), (0, 0, 0.205)
    top, bot = (0.275, 0, 0.545), (0.305, 0, 0.45); st = (-0.095, 0, 0.42)
    k.wheel('wheel_b', ra[0], R, t, spokes=16, rim=k.accent, cog=True); k.wheel('wheel_f', fa[0], R, t, spokes=16, rim=k.accent)
    k.rod(bb, st, 0.015, k.paint, 16); k.tube([(0.3, 0, 0.465), (0.19, 0, 0.335), (0.08, 0, 0.24), (0, 0, bb[2])], 0.0205, k.paint, 18); k.tube([(0.283, 0, 0.52), (0.16, 0, 0.4), (0.03, 0, 0.345), (-0.06, 0, 0.35)], 0.0135, k.paint, 14)
    k.rod((0, -0.036, bb[2]), (0, 0.036, bb[2]), 0.0235, k.paint, 20); head(k, top, bot, 0.0195); k.collar(st, V(st) - V(bb))
    k.rear(bb, (-0.08, 0, 0.385), ra, r=0.0085)
    k.saddle((-0.125, 0, 0.53), st, wide=0.078, long=0.215)
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.052, arm=0.095, cog=0.026, guard=True); k.mudguard(ra[0], R, 20, 178, k.accent)
    for q in (-1, 1):      # the stabilisers
        k.tube([(ra[0], q * 0.066, R), (ra[0] - 0.012, q * 0.1, R - 0.02), (ra[0] - 0.02, q * 0.17, 0.09), (ra[0] - 0.02, q * 0.178, 0.058)], 0.0075, k.chrome, 10)
        k.tk.lathe('stab', [(0, -0.017), (0.03, -0.015), (0.051, -0.014), (0.056, -0.008), (0.056, 0.008), (0.051, 0.014), (0.03, 0.015), (0, 0.017)], (ra[0] - 0.02, q * 0.2, 0.057), k.tyre, k.c, segs=28, axis='y', resample=0)
        k.disc((ra[0] - 0.02, q * 0.2, 0.057), 0.028, 0.019, k.accent, segs=20)
    s = k.fork((0.31, 0, 0.435), fa, gap=0.045, rake=0.008, r=0.011) + k.mudguard(fa[0], R, -20, 145, k.accent)
    s.append(k.rod(top, (0.258, 0, 0.632), 0.0125, k.chrome, 14))
    half = [(0.26, 0, 0.638), (0.275, 0.06, 0.65), (0.255, 0.15, 0.705), (0.205, 0.215, 0.715), (0.14, 0.235, 0.71)]
    s.append(bars(k, half, 0.0105)); e = ends((0.215, 0.21, 0.715), (0.14, 0.235, 0.71)); s += k.grips(e, length=0.085, r=0.0155)
    s += k.bell((0.262, 0.12, 0.7))
    cols = [k.paint, k.accent, k.tk.mat('plastic_ride_yellow', '#F7C948', rough=0.4, paint=0)]
    for a, b in e:      # streamers from the bar ends
        d = (V(b) - V(a)).normalized()
        for i in range(12):
            h = i * 2.4; o = V((math.cos(h) * 0.006, math.sin(h) * 0.03 * (0.5 + i / 24), 0)); p0 = V(b) + d * 0.004
            s.append(k.tube([p0, p0 + d * 0.045 + o * 0.7, p0 + d * 0.07 + o * 1.3 - V((0, 0, 0.05)), p0 + d * 0.075 + o * 1.8 - V((0, 0, 0.1 + 0.012 * (i % 4)))], 0.0017, cols[i % 3], 4, smooth=3))
    # a little white basket in front, with a flower
    for z in (0.505, 0.54, 0.575, 0.61):
        f = (z - 0.505) / 0.105; s.append(k.tk.arc('b', (0.395, 0, z), 0.062 + 0.014 * f, 0, 360, 0.0065, k.tyre, k.c, plane='xy', steps=28, segs=6))
    for i in range(14):
        a = i * math.pi / 7; s.append(k.rod((0.395 + math.cos(a) * 0.062, math.sin(a) * 0.062, 0.505), (0.395 + math.cos(a) * 0.077, math.sin(a) * 0.077, 0.612), 0.0042, k.tyre, 6))
    s.append(k.tk.lathe('floor', [(0, -0.004), (0.062, -0.004), (0.062, 0.004), (0, 0.004)], (0.395, 0, 0.505), k.tyre, k.c, segs=28, resample=0)); s.append(k.rod((0.285, 0, 0.5), (0.33, 0, 0.52), 0.008, k.chrome, 8))
    for i in range(6):
        a = i * math.pi / 3; s.append(k.tk.blob('petal', (0.474, math.cos(a) * 0.018, 0.562 + math.sin(a) * 0.018), (0.004, 0.012, 0.012), k.paint, k.c, segs=10, rings=6))
    s.append(k.tk.blob('eye', (0.477, 0, 0.562), (0.005, 0.01, 0.01), cols[2], k.c, segs=10, rings=6))
    k.steer(s, top, bot)


def tandem():
    k = Maker('bike_tandem', paint='#4E7D5B', saddle='#7A4F37', grip='#7A4F37')
    cream = k.tk.mat('rubber_ride_cream', '#EFE3CB', rough=0.8, paint=0.02)
    R, t = 0.34, 0.019
    ra, fa = (-0.88, 0, R), (0.9, 0, R); b1, b2 = (0.32, 0, 0.285), (-0.42, 0, 0.285)
    top, bot = (0.69, 0, 0.83), (0.728, 0, 0.69); s1, s2 = (0.15, 0, 0.79), (-0.585, 0, 0.77)
    k.wheel('wheel_b', ra[0], R, t, spokes=36, wall=cream, cog='gears'); k.wheel('wheel_f', fa[0], R, t, spokes=36, wall=cream)
    for b, s in ((b1, s1), (b2, s2)):
        k.rod(b, s, 0.0155, k.paint, 16); k.rod((b[0], -0.04, b[2]), (b[0], 0.04, b[2]), 0.0245, k.paint, 20); k.collar(s, V(s) - V(b))
    k.rod((0.72, 0, 0.72), b1, 0.0195, k.paint, 18); k.rod((0.696, 0, 0.805), (0.16, 0, 0.76), 0.0155, k.paint, 16)
    k.rod((0.16, 0, 0.76), (-0.575, 0, 0.735), 0.0155, k.paint, 16); k.rod(b1, b2, 0.0215, k.paint, 18); k.rod((0.2, 0, 0.61), b2, 0.0145, k.paint, 16)
    head(k, top, bot); k.rear(b2, (-0.57, 0, 0.725), ra)
    k.saddle((0.115, 0, 0.945), s1, wide=0.086, long=0.27, springs=True); k.saddle((-0.62, 0, 0.93), s2, wide=0.086, long=0.27, springs=True, mark='seat2')
    k.drive((b1[0], b1[2]), (b2[0], b2[2]), ring=0.066, cog=0.066, side=1); k.drive((b2[0], b2[2]), (ra[0], R), ring=0.09, name='crank2', pedal='pedal2')
    k.mudguard(ra[0], R, 8, 190, k.paint); k.rack(-1.14, -0.7, 0.735, (ra[0], R)); k.tail_light((-1.155, 0, 0.72)); k.stand((-0.5, 0.3))
    # the second rider's bars, fixed to the front rider's seat post
    k.off = V((-0.06, 0, 0.08)); k.tube([(0.128, 0, 0.865), (0.06, 0, 0.885), V((0.07, 0, 0.885)) + k.off], 0.0135, k.dark, 12)
    half = [(0.07, 0, 0.885), (0.07, 0.08, 0.893), (0.04, 0.2, 0.95), (-0.06, 0.255, 0.965), (-0.16, 0.262, 0.955)]
    bars(k, half)
    for (a, b), m in zip(ends((-0.05, 0.252, 0.966), (-0.16, 0.262, 0.955)), ('grip2_l', 'grip2_r')): k.grips([(a, b)], marks=(m,))
    s = k.fork((0.734, 0, 0.675), fa, rake=0.012) + k.mudguard(fa[0], R, -28, 150, k.paint)
    k.off = V((-0.1, 0, 0.085)); s.append(k.tube([top, (0.66, 0, 0.93), V((0.668, 0, 0.92)) + k.off], 0.0125, k.chrome, 14))
    half = [(0.672, 0, 0.93), (0.7, 0.07, 0.95), (0.66, 0.19, 1.0), (0.55, 0.262, 1.01), (0.45, 0.275, 1.0)]
    s.append(bars(k, half)); e = ends((0.565, 0.258, 1.01), (0.45, 0.275, 1.0)); s += k.grips(e) + k.levers(e, (0.02, -0.03, -0.04)) + k.bell((0.685, 0.12, 0.995)) + k.lamp((0.79, 0, 0.76))
    s.append(k.rod((0.725, 0, 0.73), (0.775, 0, 0.758), 0.005, k.chrome, 8))
    k.steer(s, top, bot)


def cargo():
    k = Maker('bike_cargo', paint='#2E4A6B', saddle='#7A4F37', grip='#7A4F37', accent='#E9DCC3')
    tk, c = k.tk, k.c
    ply = tk.mat('wood_ride_ply', '#D2A672', rough=0.5, paint=0.07, scale=5); edge = tk.mat('wood_ride_ply_edge', '#A8794A', rough=0.55, paint=0.07, scale=8); cush = tk.mat('fabric_ride_cushion', '#C9574A', rough=0.95, paint=0.05, scale=8)
    R, t, Rf = 0.325, 0.023, 0.25
    ra, fa, bb = (-0.92, 0, R), (1.08, 0, Rf), (-0.46, 0, 0.29); top, bot = (-0.1, 0, 0.86), (-0.068, 0, 0.72); st = (-0.645, 0, 0.78)
    k.wheel('wheel_b', ra[0], R, t, spokes=36, cog=True); k.wheel('wheel_f', fa[0], Rf, t, spokes=28)
    k.rod(bb, st, 0.0165, k.paint, 16); k.tube([(-0.075, 0, 0.75), (-0.18, 0, 0.55), (-0.33, 0, 0.36), (bb[0], 0, bb[2])], 0.0195, k.paint, 18); k.tube([(-0.095, 0, 0.82), (-0.22, 0, 0.63), (-0.4, 0, 0.5), (-0.54, 0, 0.52)], 0.0145, k.paint, 14)
    k.rod((bb[0], -0.04, bb[2]), (bb[0], 0.04, bb[2]), 0.025, k.paint, 20); head(k, top, bot, 0.021); k.collar(st, V(st) - V(bb)); k.rear(bb, (-0.61, 0, 0.7), ra)
    # the long low frame under the box, rising to the far wheel's head tube
    ht, hb = (0.865, 0, 0.6), (0.91, 0, 0.45)
    k.tube([(-0.068, 0, 0.72), (-0.03, 0, 0.5), (0.02, 0, 0.26), (0.14, 0, 0.2), (0.6, 0, 0.2), (0.76, 0, 0.27), (0.89, 0, 0.5)], 0.0235, k.paint, 18); k.tube([(bb[0], 0, bb[2]), (-0.25, 0, 0.225), (0.0, 0, 0.21), (0.15, 0, 0.205)], 0.0195, k.paint, 16); head(k, ht, hb, 0.021)
    for x in (0.12, 0.45): k.rod((x, -0.2, 0.232), (x, 0.2, 0.232), 0.012, k.paint, 12)
    # the box: bent plywood sides, higher behind, with rounded trim, a bench cushion and a strap
    x0, x1, zb, w0, w1 = 0.04, 0.78, 0.25, 0.22, 0.27
    tk.box('floor', x0 + 0.01, -w0 + 0.005, zb, x1 - 0.06, w0 - 0.005, zb + 0.015, ply, c, bevel=0.003, segs=2)
    import bpy, bmesh
    def panel(name, pts, n, th, m):
        me = bpy.data.meshes.new(name); bm = bmesh.new(); n = V(n).normalized() * th
        a = [bm.verts.new(V(p)) for p in pts]; b = [bm.verts.new(V(p) + n) for p in pts]
        bm.faces.new(a); bm.faces.new(list(reversed(b)))
        for i in range(len(pts)): j = (i + 1) % len(pts); bm.faces.new((a[i], b[i], b[j], a[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(name, me); c.objects.link(ob); me.materials.append(m)
        bv = ob.modifiers.new('b', 'BEVEL'); bv.width = 0.004; bv.segments = 2; return ob
    for q in (-1, 1):
        side = [(x0, q * w0, zb), (x1 - 0.1, q * w0, zb), (x1, q * w1 * 0.97, 0.56), (x1 - 0.16, q * w1, 0.62), (x0 + 0.2, q * w1, 0.69), (x0 - 0.03, q * w1, 0.75)]
        panel('side', side, (0, q, 0), 0.013, ply)
        rimp = [(x1, q * (w1 * 0.97 + 0.0065), 0.562), (x1 - 0.16, q * (w1 + 0.0065), 0.624), (x0 + 0.2, q * (w1 + 0.0065), 0.694), (x0 - 0.03, q * (w1 + 0.0065), 0.754)]
        k.tube(rimp, 0.0115, edge, 12)
    panel('front', [(x1 - 0.1, -w0, zb), (x1 - 0.1, w0, zb), (x1, w1 * 0.97, 0.56), (x1, -w1 * 0.97, 0.56)], (1, 0, -0.3), 0.013, ply); panel('back', [(x0, -w0, zb), (x0, w0, zb), (x0 - 0.03, w1, 0.75), (x0 - 0.03, -w1, 0.75)], (-1, 0, 0), 0.013, ply)
    k.tube([(x1 + 0.005, -w1 * 0.97, 0.562), (x1 + 0.005, 0, 0.562), (x1 + 0.005, w1 * 0.97, 0.562)], 0.0115, edge, 12); k.tube([(x0 - 0.036, -w1, 0.754), (x0 - 0.036, 0, 0.754), (x0 - 0.036, w1, 0.754)], 0.0115, edge, 12)
    tk.box('bench', x0 + 0.015, -w0 - 0.012, 0.415, x0 + 0.27, w0 + 0.012, 0.43, ply, c, bevel=0.003, segs=2); tk.soft('cushion', x0 + 0.015, -w0 - 0.008, 0.43, x0 + 0.275, w0 + 0.008, 0.485, cush, c, r=0.025, puff=0.012); tk.soft('backrest', x0 + 0.0, -w0 - 0.01, 0.5, x0 + 0.045, w0 + 0.01, 0.715, cush, c, r=0.02, puff=0.01)
    K.mark('ride', (x0 + 0.16, 0, 0.485)); K.mark('ride_feet', (x0 + 0.5, 0, zb + 0.016))
    # a painted stripe along the box
    for q in (-1, 1): k.tube([(x0 - 0.0, q * (w0 + 0.034), 0.4), (0.35, q * (w0 + 0.033), 0.4), (x1 - 0.07, q * (w0 + 0.031), 0.4)], 0.006, k.accent, 8)
    k.saddle((-0.685, 0, 0.935), st, wide=0.095, long=0.265, springs=True); k.drive((bb[0], bb[2]), (ra[0], R), ring=0.082, guard=True); k.mudguard(ra[0], R, 8, 190, k.paint); k.rack(-1.18, -0.75, 0.715, (ra[0], R)); k.tail_light((-1.195, 0, 0.7))
    # the parking stand: a wide U under the box
    st2 = [k.tube([(0.2, 0.17, 0.2), (0.17, 0.19, 0.02), (0.1, 0.19, 0.012), (0.1, -0.19, 0.012), (0.17, -0.19, 0.02), (0.2, -0.17, 0.2)], 0.011, k.dark, 10, smooth=4)]; K.piece('stand', st2, origin=(0.2, 0, 0.2))
    K.piece('fork', k.fork((0.925, 0, 0.42 + 0.02), fa, gap=0.05, rake=0.0) + k.mudguard(fa[0], Rf, -20, 150, k.paint) + k.lamp((1.02, 0, 0.58)) + [k.rod((0.9, 0, 0.56), (1.0, 0, 0.58), 0.006, k.chrome, 8)], origin=ht); K.mark('head2_top', ht); K.mark('head2_bot', hb)
    k.off = V((-0.08, 0, 0.085)); s = [k.tube([top, (-0.125, 0, 0.965), V((-0.128, 0, 0.965)) + k.off], 0.0125, k.chrome, 14)]
    half = [(-0.125, 0, 0.975), (-0.09, 0.07, 0.995), (-0.14, 0.2, 1.04), (-0.26, 0.272, 1.045), (-0.36, 0.282, 1.03)]
    s.append(bars(k, half)); e = ends((-0.245, 0.27, 1.045), (-0.36, 0.282, 1.03)); s += k.grips(e) + k.levers(e, (0.02, -0.03, -0.04)) + k.bell((-0.11, 0.13, 1.035)); k.steer(s, top, bot)


def board(iid, L, W, z, r, wheel_w, half, kick, colours, taper=0.0, plastic=False, wb=0.6, graphic=None):
    k = Maker(iid, paint=colours[0], accent=colours[1]); tk = k.tk
    deck = tk.mat('paint_ride_deck', colours[0], rough=0.4, paint=0.04); ply = tk.mat('wood_ride_maple', '#D9AE78', rough=0.5, paint=0.07, scale=10)
    top = deck if plastic else tk.mat('rubber_ride_griptape', '#35343A', rough=0.98, paint=0.06, scale=60)
    wh = tk.mat('rubber_ride_wheel', colours[2], rough=0.45, paint=0.02)
    path = k.board(L, W, z, deck, top, kick_f=kick[0], kick_b=kick[1], thick=0.012 if plastic else 0.0105, taper=taper, edge=deck if plastic else ply)
    for s, tag in ((1, 'f'), (-1, 'b')): k.truck(tag, s * wb * L / 2, z - 0.0055, r, half, wheel_w, wh, -s)
    if plastic:      # the moulded waffle grip
        for i in range(-9, 10):
            for j in range(-2, 3): tk.box('waffle', i * 0.0235 - 0.0085, j * 0.025 - 0.0095, z + 0.0055, i * 0.0235 + 0.0085, j * 0.025 + 0.0095, z + 0.0082, deck, k.c, bevel=0.001, segs=1)
    else:            # the printed underside: bold stripes and a sun
        zz = z - 0.0068; c1 = k.accent; c2 = tk.mat('paint_ride_print', colours[3], rough=0.45, paint=0.03)
        for i, m in ((-1, c1), (0, c2), (1, c1)): tk.box('stripe', -wb * L / 2 + 0.06, i * 0.026 - 0.009, zz - 0.0006, wb * L / 2 - 0.2, i * 0.026 + 0.009, zz, m, k.c)
        sun = [(0, -0.0012), (W * 0.32, -0.0012), (W * 0.32, 0), (0, 0)]; tk.lathe('sun', sun, (wb * L / 2 - 0.13, 0, zz + 0.0004), c2, k.c, segs=36, resample=0)
        tk.lathe('sun2', [(0, -0.0022), (W * 0.2, -0.0022), (W * 0.2, 0), (0, 0)], (wb * L / 2 - 0.13, 0, zz + 0.0004), c1, k.c, segs=30, resample=0)
    K.mark('foot_f', (wb * L / 2 * 0.72, 0, z + 0.007)); K.mark('foot_b', (-wb * L / 2 * 0.95, 0, z + 0.007))


def scooter():
    k = Maker('scooter_kick', paint='#3FA7A0', accent='#2C2B31', grip='#2C2B31'); tk = k.tk
    wh = tk.mat('rubber_ride_wheel', '#F0EEE8', rough=0.45, paint=0.02); R = 0.1
    ra, fa = (-0.4, 0, R), (0.42, 0, R); top, bot = (0.27, 0, 0.36), (0.305, 0, 0.22)
    for n, x in (('wheel_b', ra[0]), ('wheel_f', fa[0])):
        ob = [tk.lathe('tyre', [(R - 0.02, -0.012), (R - 0.008, -0.0145), (R - 0.001, -0.008), (R, 0), (R - 0.001, 0.008), (R - 0.008, 0.0145), (R - 0.02, 0.012)], (x, 0, R), wh, k.c, segs=48, axis='y', resample=0), k.ring((x, 0, R), R - 0.021, 0.0065, k.paint, 44, 8), k.disc((x, 0, R), 0.02, 0.0175, k.paint, segs=24), k.ring((x, 0.0175, R), 0.011, 0.0025, k.chrome, 20, 5)]
        for i in range(5):
            a = i * 2 * math.pi / 5; d = V((math.cos(a), 0, math.sin(a))); ob.append(K.sweep('arm', [V((x, 0, R)) + d * 0.015, V((x, 0, R)) + d * 0.045, V((x, 0, R)) + d * (R - 0.022)], [0.009, 0.006, 0.008], [0.013, 0.0065, 0.011], k.paint, k.c, n=10, side=(0, 1, 0)))
        K.piece(n, ob, origin=(x, 0, R))
    # the deck: a folded alloy channel with a gripped top, the neck rising to the head tube, the sprung foot brake behind
    n = 15; path = [(-0.31 + 0.5 * i / (n - 1), 0, 0.082) for i in range(n)]
    K.sweep('deck', path, [0.045] + [0.058] * 12 + [0.05, 0.036], [0.0125] * n, k.paint, k.c, n=24, p=5, resample=0, side=(0, 1, 0)); K.sweep('grip', [(p[0] * 0.985, 0, 0.0955) for p in path[1:-2]], [0.048] + [0.05] * 10 + [0.045], [0.0016] * 12, tk.mat('rubber_ride_griptape', '#35343A', rough=0.98, paint=0.06, scale=60), k.c, n=20, p=5, resample=0, side=(0, 1, 0))
    k.tube([(0.16, 0, 0.083), (0.22, 0, 0.1), (0.27, 0, 0.17), (0.293, 0, 0.265)], 0.018, k.paint, 16); head(k, top, bot, 0.0205)
    for q in (-1, 1):
        tk.box('rear', -0.425, q * 0.026 - 0.003, 0.074, -0.29, q * 0.026 + 0.003, 0.108, k.paint, k.c, bevel=0.003, segs=2); k.rod((ra[0], q * 0.029, R), (ra[0], q * 0.036, R), 0.009, k.dark, 6)
    k_ob = K.sweep('brake', [(ra[0] + math.cos(math.radians(a)) * (R + 0.011), 0, R + math.sin(math.radians(a)) * (R + 0.011)) for a in range(25, 146, 12)], [0.022] + [0.025] * 9 + [0.02], [0.0028] * 11, k.chrome, k.c, n=14, p=3, resample=0, side=(0, 1, 0))
    s = k.fork((0.315, 0, 0.2 + 0.01), fa, gap=0.028, m=k.dark, rake=0.0, r=0.0095)
    hb = (0.125, 0, 0.965)
    s += [k.rod(top, (0.2, 0, 0.655), 0.0185, k.paint, 18), k.rod((0.2, 0, 0.655), hb, 0.0142, k.chrome, 16), k.rod((0.204, 0, 0.638), (0.194, 0, 0.68), 0.0225, k.dark, 18), k.rod((0.2, 0.02, 0.658), (0.215, 0.05, 0.64), 0.0055, k.chrome, 8), k.rod((hb[0], -0.03, hb[2]), (hb[0], 0.03, hb[2]), 0.0215, k.dark, 18)]
    half = [(hb[0], 0, hb[2]), (hb[0], 0.1, hb[2]), (hb[0] - 0.006, 0.2, hb[2] + 0.004)]; s.append(bars(k, half)); e = ends(half[1], half[2]); s += k.grips(e, m=k.rubber, length=0.105, r=0.017, flange=False)
    k.steer(s, top, bot); K.mark('foot_f', (0.07, 0, 0.098)); K.mark('foot_b', (-0.17, 0, 0.098))


ITEMS = dict(bicycle=city, bike_road=road, bike_mountain=mountain, bike_bmx=bmx, bike_kids=kids, bike_tandem=tandem, bike_cargo=cargo, scooter_kick=scooter,
             skateboard=lambda: board('skateboard', 0.8, 0.205, 0.098, 0.027, 0.034, 0.083, (0.05, 0.045), ('#2F6FB0', '#F2B632', '#F4F1E8', '#E4572E')),
             longboard=lambda: board('longboard', 1.04, 0.235, 0.118, 0.035, 0.048, 0.093, (0.012, 0.026), ('#2C7A6B', '#F4E3C1', '#E2703A', '#E9A23B'), taper=0.2, wb=0.68),
             penny_board=lambda: board('penny_board', 0.57, 0.15, 0.095, 0.0295, 0.044, 0.062, (0.012, 0.04), ('#49C5C0', '#FFFFFF', '#F58FB0', '#FFFFFF'), plastic=True, wb=0.62))
want = sys.argv[sys.argv.index('--') + 1]
ITEMS[want]()
K.finish()
