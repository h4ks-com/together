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


def toothed(k, at, r, half, m, teeth=20, spokes=5, rim=0.16, hub=0.2):
    """A gear on the y axis: a rim with square-cut teeth, spokes and a hub."""
    x, y, z = at
    ob = [k.tk.lathe('gear', [(r * (1 - rim), -half), (r * 0.93, -half), (r * 0.93, half), (r * (1 - rim), half), (r * (1 - rim), -half)], at, m, k.c, segs=teeth * 2, axis='y', resample=0), k.disc(at, r * hub, half * 1.5, m, segs=18)]
    for i in range(teeth):
        a = i * 2 * math.pi / teeth; p = (x + math.cos(a) * r * 0.97, y, z + math.sin(a) * r * 0.97); w = math.pi * r / teeth * 0.46
        b = k.tk.box('tooth', p[0] - r * 0.07, y - half, p[2] - w, p[0] + r * 0.07, y + half, p[2] + w, m, k.c, bevel=0.0012, segs=1); k.tk.rot(b, ry=-math.degrees(a), pivot=p); ob.append(b)
    for i in range(spokes):
        a = i * 2 * math.pi / spokes + 0.2; d = V((math.cos(a), 0, math.sin(a)))
        ob.append(K.sweep('web', [V(at) + d * r * hub * 0.8, V(at) + d * r * 0.5, V(at) + d * r * (1 - rim * 0.8)], [r * 0.1, r * 0.06, r * 0.1], [half * 0.7] * 3, m, k.c, n=10, side=(-d.z, 0, d.x)))
    return ob


# A folding fan of ribs and cloth, modelled shut. The game opens it (Ride.Fly.cs reads each point back as: how far round
# the fan, how far out, how far off it), so the two must agree: ribs FAN_STEP degrees apart and FAN_GAP metres one above the other.
FAN_STEP, FAN_GAP = 3.0, 0.02


