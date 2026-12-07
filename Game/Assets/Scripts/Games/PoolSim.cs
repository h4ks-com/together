using System;
using System.Collections.Generic;

namespace Together.Games
{
    /// <summary>
    /// The balls on a pool table, worked out flat on the cloth in the table's own space (x along the table, z across,
    /// metres from the middle). Nothing from Unity in here, so every game that runs the same shot from the same start
    /// gets the same result (time moves in fixed thousandths of a second, in doubles). The table's numbers are the
    /// model's (Art/catalogue_gen/items/games/pool_table.py): keep them in step.
    /// </summary>
    public class PoolSim
    {
        public const double L = 1.98, W = 0.99;          // playing surface
        public const double R = 0.028575;                // ball radius (57.15 mm balls)
        public const double BED = 0.79, CUSH = 0.05, RAIL = 0.11, TOP = BED + 0.046;
        public const double CornerR = 0.062, SideR = 0.066;
        const double Dt = 0.001;
        const double Roll = 0.16;                        // rolling slows a ball this much a second, every second (m/s²)
        const double Drag = 0.03;                        // and a little more the faster it goes
        const double BallBounce = 0.95, CushionBounce = 0.76, CushionGrip = 0.95;
        public const double MaxSpeed = 7.5;

        public struct Ball
        {
            public double x, z, vx, vz;
            public bool down;          // potted
            public int pocket;         // which pocket it went into (0-3 corners, 4-5 sides)
            public int order;          // how many were in that pocket before it (to stack them in the cup)
        }

        public enum Hit { BallBall, Cushion, Pocket }
        public struct Event { public Hit what; public int a, b; public double speed, x, z; }

        public readonly Ball[] balls = new Ball[16];         // 0 is the cue ball, 1-7 spots, 8 the black, 9-15 stripes
        public static readonly (double x, double z, double r)[] Pockets = MakePockets();
        static readonly (double ax, double az, double bx, double bz)[] Segs = MakeCushions();
        readonly int[] _inPocket = new int[6];

        static (double, double, double)[] MakePockets()
        {
            var p = new List<(double, double, double)>();
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    p.Add((sx * (L / 2 + 0.018), sz * (W / 2 + 0.018), CornerR));
            foreach (int sz in new[] { -1, 1 }) p.Add((0.0, sz * (W / 2 + 0.034), SideR));
            return p.ToArray();
        }

        /// <summary>The cushions' noses and the jaws cut back toward each pocket, as line segments the balls bounce off.</summary>
        static (double, double, double, double)[] MakeCushions()
        {
            const double cj = 0.075, sj = 0.068;
            var s = new List<(double, double, double, double)>();
            void Cushion(double ax, double az, double bx, double bz, double ox, double oz, double backA, double backB)
            {
                double len = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                double ux = (bx - ax) / len, uz = (bz - az) / len;
                s.Add((ax, az, bx, bz));                                                          // the nose
                s.Add((ax, az, ax - ux * backA + ox * CUSH, az - uz * backA + oz * CUSH));        // jaw at a
                s.Add((bx, bz, bx + ux * backB + ox * CUSH, bz + uz * backB + oz * CUSH));        // jaw at b
            }
            foreach (int sz in new[] { -1, 1 })
            {
                double z = sz * W / 2;
                Cushion(-L / 2 + cj, z, -sj, z, 0, sz, CUSH * 0.95, CUSH * 0.25);
                Cushion(sj, z, L / 2 - cj, z, 0, sz, CUSH * 0.25, CUSH * 0.95);
            }
            foreach (int sx in new[] { -1, 1 })
            {
                double x = sx * L / 2;
                Cushion(x, -W / 2 + cj, x, W / 2 - cj, sx, 0, CUSH * 0.95, CUSH * 0.95);
            }
            return s.ToArray();
        }

        public static bool IsStripe(int n) => n >= 9 && n <= 15;
        public static bool IsSpot(int n) => n >= 1 && n <= 7;

        public bool Moving
        {
            get
            {
                for (int i = 0; i < 16; i++) if (!balls[i].down && (balls[i].vx != 0 || balls[i].vz != 0)) return true;
                return false;
            }
        }

