"""Bicycles, boards and scooters, modelled so they can be ridden.

Everything points along +x (the front), left is +y, up is z. What moves in the game is a piece of its own:
  wheel_f, wheel_b   pivot on the axle (both wheels of a board's truck together)
  steer              fork, stem and handlebars, pivot on the steering axis (cargo bike: the bars; 'fork' is its far wheel's)
  crank, pedal_l/r   pivot on the bottom bracket / the pedal's own axle (tandem: crank2, pedal2_l/r as well)
  stand              the kickstand, pivot on its bolt
and the rider's places are marks: seat, grip_l, grip_r, head_top, head_bot (the steering axis), foot_f, foot_b (boards),
seat2, grip2_l, grip2_r (the tandem's second rider), ride (the cargo bike's passenger)."""
import math
import cat_kit as K
from mathutils import Vector

V = Vector


class Maker:
    def __init__(self, item_id, paint='#7FB7D9', tyre='#2C2B31', trim='#D3D7DF', dark='#34333B', saddle='#6B4A36', grip='#6B4A36', accent=None):
        self.tk = K.start(item_id)
        M = self.tk.mat
        self.c = self.tk.col('item')
        self.off = V((0, 0, 0))      # how far the bars (and all that is on them) are moved from where they are drawn
        self.paint = M('paint_ride_frame', paint, rough=0.35, paint=0.03)
        self.accent = M('paint_ride_accent', accent or paint, rough=0.35, paint=0.03)
        self.tyre = M('rubber_ride_tyre', tyre, rough=0.85, paint=0.03)
        self.chrome = M('metal_ride_chrome', trim, rough=0.22, paint=0.02)
        self.dark = M('metal_ride_dark', dark, rough=0.4, paint=0.03)
        self.rubber = M('rubber_ride_black', '#2B2A30', rough=0.8, paint=0.02)
        self.saddle_m = M('leather_ride_saddle', saddle, rough=0.55, paint=0.05, scale=12)
        self.grip_m = M('leather_ride_grip', grip, rough=0.6, paint=0.05, scale=14)
        self.red = M('plastic_ride_red', '#C9343A', rough=0.3, paint=0.0)
        self.lens = M('glass_ride_lens', '#F6F1DC', rough=0.1, paint=0.0)

    # ---- small helpers
    def rod(self, a, b, r, m, segs=10):
        return self.tk.rod('rod', a, b, r, m, self.c, segs=segs)

    def tube(self, pts, r, m, segs=10, smooth=5):
        pts = [tuple(p) for p in pts]
        if smooth and len(pts) > 2:
            pts = [tuple(p[:3]) for p in self.tk.densify(pts, smooth)]
        return self.tk.tube_path('tube', pts, r, m, self.c, segs=segs)

    def ring(self, at, radius, r, m, steps=48, segs=8):
        return self.tk.arc('ring', at, radius, 0, 360, r, m, self.c, plane='xz', steps=steps, segs=segs)

    def disc(self, at, r, half, m, hole=0.0, segs=28):
        """A turned disc on the y axis (a hub flange, a chainring's carrier, a wheel)."""
        prof = [(hole, -half), (r * 0.94, -half), (r, -half * 0.6), (r, half * 0.6), (r * 0.94, half), (hole, half)]
        return self.tk.lathe('disc', prof, at, m, self.c, segs=segs, axis='y', resample=0)

    def lug(self, at, d, r, m):
        """The collar where two frame tubes are joined."""
        d = V(d).normalized()
        return self.rod(V(at) - d * 0.018, V(at) + d * 0.018, r, m, 14)

    # ---- wheels
    def wheel(self, name, x, R, t, width=None, spokes=28, knobs=False, wall=None, rim=None, y=0.0, cog=False, disc=False, mag=False):
        """A spoked bicycle wheel: tyre (with sidewalls, and knobs for a mountain bike), a deep rim, crossed spokes
        from both hub flanges, hub, axle nuts and a valve."""
        tk, c = self.tk, self.c
        at = (x, y, R)
        rim_m = rim or self.chrome
        ob = [self.ring(at, R - t, t, self.tyre, 56, 12)]
        if wall:
            for s in (-1, 1):
                ob.append(self.ring((x, y + s * t * 0.62, R), R - t * 1.35, t * 0.5, wall, 56, 8))
        rr = R - t * 2.05
        w = max(t * 0.75, 0.009)
        prof = [(rr + 0.004, -w), (rr - 0.006, -w), (rr - 0.018, -w * 0.45), (rr - 0.018, w * 0.45), (rr - 0.006, w), (rr + 0.004, w)]
        ob.append(tk.lathe('rim', prof, at, rim_m, c, segs=56, axis='y', resample=0))
        hw = 0.032
        if mag:
            for k in range(6):
                a = k * math.pi / 3
                d = V((math.cos(a), 0, math.sin(a)))
                ob.append(K.sweep('mag', [V(at) + d * 0.02, V(at) + d * (rr * 0.5), V(at) + d * (rr - 0.01)], [0.011, 0.008, 0.01], [0.022, 0.012, 0.018], rim_m, c, n=10, side=(0, 1, 0)))
        else:
            for k in range(spokes):
                a = k * 2 * math.pi / spokes
                s = 1 if k % 2 else -1
                h = a + (0.75 if (k // 2) % 2 else -0.75)      # laced across, not straight out
                ob.append(tk.rod('spoke', (x + math.cos(h) * 0.024, y + s * hw, R + math.sin(h) * 0.024), (x + math.cos(a) * (rr - 0.012), y, R + math.sin(a) * (rr - 0.012)), 0.0011, self.chrome, c, segs=4))
        ob.append(tk.lathe('hub', [(0, -0.052), (0.008, -0.052), (0.01, -hw - 0.004), (0.028, -hw), (0.028, -hw + 0.004), (0.013, -0.018), (0.013, 0.018), (0.028, hw - 0.004), (0.028, hw), (0.01, hw + 0.004), (0.008, 0.052), (0, 0.052)], at, self.chrome, c, segs=20, axis='y', resample=0))
        ob.append(self.rod((x, y, R - rr + 0.015), (x, y, R - rr + 0.055), 0.0032, self.dark, 6))      # the valve
        if knobs:
            n = 44
            for k in range(n):
                a = k * 2 * math.pi / n
                d = V((math.cos(a), 0, math.sin(a)))
                for off, size in (((-t * 0.62, t * 0.62), 0.007),) if k % 2 else ((0.0, 0.009),):
                    for oy in (off if isinstance(off, tuple) else (off,)):
                        lift = math.sqrt(max(0, t * t - oy * oy)) - 0.002
                        p = V((x, y + oy, R)) + d * (R - t + lift)
                        b = tk.box('knob', p.x - 0.006, p.y - size, p.z - 0.004, p.x + 0.006, p.y + size, p.z + 0.004, self.tyre, c)
                        tk.rot(b, ry=-math.degrees(a) + 90, pivot=tuple(p))
                        ob.append(b)
        if disc:
            ob.append(self.ring((x, y + 0.043, R), 0.066, 0.0075, self.chrome, 36, 4))
            for k in range(5):
                a = k * 2 * math.pi / 5
                ob.append(self.rod((x, y + 0.043, R), (x + math.cos(a) * 0.062, y + 0.043, R + math.sin(a) * 0.062), 0.004, self.dark, 5))
        if cog:
            for i, r in enumerate((0.044, 0.038, 0.032, 0.027) if cog == 'gears' else (0.034,)):
                ob.append(self.disc((x, y - 0.037 - i * 0.004, R), r, 0.0014, self.dark if i % 2 else self.chrome, segs=24))
        K.piece(name, ob, origin=at)

    # ---- cranks, pedals, chain
    def drive(self, bb, rear, ring=0.085, arm=0.165, cog=0.034, name='crank', pedal='pedal', chain=True, guard=False, ring_m=None, toeclip=False, flat=0.0, side=-1):
        tk, c = self.tk, self.c
        x, z = bb
        y = side * 0.048
        m = ring_m or self.chrome
        ob = [self.ring((x, y, z), ring - 0.004, 0.0035, m, 40, 6), self.ring((x, y, z), ring * 0.62, 0.0028, m, 28, 5)]
        for k in range(36):
            a = k * 2 * math.pi / 36
            ob.append(self.rod((x + math.cos(a) * (ring - 0.002), y, z + math.sin(a) * (ring - 0.002)), (x + math.cos(a) * (ring + 0.005), y, z + math.sin(a) * (ring + 0.005)), 0.0022, m, 4))
        for k in range(5):
            a = k * 2 * math.pi / 5 + 0.3
            ob.append(self.rod((x, y, z), (x + math.cos(a) * ring * 0.93, y, z + math.sin(a) * ring * 0.93), 0.0048, m, 6))
        ob.append(self.rod((x, -0.064, z), (x, 0.064, z), 0.011, self.dark, 14))
        for s in (-1, 1):      # right arm (chain side) forward, left arm back, both level
            dx = -s * arm
            ob.append(K.sweep('arm', [(x, s * 0.062, z), (x + dx * 0.5, s * 0.07, z), (x + dx, s * 0.078, z)], [0.008, 0.006, 0.008], [0.014, 0.009, 0.012], self.chrome, c, n=12, side=(0, 1, 0)))
        K.piece(name, ob, origin=(x, 0, z))
        for s, tag in ((-1, 'r'), (1, 'l')):
            px, w = x - s * arm, 0.05
            y0, y1 = s * 0.09, s * (0.09 + 0.095)
            ya, yb = min(y0, y1), max(y0, y1)
            p = [self.rod((px, s * 0.076, z), (px, y1, z), 0.006, self.chrome, 8)]
            for dx in (-w * 0.72, w * 0.72):
                p.append(tk.box('pad', px + dx - 0.013, ya, z - 0.012, px + dx + 0.013, yb, z + 0.012, self.rubber, c, bevel=0.004, segs=2))
                p.append(tk.box('reflector', px + dx * 1.37 - 0.001, ya + 0.03, z - 0.006, px + dx * 1.37 + 0.001, yb - 0.03, z + 0.006, self.lens, c))
            for yy in (ya, yb):
                p.append(tk.box('cage', px - w * 0.95, yy - 0.0025, z - 0.009, px + w * 0.95, yy + 0.0025, z + 0.009, self.chrome, c, bevel=0.002, segs=1))
            if toeclip:
                p.append(self.tube([(px + w, (ya + yb) / 2, z), (px + w + 0.045, (ya + yb) / 2, z + 0.02), (px + w + 0.03, (ya + yb) / 2, z + 0.07), (px - 0.005, (ya + yb) / 2, z + 0.078)], 0.003, self.chrome, 6))
            K.piece('%s_%s' % (pedal, tag), p, origin=(px, s * 0.135, z))
        if chain:
            rx, rz = rear
            d = V((x - rx, 0, z - rz)); L = d.length; a0 = math.atan2(d.z, d.x)
            off = math.acos(max(-1, min(1, (cog - ring) / L)))      # where the straight runs leave each circle
            pts = []
            for i in range(13):
                a = a0 + off + (2 * math.pi - 2 * off) * i / 12
                pts.append((rx + math.cos(a) * cog, y, rz + math.sin(a) * cog))
            for i in range(19):
                a = a0 - off + 2 * off * i / 18
                pts.append((x + math.cos(a) * ring, y, z + math.sin(a) * ring))
            tk.tube_path('chain', pts, 0.0036, self.dark, c, segs=5, closed=True)
        if guard:
            rx, rz = rear
            K.sweep('guard', [(rx - 0.02, y - 0.013, rz + 0.045), ((x + rx) / 2, y - 0.013, (z + rz) / 2 + 0.07), (x, y - 0.013, z + ring + 0.018), (x + ring * 0.78, y - 0.013, z + ring * 0.78), (x + ring + 0.02, y - 0.013, z)],
                    [0.016] * 5, [0.005, 0.008, 0.008, 0.007, 0.004], self.paint, c, n=12, side=(0, 1, 0))

    # ---- where you sit
    def saddle(self, at, post_from, wide=0.078, long=0.27, springs=False, m=None, mark='seat', clamp=True):
        tk, c = self.tk, self.c
        x, y, z = at
        m = m or self.saddle_m
        f, b = x + long * 0.56, x - long * 0.44
        K.sweep('saddle', [(b, y, z + 0.004), (b + 0.03, y, z + 0.006), (b + long * 0.35, y, z - 0.004), (b + long * 0.62, y, z - 0.006), (f - 0.03, y, z - 0.004), (f, y, z - 0.012)],
                [wide * 0.72, wide, wide * 0.72, wide * 0.36, wide * 0.25, wide * 0.12], [0.012, 0.022, 0.021, 0.018, 0.015, 0.007], m, c, n=24, p=2.6, side=(0, 1, 0))
        for s in (-1, 1):
            self.tube([(b + 0.02, y + s * 0.034, z - 0.018), (b + long * 0.3, y + s * 0.022, z - 0.04), (b + long * 0.55, y + s * 0.02, z - 0.04), (f - 0.045, y + s * 0.006, z - 0.018)], 0.0033, self.chrome, 6)
            if springs:
                pts = [(b + 0.035 + math.cos(t * 0.9) * 0.013, y + s * 0.045 + math.sin(t * 0.9) * 0.013, z - 0.075 + t * 0.0021) for t in range(27)]
                self.tube(pts, 0.003, self.chrome, 5, smooth=0)
        if clamp:
            self.rod((x + 0.005, y - 0.022, z - 0.04), (x + 0.005, y + 0.022, z - 0.04), 0.012, self.dark, 12)
        self.rod(post_from, (x + 0.005, y, z - 0.036), 0.0135, self.chrome, 14)
        K.mark(mark, (x, y, z + 0.016))

    def collar(self, at, d):
        self.lug(at, d, 0.021, self.chrome)
        self.rod((at[0] - 0.02, -0.022, at[2]), (at[0] - 0.02, 0.022, at[2]), 0.004, self.dark, 8)

    # ---- handlebars, as parts of the steering piece (returned, not yet made a piece)
    def grips(self, ends, m=None, r=0.0165, length=0.12, flange=False, marks=('grip_l', 'grip_r')):
        """Grips along the last of each bar end. ends: [(inner point, end point), ...] left then right. Marks the hands."""
        ob = []
        for (a, b), tag in zip(ends, marks):
            a, b = V(a) + self.off, V(b) + self.off
            d = (b - a).normalized()
            s = b - d * length
            n = 9
            pts = [s + d * (length * i / (n - 1)) for i in range(n)]
            ob.append(self.tk.tube_path('grip', pts, [r * (1.06 if i % 2 else 0.97) for i in range(n)], m or self.grip_m, self.c, segs=14))
            ob.append(self.rod(b - d * 0.002, b + d * 0.005, r * 1.15, self.rubber, 14))
            if flange:
                ob.append(self.rod(s - d * 0.004, s + d * 0.003, r * 1.7, m or self.grip_m, 16))
            K.mark(tag, b - d * length * 0.5)
        return ob

    def levers(self, ends, drop=(0.05, 0, -0.03)):
        ob = []
        for a, b in ends:
            a, b = V(a) + self.off, V(b) + self.off
            d = (b - a).normalized()
            s = b - d * 0.15
            ob.append(self.rod(s - d * 0.014, s + d * 0.014, 0.0165, self.dark, 12))
            o = V(drop)
            ob.append(self.tube([s + o * 0.2, s + o * 0.7 + d * 0.015, s + o * 0.9 + d * 0.06, s + o * 0.78 + d * 0.11], 0.0048, self.chrome, 8))
        return ob

    def bell(self, at):
        x, y, z = V(at) + self.off
        return [self.tk.lathe('bell', [(0.0, 0.026), (0.012, 0.025), (0.022, 0.016), (0.025, 0.004), (0.023, 0.0), (0, 0.0)], (x, y, z), self.chrome, self.c, segs=24),
                self.rod((x, y, z - 0.016), (x, y, z + 0.002), 0.005, self.dark, 8)]

    def lamp(self, at, r=0.034):
        x, y, z = at
        return [self.tk.lathe('lamp', [(0.0, -0.045), (r * 0.5, -0.04), (r * 0.9, -0.016), (r, 0.004), (r * 0.94, 0.008), (0, 0.004)], (x, y, z), self.chrome, self.c, segs=24, axis='x'),
                self.tk.lathe('lens', [(0.0, 0.014), (r * 0.6, 0.011), (r * 0.9, 0.006), (0, 0.005)], (x, y, z), self.lens, self.c, segs=24, axis='x')]

    def tail_light(self, at):
        x, y, z = at
        self.tk.box('tail', x - 0.014, y - 0.026, z - 0.017, x + 0.006, y + 0.026, z + 0.017, self.red, self.c, bevel=0.007, segs=3)

    def mudguard(self, x, R, a0, a1, m, stay_to=True, flap=False):
        """A mudguard over a wheel (angles from the front, degrees), with its wire stays. Returned as parts."""
        ob = []
        r = R + 0.022
        pts = [(x + math.cos(math.radians(a0 + (a1 - a0) * i / 12)) * r, 0, R + math.sin(math.radians(a0 + (a1 - a0) * i / 12)) * r) for i in range(13)]
        ob.append(K.sweep('mudguard', pts, [0.024] + [0.029] * 11 + [0.024], [0.0028] * 13, m, self.c, n=14, p=2.0, side=(0, 1, 0), resample=2))
        for a in (a1 - 12, a1 - 48) if stay_to else ():
            e = (x + math.cos(math.radians(a)) * r, R + math.sin(math.radians(a)) * r)
            for s in (-1, 1):
                ob.append(self.rod((x, s * 0.056, R), (e[0], s * 0.028, e[1]), 0.0021, self.chrome, 5))
        return ob

    def fork(self, crown, axle, gap=0.052, m=None, rake=0.03, r=0.0125, susp=False):
        m = m or self.paint
        cr, ax = V(crown), V(axle)
        ob = []
        for s in (-1, 1):
            top = cr + V((0, s * gap, 0))
            end = ax + V((0, s * (gap + 0.004), 0))
            if susp:
                mid = top.lerp(end, 0.45)
                ob += [self.rod(top + (top - end).normalized() * 0.03, mid, 0.015, self.chrome, 14), self.rod(mid, end, 0.0205, m, 14), self.rod(mid - V((0, 0, 0.004)), mid + V((0, 0, 0.012)), 0.0225, self.rubber, 14)]
            else:
                mid = top.lerp(end, 0.62) - V((rake, 0, 0))
                ob.append(self.tube([top, top.lerp(mid, 0.5), mid, end], r, m, 12))
            ob.append(self.rod(end + V((0, s * 0.002, 0)), end + V((0, s * 0.013, 0)), 0.011, self.dark, 6))
        ob.append(K.sweep('crown', [cr + V((0, -gap - 0.01, 0)), cr, cr + V((0, gap + 0.01, 0))], [0.017, 0.021, 0.017], [0.014, 0.018, 0.014], m, self.c, n=14, side=(1, 0, 0)))
        return ob

    def rear(self, bb, seat_tube_top, axle, w=0.056, r=0.0095, bridge=True, stay_top=None):
        """Chainstays and seatstays to the back axle, both sides, with the dropouts and bridges."""
        ax = V(axle)
        for s in (-1, 1):
            e = ax + V((0, s * w, 0))
            self.tube([V(bb) + V((-0.01, s * 0.022, 0)), V(bb).lerp(ax, 0.35) + V((0, s * 0.044, 0)), e], r, self.paint, 10)
            self.tube([V(stay_top or seat_tube_top) + V((0, s * 0.016, -0.015)), V(stay_top or seat_tube_top).lerp(ax, 0.3) + V((0, s * 0.042, 0)), e], r * 0.82, self.paint, 10)
            self.tk.box('dropout', ax.x - 0.014, e.y - 0.003, ax.z - 0.014, ax.x + 0.02, e.y + 0.003, ax.z + 0.014, self.paint, self.c, bevel=0.003, segs=1)
            self.rod(e, e + V((0, s * 0.012, 0)), 0.0105, self.dark, 6)
        if bridge:
            p = V(stay_top or seat_tube_top).lerp(ax, 0.38)
            self.rod(p + V((0, -0.044, 0)), p + V((0, 0.044, 0)), 0.006, self.paint, 8)

    def stand(self, at, length=0.27):
        x, z = at
        self.rod((x, 0.02, z), (x, 0.05, z), 0.012, self.dark, 10)
        ob = [self.tube([(x, 0.05, z), (x - 0.02, 0.075, z - length * 0.5), (x - 0.045, 0.14, z - length * 0.93), (x - 0.055, 0.165, 0.004)], 0.0072, self.chrome, 8),
              self.rod((x - 0.056, 0.15, 0.006), (x - 0.056, 0.185, 0.005), 0.009, self.rubber, 8)]
        K.piece('stand', ob, origin=(x, 0.05, z))

    def rack(self, x0, x1, z, axle, w=0.058):
        for s in (-1, 1):
            self.tube([(x1, s * 0.03, z - 0.004), (x1 - 0.04, s * w, z), ((x0 + x1) / 2, s * w, z), (x0 + 0.03, s * w, z), (x0, s * 0.03, z)], 0.0052, self.chrome, 8)
            self.rod((x0 + 0.08, s * w, z), (axle[0] - 0.005, s * 0.064, axle[1]), 0.004, self.chrome, 6)
            self.rod((x1 - 0.07, s * w, z), (axle[0] + 0.005, s * 0.064, axle[1]), 0.004, self.chrome, 6)
        self.rod((x0, -0.03, z), (x0, 0.03, z), 0.0052, self.chrome, 8)
        for k in range(5):
            xx = x0 + 0.05 + (x1 - x0 - 0.1) * k / 4
            self.rod((xx, -w, z), (xx, w, z), 0.0034, self.chrome, 6)

    def cable(self, pts):
        pts = [V(p) + self.off * (1 - i / (len(pts) - 1)) ** 1.5 for i, p in enumerate(pts)]
        return self.tube(pts, 0.0024, self.rubber, 6, smooth=6)

    def steer(self, obs, top, bot):
        K.mark('head_top', top); K.mark('head_bot', bot)
        K.piece('steer', obs, origin=top)

    # ---- boards
    def board(self, L, W, z, under, top, kick_f=0.0, kick_b=0.0, thick=0.011, taper=0.0, concave=True, edge=None, kick_len=0.13):
        """A pressed deck: rounded ends, kicked-up nose and tail, a dark gripped top and the painted underside."""
        n = 25
        path, half = [], []
        for i in range(n):
            u = -1 + 2 * i / (n - 1)
            u = math.copysign(abs(u) ** 0.8, u)
            x = u * L / 2
            lift = 0.0
            if x > L / 2 - kick_len: lift = kick_f * ((x - (L / 2 - kick_len)) / kick_len) ** 1.7
            if x < -L / 2 + kick_len: lift = kick_b * (((-L / 2 + kick_len) - x) / kick_len) ** 1.7
            e = (L / 2 - abs(x)) / (W / 2)
            h = W / 2 * (math.sqrt(max(0.0, 1 - (1 - min(1, e)) ** 2)) if e < 1 else 1.0)
            if taper and x > 0: h *= 1 - taper * (x / (L / 2)) ** 2
            path.append((x, 0, z + lift)); half.append(max(h, 0.006))
        K.sweep('deck', path, half, [thick / 2] * n, edge or under, self.c, n=28, p=5, resample=0, side=(0, 1, 0))
        K.sweep('under', [(p[0] * 0.995, 0, p[2] - thick * 0.42) for p in path], [h * 0.975 for h in half], [thick * 0.13] * n, under, self.c, n=24, p=4, resample=0, side=(0, 1, 0))
        K.sweep('griptape', [(p[0] * 0.992, 0, p[2] + thick * 0.46) for p in path], [h * 0.97 for h in half], [thick * 0.12] * n, top, self.c, n=24, p=4, resample=0, side=(0, 1, 0))
        return path

    def truck(self, tag, x, deck_z, r, half, wheel_w, wheel_m, toward, metal=None):
        """A truck: baseplate with its four bolts, kingpin and two bushings, the hanger and axle; its two wheels are a
        piece that turns on the axle."""
        tk, c = self.tk, self.c
        m = metal or self.chrome
        top = deck_z
        tk.box('base', x - 0.036, -0.027, top - 0.009, x + 0.036, 0.027, top, m, c, bevel=0.003, segs=2)
        for dx in (-0.025, 0.025):
            for dy in (-0.019, 0.019):
                self.rod((x + dx, dy, deck_z - 0.012), (x + dx, dy, deck_z + 0.0135), 0.0036, self.dark, 6)
        kx = x + toward * 0.014
        self.rod((kx, 0, top - 0.006), (x - toward * 0.004, 0, r + 0.001), 0.0042, self.dark, 8)
        mid = (top + r) / 2
        for dz, col in ((0.009, self.red), (-0.006, self.red)):
            self.rod((kx - toward * 0.004, 0, mid + dz - 0.004), (kx - toward * 0.002, 0, mid + dz + 0.005), 0.0115, col, 14)
        K.sweep('hanger', [(x, -half + wheel_w / 2 + 0.004, r), (x, -0.028, r + 0.003), (x, 0, r + 0.011), (x, 0.028, r + 0.003), (x, half - wheel_w / 2 - 0.004, r)], [0.0065, 0.009, 0.016, 0.009, 0.0065], [0.0065, 0.009, 0.014, 0.009, 0.0065], m, c, n=14, side=(1, 0, 0))
        self.rod((x, -half - wheel_w / 2 - 0.004, r), (x, half + wheel_w / 2 + 0.004, r), 0.004, self.dark, 8)
        ob = []
        for s in (-1, 1):
            w = wheel_w / 2
            prof = [(0.009, -w * 0.7), (r * 0.6, -w * 0.82), (r * 0.82, -w), (r * 0.97, -w * 0.72), (r, -w * 0.4), (r, w * 0.4), (r * 0.97, w * 0.72), (r * 0.82, w), (r * 0.6, w * 0.82), (0.009, w * 0.7)]
            ob.append(tk.lathe('wheel', prof, (x, s * half, r), wheel_m, c, segs=26, axis='y', resample=0))
            ob.append(self.ring((x, s * (half + w * 0.72), r), 0.0105, 0.0022, self.chrome, 20, 5))
            ob.append(self.rod((x, s * (half + w * 0.6), r), (x, s * (half + w * 0.95), r), 0.0062, self.dark, 6))
        K.piece('wheel_' + tag, ob, origin=(x, 0, r))