def fan(k, name, root, D, S, N, lens, mats, r0=0.2, rib=0.0085, per=8, out=12, pleat=0.02):
    import flykit as F
    D, S, N, root = V(D).normalized(), V(S).normalized(), V(N).normalized(), V(root); n = len(lens); mid = (n - 1) / 2
    def at(u, r, off):
        a = math.radians((u - mid) * FAN_STEP)
        return root + (D * math.cos(a) + S * math.sin(a)) * r + N * ((u - mid) * FAN_GAP + off)
    def edge(u):
        i = min(int(u), n - 2); q = u - i
        return (lens[i] * (1 - q) + lens[i + 1] * q) * (1 - 0.12 * 4 * q * (1 - q)) - 0.02
    us = [i / per for i in range((n - 1) * per + 1)]
    def puff(u, r): i = min(int(u), n - 2); return (1 if i % 2 else -1) * pleat * math.sin(math.pi * (u - i)) * (r / max(lens))
    ts = [0.0, 0.1, 0.2, 0.32, 0.44, 0.56, 0.68, 0.78, 0.87, 0.94, 0.965, 1.0]
    rows = []
    for t in ts:
        row = []
        for s, seq in ((1, us), (-1, list(reversed(us)))):
            for u in seq: r = r0 + (edge(u) - r0) * t; row.append(at(u, r, puff(u, r) + s * 0.0016))
        rows.append(row)
    m = len(us)
    def which(i, j):
        if i >= len(ts) - 3: return 2                       # the hem, bound in another cloth
        jj = j if j < m - 1 else (2 * m - 2 - j); return (max(0, min(m - 2, jj)) // per) % 2
    a, b, c = rows[0][0], rows[0][1], rows[1][0]
    top = (c - a).cross(b - a).dot(N)                          # (which way the quads of the upper side face)
    ob = [F.sheet('cloth', rows, mats, c=k.c, mat_of=which, loop=True, flip=top < 0)]
    for i, L in enumerate(lens):
        pts = [at(i, 0.03 + (L - 0.03) * q / 10, 0) for q in range(11)]
        ob.append(k.tk.tube_path('rib', pts, [rib * (1.15 - 0.55 * q / 10) for q in range(11)], k.chrome, k.c, segs=8))
        ob.append(k.tk.lathe('tip', [(0, -0.013), (0.009, -0.009), (0.013, 0), (0.009, 0.009), (0, 0.013)], tuple(at(i, L, 0)), k.chrome, k.c, segs=10, resample=0))
    K.piece(name, ob, origin=root)


def swallow():
    """The flying bicycle: a long copper bicycle with a seat behind, a basket in front, and wings that fold."""
    k = Maker('bike_swallow', paint='#CB7B5A', tyre='#463B57', trim='#E0AE55', dark='#8A5A34', saddle='#8B4F3C', grip='#8B4F3C', accent='#4F9C96')
    tk, c = k.tk, k.c
    cream = tk.mat('rubber_ride_cream', '#EFE3CB', rough=0.8, paint=0.02); face = tk.mat('paint_ride_dial', '#FBF2DF', rough=0.5, paint=0.0); ink = tk.mat('paint_ride_ink', '#3A2C4E', rough=0.5, paint=0.0)
    c1 = tk.mat('fabric_ride_wing_cream', '#F6E6CB', rough=0.95, paint=0.05, scale=7); c2 = tk.mat('fabric_ride_wing_rose', '#E9A5A4', rough=0.95, paint=0.05, scale=7); hem = tk.mat('fabric_ride_wing_hem', '#4F9C96', rough=0.95, paint=0.04, scale=8)
    cush = tk.mat('fabric_ride_cushion_teal', '#4F9C96', rough=0.95, paint=0.05, scale=8); light = tk.mat('leather_ride_light', '#A7654C', rough=0.55, paint=0.05, scale=12)
    R, t, Rf = 0.35, 0.022, 0.25
    ra, fa, bb = (-1.18, 0, R), (1.08, 0, Rf), (-0.46, 0, 0.29); top, bot = (-0.1, 0, 0.86), (-0.068, 0, 0.72); st = (-0.645, 0, 0.78)
    k.wheel('wheel_b', ra[0], R, t, spokes=36, wall=cream, cog=True); k.wheel('wheel_f', fa[0], Rf, t, spokes=28, wall=cream)
    # frame
    k.rod(bb, st, 0.0165, k.paint, 16); k.tube([(-0.075, 0, 0.75), (-0.18, 0, 0.55), (-0.33, 0, 0.36), (bb[0], 0, bb[2])], 0.0195, k.paint, 18); k.tube([(-0.095, 0, 0.82), (-0.22, 0, 0.66), (-0.4, 0, 0.56), (-0.57, 0, 0.6)], 0.0145, k.paint, 14)
    k.rod((bb[0], -0.04, bb[2]), (bb[0], 0.04, bb[2]), 0.025, k.paint, 20); head(k, top, bot, 0.021); k.collar(st, V(st) - V(bb))
    ax = V(ra); sa = V((-0.605, 0, 0.675))
    for q in (-1, 1):
        e = ax + V((0, q * 0.06, 0))
        k.tube([V(bb) + V((-0.01, q * 0.022, 0)), V(bb).lerp(ax, 0.3) + V((0, q * 0.034, 0)), V(bb).lerp(ax, 0.48) + V((0, q * 0.046, 0)), e], 0.0105, k.paint, 10)
        k.tube([sa + V((0, q * 0.016, 0)), sa.lerp(ax, 0.4) + V((0, q * 0.03, 0)), sa.lerp(ax, 0.55) + V((0, q * 0.046, 0)), e], 0.0085, k.paint, 10)
        tk.box('dropout', ax.x - 0.014, e.y - 0.003, ax.z - 0.014, ax.x + 0.02, e.y + 0.003, ax.z + 0.014, k.paint, c, bevel=0.003, segs=1); k.rod(e, e + V((0, q * 0.016, 0)), 0.012, k.dark, 6)
        # the rails the second seat and the tail stand on, down to the axle behind
        k.tube([(-0.625, q * 0.022, 0.735), (-0.72, q * 0.05, 0.775), (-0.9, q * 0.066, 0.805), (-1.3, q * 0.066, 0.812), (-1.5, q * 0.05, 0.82), (-1.61, q * 0.016, 0.835)], 0.0092, k.paint, 12)
        k.rod((-1.45, q * 0.06, 0.818), e + V((-0.004, q * 0.008, 0)), 0.0062, k.chrome, 8)
        # what carries the wing, and the peg for the second rider's foot
        k.tube([(-1.06, q * 0.066, 0.809), (-1.065, q * 0.16, 0.765), (-1.06, q * 0.3, 0.765)], 0.0085, k.paint, 10, smooth=4)
        k.rod((-1.075, q * 0.295, 0.765), (-1.17, q * 0.078, 0.37), 0.0075, k.paint, 10)
        k.rod((-1.06, q * 0.286, 0.765), (-1.06, q * 0.312, 0.765), 0.026, k.chrome, 20)
        k.rod((-1.18, q * 0.074, 0.35), (-1.0, q * 0.09, 0.34), 0.0075, k.paint, 10); k.rod((-1.0, q * 0.085, 0.34), (-1.0, q * 0.2, 0.34), 0.008, k.chrome, 10)
        k.tk.tube_path('peg', [(-1.0, q * (0.1 + 0.01 * i), 0.34) for i in range(11)], [0.0135 if i % 2 else 0.0115 for i in range(11)], k.rubber, c, segs=12)
        K.mark('peg2_l' if q > 0 else 'peg2_r', (-1.0, q * 0.15, 0.352))
    for x in (-0.95, -1.35): k.rod((x, -0.066, 0.808), (x, 0.066, 0.808), 0.0075, k.paint, 10)
    k.rod((-1.235, -0.066, 0.811), (-1.235, 0.066, 0.811), 0.011, k.paint, 12)
    for p in ((-0.18, 0.0195, 0.552), (-0.3, 0.0195, 0.395), (-0.5, 0.0165, 0.395), (-0.58, 0.0165, 0.61), (-0.8, 0.066, 0.806), (-1.12, 0.075, 0.818), (-1.4, 0.07, 0.824)):
        for q in (-1, 1): tk.lathe('rivet', [(0, 0.004), (0.003, 0.0034), (0.0052, 0.0)], (p[0], q * p[1], p[2]), k.chrome, c, segs=8, axis='y' , resample=0)
    # the long low frame under the basket, to the far wheel
    ht, hb = (0.865, 0, 0.6), (0.91, 0, 0.45)
    k.tube([(-0.068, 0, 0.72), (-0.03, 0, 0.5), (0.02, 0, 0.26), (0.14, 0, 0.2), (0.6, 0, 0.2), (0.76, 0, 0.27), (0.89, 0, 0.5)], 0.0235, k.paint, 18); k.tube([(bb[0], 0, bb[2]), (-0.25, 0, 0.225), (0.0, 0, 0.21), (0.15, 0, 0.205)], 0.0195, k.paint, 16); head(k, ht, hb, 0.021)
    for x in (0.12, 0.45): k.rod((x, -0.2, 0.232), (x, 0.2, 0.232), 0.012, k.paint, 12)
    # the basket: woven willow on a wooden floor, higher behind, rimmed in copper, with a seat for one
    wk = tk.mat('wood_ride_wicker', '#C99A63', rough=0.85, paint=0.08, scale=14); wd = tk.mat('wood_ride_wicker_dark', '#A97B49', rough=0.85, paint=0.08, scale=14); ply = tk.mat('wood_ride_ply', '#D2A672', rough=0.5, paint=0.07, scale=5)
    zb, n = 0.262, 72
    def wall(i, f):
        h = i * 2 * math.pi / n; cc, q = math.cos(h), math.sin(h); m = (abs(cc) ** 6 + abs(q) ** 6) ** (-1 / 6)
        x = 0.385 + cc * m * (0.335 + 0.04 * f); y = q * m * (0.222 + 0.05 * f)
        back = max(0.0, min(1.0, (0.45 - x) / 0.42)); rim = 0.57 + 0.185 * back * back * (3 - 2 * back)
        return V((x, y, zb + (rim - zb) * f))
    for j in range(19):
        f = j / 18; pts = []
        for i in range(n):
            p = wall(i, f); o = V((p.x - 0.385, p.y * 1.4, 0)).normalized() * (0.0034 if (i // 2 + j) % 2 else -0.0034); pts.append(tuple(p + o))
        tk.tube_path('weave', pts, 0.0105, wk if j % 4 else wd, c, segs=6, closed=True)
    for i in range(0, n, 2): tk.tube_path('stake', [tuple(wall(i, f / 4)) for f in range(5)], 0.0042, wd, c, segs=5)
    tk.tube_path('rim', [tuple(wall(i, 1.02)) for i in range(n)], 0.0145, k.paint, c, segs=12, closed=True); tk.tube_path('foot', [tuple(wall(i, 0.0)) for i in range(n)], 0.0125, wd, c, segs=10, closed=True)
    tk.box('floor', 0.06, -0.212, zb - 0.012, 0.71, 0.212, zb + 0.006, ply, c, bevel=0.004, segs=2)
    tk.box('bench', 0.068, -0.225, 0.415, 0.31, 0.225, 0.43, ply, c, bevel=0.003, segs=2); tk.soft('cushion', 0.07, -0.222, 0.43, 0.315, 0.222, 0.485, cush, c, r=0.025, puff=0.012); tk.soft('backrest', 0.048, -0.222, 0.5, 0.092, 0.222, 0.71, cush, c, r=0.02, puff=0.01)
    K.mark('ride', (0.205, 0, 0.485)); K.mark('ride_feet', (0.54, 0, zb + 0.01))
    for q in (-1, 1):                                             # two leather straps holding it to the frame
        for x in (0.2, 0.56): k.tk.box('strap', x - 0.014, q * 0.244 - 0.004, 0.22, x + 0.014, q * 0.244 + 0.004, 0.36, k.saddle_m, c, bevel=0.002, segs=1); k.tk.box('buckle', x - 0.019, q * 0.249 - 0.004, 0.305, x + 0.019, q * 0.249 + 0.004, 0.335, k.chrome, c, bevel=0.003, segs=2)
    # a satchel on the basket's right side, a copper flask on its left
    tk.soft('satchel', 0.27, -0.335, 0.345, 0.5, -0.27, 0.52, k.saddle_m, c, r=0.022, puff=0.008); tk.soft('flap', 0.264, -0.345, 0.425, 0.506, -0.268, 0.53, light, c, r=0.016, puff=0.005)
    for x in (0.325, 0.445): tk.box('clasp', x - 0.009, -0.352, 0.395, x + 0.009, -0.34, 0.445, k.chrome, c, bevel=0.003, segs=2); k.tube([(x, -0.275, 0.525), (x, -0.275, 0.585), (x, -0.25, 0.6)], 0.006, k.saddle_m, 8, smooth=3)
    tk.lathe('flask', [(0, -0.1), (0.032, -0.1), (0.038, -0.092), (0.038, 0.06), (0.03, 0.08), (0.014, 0.088), (0.014, 0.1), (0.019, 0.102), (0.019, 0.118), (0, 0.12)], (0.38, 0.3, 0.43), k.paint, c, segs=24, resample=0)
    for z in (0.375, 0.465): k.tk.arc('band', (0.38, 0.3, z), 0.0385, 0, 360, 0.0035, k.chrome, c, plane='xy', steps=24, segs=6)
    # two saddles, the drive, guards
    k.saddle((-0.685, 0, 0.935), st, wide=0.095, long=0.265, springs=True); k.saddle((-1.24, 0, 0.925), (-1.235, 0, 0.812), wide=0.1, long=0.265, springs=True, mark='seat2')
    k.drive((bb[0], bb[2]), (ra[0], R), ring=0.082, chain=False); k.mudguard(ra[0], R, 12, 172, k.accent); k.tail_light((-1.6, 0, 0.79))
    k.off = V((0, 0, 0))                                        # the bar the second rider holds, behind the first one's saddle
    k.rod((-0.8, 0, 0.792), (-0.8, 0, 0.8), 0.0092, k.chrome, 12)
    for q in (-1, 1): k.tube([(-0.83, q * 0.06, 0.8), (-0.885, q * 0.075, 0.9), (-0.9, q * 0.09, 0.995), (-0.915, q * 0.125, 1.03), (-0.94, q * 0.2, 1.035)], 0.0095, k.chrome, 12)
    k.rod((-0.9, -0.089, 0.993), (-0.9, 0.089, 0.993), 0.0085, k.chrome, 12)
    for q, m in ((1, 'grip2_l'), (-1, 'grip2_r')): k.grips([((-0.915, q * 0.125, 1.03), (-0.942, q * 0.212, 1.035))], marks=(m,), length=0.085)
    # the chains: links the game carries round (front circle, back circle, side)
    def chain(name, a, ra_, b, rb_, y):
        a, b = V((a[0], 0, a[1])), V((b[0], 0, b[1])); d = b - a; L = d.length; a0 = math.atan2(d.z, d.x); off = math.acos((ra_ - rb_) / L)
        run = math.sqrt(L * L - (ra_ - rb_) ** 2); arc_b = 2 * off; arc_a = 2 * math.pi - 2 * off; total = 2 * run + arc_a * ra_ + arc_b * rb_
        def on(s):
            s %= total
            if s < arc_a * ra_: h = a0 + off + s / ra_; return a + V((math.cos(h), 0, math.sin(h))) * ra_, h + math.pi / 2
            s -= arc_a * ra_; h1 = a0 - off
            if s < run: h = h1; p = a + V((math.cos(h), 0, math.sin(h))) * ra_; e = b + V((math.cos(h), 0, math.sin(h))) * rb_; return p.lerp(e, s / run), math.atan2(e.z - p.z, e.x - p.x)
            s -= run
            if s < arc_b * rb_: h = h1 + s / rb_; return b + V((math.cos(h), 0, math.sin(h))) * rb_, h + math.pi / 2
            s -= arc_b * rb_; h = a0 + off; p = b + V((math.cos(h), 0, math.sin(h))) * rb_; e = a + V((math.cos(h), 0, math.sin(h))) * ra_; return p.lerp(e, s / run), math.atan2(e.z - p.z, e.x - p.x)
        cnt = int(round(total / 0.0254)) * 2; ob = []
        for i in range(cnt):
            p, h = on(total * i / cnt); w = 0.0034 if i % 2 else 0.0018
            for q in (-1, 1):
                l = tk.box('link', p.x - 0.0078, y + q * w - 0.0008, p.z - 0.0036, p.x + 0.0078, y + q * w + 0.0008, p.z + 0.0036, k.dark if i % 2 else k.chrome, c); tk.rot(l, ry=-math.degrees(h), pivot=(p.x, y, p.z)); ob.append(l)
        K.piece(name, ob, origin=(a.x, y, a.z)); K.mark(name + '_a', (a.x, y, a.z)); K.mark(name + '_b', (b.x, y, b.z)); print('[swallow]', name, 'links', cnt, 'radii', ra_, rb_, 'length %.4f' % total)
    sh = (-1.06, 0.765)
    chain('chain', (bb[0], bb[2]), 0.082, (ra[0], R), 0.034, -0.048); chain('chain2', (bb[0], bb[2]), 0.07, sh, 0.05, 0.048)
    # the sprocket the wings' chain runs on turns with the pedals; the shaft it drives carries a gear at each wing
    K._PIECES[[p['name'] for p in K._PIECES].index('crank')]['ob'] = tk.join([K._PIECES[[p['name'] for p in K._PIECES].index('crank')]['ob']] + toothed(k, (bb[0], 0.048, bb[2]), 0.071, 0.0028, k.chrome, teeth=24), 'piece_crank')
    K.piece('shaft', [k.rod((sh[0], -0.335, sh[1]), (sh[0], 0.335, sh[1]), 0.0105, k.chrome, 14)] + toothed(k, (sh[0], 0.048, sh[1]), 0.051, 0.0028, k.chrome, teeth=18) + [o for q in (-1, 1) for o in toothed(k, (sh[0], q * 0.327, sh[1]), 0.078, 0.006, k.chrome, teeth=22)], origin=(sh[0], 0, sh[1]))
    for q, tag in ((1, 'l'), (-1, 'r')):
        g = V((sh[0], 0, sh[1])) + V((-0.234, 0, -0.972)).normalized() * 0.1275
        K.piece('gear_' + tag, toothed(k, (g.x, q * 0.327, g.z), 0.0525, 0.006, k.paint, teeth=15) + [k.rod((g.x, q * 0.262, g.z), (g.x, q * 0.338, g.z), 0.0075, k.chrome, 12)], origin=(g.x, q * 0.327, g.z))
    # wings and tail, folded
    a = math.radians(35)
    for q, tag in ((1, 'l'), (-1, 'r')):
        fan(k, 'wing_' + tag, (sh[0], q * 0.39, sh[1]), (-math.cos(a), 0, math.sin(a)), (-math.sin(a), 0, -math.cos(a)), (0, q, 0), [0.95, 1.1, 1.3, 1.5, 1.75], [c1, c2, hem])
        k.rod((sh[0], q * 0.335, sh[1]), (sh[0], q * 0.448, sh[1]), 0.022, k.chrome, 20); k.rod((sh[0], q * 0.446, sh[1]), (sh[0], q * 0.456, sh[1]), 0.013, k.paint, 6)
    a = math.radians(22)
    fan(k, 'tail', (-1.63, 0, 0.85), (-math.cos(a), 0, math.sin(a)), (0, 1, 0), (math.sin(a), 0, math.cos(a)), [0.82, 0.68, 0.56, 0.68, 0.82], [c2, c1, hem], r0=0.14, rib=0.0065, per=6)
    k.rod((-1.63, 0, 0.795), (-1.63, 0, 0.905), 0.018, k.chrome, 18)
    # the stand, far fork, bars, and the height gauge between them
    K.piece('stand', [k.tube([(0.2, 0.17, 0.2), (0.17, 0.19, 0.02), (0.1, 0.19, 0.012), (0.1, -0.19, 0.012), (0.17, -0.19, 0.02), (0.2, -0.17, 0.2)], 0.011, k.dark, 10, smooth=4)], origin=(0.2, 0, 0.2))
    K.piece('fork', k.fork((0.925, 0, 0.44), fa, gap=0.05, rake=0.0, m=k.chrome) + k.mudguard(fa[0], Rf, -20, 150, k.accent) + k.lamp((1.03, 0, 0.6), r=0.045) + [k.rod((0.9, 0, 0.56), (1.0, 0, 0.6), 0.007, k.chrome, 8)], origin=ht); K.mark('head2_top', ht); K.mark('head2_bot', hb)
    k.off = V((-0.08, 0, 0.085)); s = [k.tube([top, (-0.125, 0, 0.965), V((-0.128, 0, 0.965)) + k.off], 0.0125, k.chrome, 14)]
    half = [(-0.125, 0, 0.975), (-0.09, 0.07, 0.995), (-0.14, 0.2, 1.04), (-0.26, 0.272, 1.045), (-0.36, 0.282, 1.03)]
    s.append(bars(k, half)); e = ends((-0.245, 0.27, 1.045), (-0.36, 0.282, 1.03)); s += k.grips(e) + k.levers(e, (0.02, -0.03, -0.04)) + k.bell((-0.11, 0.13, 1.035))
    g = V((-0.165, 0, 1.115)); ga = V((-0.8, 0, 0.6)).normalized(); rt = V((0, -1, 0)); gu = rt.cross(-ga).normalized(); gu = gu if gu.z > 0 else -gu      # it faces the rider
    s += [k.rod(g - ga * 0.03, g, 0.05, k.chrome, 32), k.rod(g - ga * 0.001, g + ga * 0.003, 0.0445, face, 32), k.rod(g - ga * 0.06, g - ga * 0.028, 0.015, k.chrome, 14)]
    s.append(tk.tube_path('bezel', [tuple(g + ga * 0.004 + (rt * math.cos(i * math.pi / 16) + gu * math.sin(i * math.pi / 16)) * 0.0475) for i in range(32)], 0.0055, k.chrome, c, segs=8, closed=True))
    for i in range(11):
        h = math.radians(225 - 27 * i); d = rt * math.cos(h) + gu * math.sin(h); s.append(k.rod(g + ga * 0.004 + d * (0.03 if i % 5 == 0 else 0.034), g + ga * 0.004 + d * 0.04, 0.0014 if i % 5 == 0 else 0.0009, ink if i < 9 else k.red, 5))
    d = rt * math.cos(math.radians(225)) + gu * math.sin(math.radians(225))
    K.piece('needle', [k.rod(g + ga * 0.0075 - d * 0.009, g + ga * 0.0075 + d * 0.034, 0.0016, k.red, 6), k.rod(g + ga * 0.004, g + ga * 0.0105, 0.0045, k.chrome, 12)], origin=tuple(g)); K.mark('dial', tuple(g)); K.mark('dial_out', tuple(g + ga * 0.2))
    k.steer(s, top, bot)


ITEMS = dict(bike_swallow=swallow, bicycle=city, bike_road=road, bike_mountain=mountain, bike_bmx=bmx, bike_kids=kids, bike_tandem=tandem, bike_cargo=cargo, scooter_kick=scooter,
             skateboard=lambda: board('skateboard', 0.8, 0.205, 0.098, 0.027, 0.034, 0.083, (0.05, 0.045), ('#2F6FB0', '#F2B632', '#F4F1E8', '#E4572E')),
             longboard=lambda: board('longboard', 1.04, 0.235, 0.118, 0.035, 0.048, 0.093, (0.012, 0.026), ('#2C7A6B', '#F4E3C1', '#E2703A', '#E9A23B'), taper=0.2, wb=0.68),
             penny_board=lambda: board('penny_board', 0.57, 0.15, 0.095, 0.0295, 0.044, 0.062, (0.012, 0.04), ('#49C5C0', '#FFFFFF', '#F58FB0', '#FFFFFF'), plastic=True, wb=0.62))
want = sys.argv[sys.argv.index('--') + 1]
ITEMS[want]()
K.finish()