        /// <summary>A fresh rack: the 1 at the apex on the foot spot, the 8 in the middle of the third row, one spot and
        /// one stripe in the back corners, the rest mixed by the seed; the cue ball on the head spot.</summary>
        public void Rack(int seed)
        {
            var rng = new Random(seed);
            var rest = new List<int> { 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15 };
            int cornerSpot = rest[rng.Next(6)];
            rest.Remove(cornerSpot);
            int cornerStripe = rest[6 + rng.Next(6)];
            rest.Remove(cornerStripe);
            for (int i = rest.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (rest[i], rest[j]) = (rest[j], rest[i]); }
            var order = new int[15];
            order[0] = 1; order[4] = 8;
            bool spotLeft = rng.Next(2) == 0;
            order[10] = spotLeft ? cornerSpot : cornerStripe;
            order[14] = spotLeft ? cornerStripe : cornerSpot;
            int k = 0;
            for (int i = 0; i < 15; i++) if (order[i] == 0) order[i] = rest[k++];
            const double gap = 0.0002;
            int slot = 0;
            for (int row = 0; row < 5; row++)
                for (int j = 0; j <= row; j++)
                {
                    int n = order[slot++];
                    balls[n] = new Ball { x = L / 4 + row * (2 * R + gap) * Math.Sqrt(3) / 2, z = (j - row / 2.0) * (2 * R + gap) };
                }
            balls[0] = new Ball { x = -L / 4, z = 0 };
            Array.Clear(_inPocket, 0, 6);
        }

        public void Strike(double vx, double vz)
        {
            double s = Math.Sqrt(vx * vx + vz * vz);
            if (s > MaxSpeed) { vx *= MaxSpeed / s; vz *= MaxSpeed / s; }
            balls[0].vx = vx;
            balls[0].vz = vz;
        }

        /// <summary>Is this a free spot on the cloth for a ball (inside the cushions, touching nothing)?</summary>
        public bool FreeSpot(double x, double z, int except = 0)
        {
            if (Math.Abs(x) > L / 2 - R - 0.002 || Math.Abs(z) > W / 2 - R - 0.002) return false;
            for (int i = 0; i < 16; i++)
            {
                if (i == except || balls[i].down) continue;
                double dx = balls[i].x - x, dz = balls[i].z - z;
                if (dx * dx + dz * dz < 4 * R * R * 1.02) return false;
            }
            return true;
        }

        /// <summary>A potted ball put back on the cloth (the cue ball, by hand).</summary>
        public void Place(int n, double x, double z)
        {
            balls[n].x = x; balls[n].z = z; balls[n].vx = balls[n].vz = 0;
            if (balls[n].down) { balls[n].down = false; _inPocket[balls[n].pocket] = Math.Max(0, _inPocket[balls[n].pocket] - 1); }
        }

        /// <summary>Copy in a whole table's state (from the network).</summary>
        public void SetAll(Ball[] from)
        {
            Array.Copy(from, balls, 16);
            Array.Clear(_inPocket, 0, 6);
            for (int i = 0; i < 16; i++) if (balls[i].down) _inPocket[balls[i].pocket] = Math.Max(_inPocket[balls[i].pocket], balls[i].order + 1);
        }

        /// <summary>Moves time on by whole steps of a thousandth of a second. Returns what happened (for sounds and the referee).</summary>
        public void Step(int steps, List<Event> events)
        {
            for (int s = 0; s < steps; s++)
            {
                if (!Moving) return;
                StepOnce(events);
            }
        }

        void StepOnce(List<Event> ev)
        {
            for (int i = 0; i < 16; i++)
            {
                ref var b = ref balls[i];
                if (b.down || (b.vx == 0 && b.vz == 0)) continue;
                b.x += b.vx * Dt;
                b.z += b.vz * Dt;
                double sp = Math.Sqrt(b.vx * b.vx + b.vz * b.vz);
                double ns = sp - (Roll + Drag * sp) * Dt;
                if (ns < 0.004) { b.vx = b.vz = 0; }
                else { b.vx *= ns / sp; b.vz *= ns / sp; }
            }
            // balls on balls
            for (int i = 0; i < 16; i++)
            {
                if (balls[i].down) continue;
                for (int j = i + 1; j < 16; j++)
                {
                    if (balls[j].down) continue;
                    double dx = balls[j].x - balls[i].x, dz = balls[j].z - balls[i].z;
                    double d2 = dx * dx + dz * dz;
                    if (d2 >= 4 * R * R || d2 == 0) continue;
                    double d = Math.Sqrt(d2), nx = dx / d, nz = dz / d;
                    double rel = (balls[i].vx - balls[j].vx) * nx + (balls[i].vz - balls[j].vz) * nz;
                    // pull apart to just touching
                    double push = (2 * R - d) / 2;
                    balls[i].x -= nx * push; balls[i].z -= nz * push;
                    balls[j].x += nx * push; balls[j].z += nz * push;
                    if (rel <= 0) continue;
                    double imp = rel * (1 + BallBounce) / 2;
                    balls[i].vx -= imp * nx; balls[i].vz -= imp * nz;
                    balls[j].vx += imp * nx; balls[j].vz += imp * nz;
                    ev?.Add(new Event { what = Hit.BallBall, a = i, b = j, speed = rel, x = balls[i].x + nx * R, z = balls[i].z + nz * R });
                }
            }
            // cushions and pockets
            for (int i = 0; i < 16; i++)
            {
                ref var b = ref balls[i];
                if (b.down) continue;
                foreach (var g in Segs)
                {
                    double ex = g.bx - g.ax, ez = g.bz - g.az;
                    double t = ((b.x - g.ax) * ex + (b.z - g.az) * ez) / (ex * ex + ez * ez);
                    t = Math.Max(0, Math.Min(1, t));
                    double cx = g.ax + ex * t, cz = g.az + ez * t;
                    double dx = b.x - cx, dz = b.z - cz, d2 = dx * dx + dz * dz;
                    if (d2 >= R * R || d2 == 0) continue;
                    double d = Math.Sqrt(d2), nx = dx / d, nz = dz / d;
                    b.x = cx + nx * R; b.z = cz + nz * R;
                    double vn = b.vx * nx + b.vz * nz;
                    if (vn >= 0) continue;
                    double tx = b.vx - vn * nx, tz = b.vz - vn * nz;
                    b.vx = tx * CushionGrip - vn * CushionBounce * nx;
                    b.vz = tz * CushionGrip - vn * CushionBounce * nz;
                    ev?.Add(new Event { what = Hit.Cushion, a = i, speed = -vn, x = cx, z = cz });
                }
                // in a pocket: its middle is over the hole, or it has got past the line of the cushions (only possible in a pocket's mouth)
                int pk = -1;
                double best = double.MaxValue;
                for (int p = 0; p < Pockets.Length; p++)
                {
                    double dx = b.x - Pockets[p].x, dz = b.z - Pockets[p].z, d = Math.Sqrt(dx * dx + dz * dz);
                    if (d < best) { best = d; pk = p; }
                }
                bool over = best < Pockets[pk].r * 0.92;
                bool past = Math.Abs(b.x) > L / 2 + 0.012 || Math.Abs(b.z) > W / 2 + 0.012;
                if (over || past)
                {
                    double sp = Math.Sqrt(b.vx * b.vx + b.vz * b.vz);
                    b.down = true;
                    b.pocket = pk;
                    b.order = _inPocket[pk]++;
                    b.x = Pockets[pk].x; b.z = Pockets[pk].z;
                    b.vx = b.vz = 0;
                    ev?.Add(new Event { what = Hit.Pocket, a = i, b = pk, speed = sp, x = b.x, z = b.z });
                }
            }
        }

        /// <summary>Where a potted cue ball waits to be picked up: on the rail beside the pocket it went into.</summary>
        public static (double x, double z) RailSpot(int pocket)
        {
            double railMid = W / 2 + CUSH + RAIL / 2;
            if (pocket < 4)
            {
                var p = Pockets[pocket];
                return (p.x - Math.Sign(p.x) * 0.13, Math.Sign(p.z) * railMid);
            }
            return (0.16, Math.Sign(Pockets[pocket].z) * railMid);
        }
    }
}
