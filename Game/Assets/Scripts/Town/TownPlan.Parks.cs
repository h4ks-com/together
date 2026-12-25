using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>The ready-made skate parks: one beside the path that leaves the east end of our street, one on the sand
    /// in front of the promenade. Each is a level floor of the catalog's own floor tiles with the catalog's own ramps,
    /// rails and boxes stood on it (Art/catalogue_gen/park.py), so everything in them can be ridden, and moved in the
    /// island's editor like any other thing. No chance is used in laying them out: the rest of the island comes out as
    /// it did before they were added.</summary>
    public partial class TownPlan
    {
        /// <summary>Ground made level under a rectangle turned any way (a skate park's floor). F: the way its own +z
        /// points on the map; R: its +x.</summary>
        public class Pad
        {
            public string name; public Vector2 c; public float ang, hw, hd, z;
            public Vector2 F => Dir(ang);
            public Vector2 R { get { var f = F; return new Vector2(f.y, -f.x); } }
            public Vector2 At(float lx, float lz) => c + R * lx + F * lz;
            public Vector2 Local(Vector2 p) { p -= c; return new Vector2(Vector2.Dot(p, R), Vector2.Dot(p, F)); }
            /// <summary>How far outside it a point is (0 inside).</summary>
            public float Out(Vector2 p) { var l = Local(p); float dx = Mathf.Max(Mathf.Abs(l.x) - hw, 0), dy = Mathf.Max(Mathf.Abs(l.y) - hd, 0); return Mathf.Sqrt(dx * dx + dy * dy); }
            public float Reach => Mathf.Sqrt(hw * hw + hd * hd);
            /// <summary>The way a thing's front points on the map when it is turned this much (clockwise from above) in the park.</summary>
            public float Rot(float turn) => ang - turn;
        }
        public readonly List<Pad> pads = new List<Pad>();
        /// <summary>PadEdge: level ground beyond the floor's own edge. PadBlend: over how far it eases back into the land.
        /// FloorTop: how thick a floor tile is (what stands on the floor stands this much higher).</summary>
        public const float PadEdge = 2f, PadBlend = 8f, FloorTop = 0.05f;

        // x runs along the park, z across it; turn: clockwise from above, 0 = the piece's own front (the way up a ramp) along +z
        static readonly (string id, float x, float z, float turn)[] StreetPark =
        {
            // the south end: a wall of quarter pipes with a deck behind the middle one, a low one each side
            ("park_quarter_mid", -11.15f, -3f, 270), ("park_quarter_mid", -11.15f, 0f, 270), ("park_quarter_mid", -11.15f, 3f, 270), ("park_deck_mid", -13.4f, 0f, 270),
            ("park_quarter_low", -11.15f, -6f, 270), ("park_quarter_low", -11.15f, 6f, 270),
            // the north end: the tall one in the middle, banks outside
            ("park_quarter_tall", 13.25f, 0f, 90), ("park_quarter_mid", 13.5f, -3f, 90), ("park_quarter_mid", 13.5f, 3f, 90), ("park_bank_tall", 13.25f, 6f, 90), ("park_bank_low", 13.75f, -6f, 90), ("park_quarter_low", 13.5f, -9.5f, 90),
            // down the middle
            ("park_funbox", 0f, 0f, 90),
            // the jump line: kicker, gap, landing, pyramid
            ("park_kicker_big", -6f, 7f, 90), ("park_landing", -0.6f, 7f, 90), ("park_pyramid", 6.5f, 7.5f, 0),
            // the street line, by the way in
            ("park_manual_pad", -5.5f, -6.5f, 90), ("park_rail_flat", 0f, -5f, 90), ("park_ledge", 0.5f, -8.5f, 90), ("park_grindbox", 5.5f, -6.5f, 90), ("park_rail_rainbow", 6f, -9.6f, 90), ("park_curb", -5f, -10f, 90), ("park_kicker_small", 9.2f, -9.5f, 90),
            // along the far side
            ("park_wallride", -2f, 11.1f, 0), ("park_rail_kink", 5.5f, 11.2f, 90),
        };
        static readonly (string id, float x, float z, float turn)[] BeachPark =
        {
            // the bowl, and the way up to its rim
            ("park_bowl_end", -12.9f, 2.5f, 0), ("park_bowl_end", -12.9f, -2.5f, 180), ("park_deck_tall", -7.15f, 0f, 90),
            // the roll-in and the loop, in front of the promenade
            ("park_deck_tall", -4.53f, 8f, 270), ("park_rollin", -1f, 8f, 270), ("park_loop", 3.35f, 7.05f, 90),
            // the north end and the seaward side, joined round the corner
            ("park_quarter_tall", 16.25f, 6f, 90), ("park_quarter_tall", 16.25f, 9f, 90), ("park_quarter_mid", 16.5f, 3f, 90), ("park_quarter_mid", 16.5f, 0f, 90), ("park_quarter_mid", 16.5f, -3f, 90), ("park_quarter_mid", 16.5f, -6f, 90),
            ("park_corner_in_mid", 16f, -9.5f, 90), ("park_quarter_mid", 12.5f, -10f, 180), ("park_quarter_mid", 9.5f, -10f, 180),
            ("park_halfpipe", 3.5f, -9f, 90),
            ("park_spine", 9f, 1.5f, 90), ("park_pyramid", 9.5f, -4.5f, 0), ("park_hip", -3.5f, -9.5f, 0),
            ("park_wallride", 10f, 11.1f, 0),
            ("park_rail_curve", -1f, 1.5f, 0), ("park_grindbox", 3f, -3f, 90), ("park_rail_flat", -2.5f, -4f, 90), ("park_ledge", 4f, 3.5f, 90), ("park_kicker_small", -4.5f, 3.6f, 90), ("park_rail_slope", -5.2f, -5.5f, 90),
        };

        List<Vector2> _coast;

        void SkateParks()
        {
            // by our street: beside the path north from its east end, its long side along the path, the way in off the path
            SkatePark("the skate park", "skatepark skate park ramps rails half pipe skateboard bmx scooter", new Vector2(218, 60), 180, 5, 4, StreetPark,
                door: new Vector2(0, -13.2f), benches: new[] { new Vector3(-7, -13.4f, 0), new Vector3(7, -13.4f, 0), new Vector3(-16.4f, 9, 90), new Vector3(16.4f, 9, 270) });
            // by the beach: on the sand in front of the promenade, its long side along it, the loop nearest the people walking by
            if (_coast != null && _coast.Count > 16)
            {
                Vector2 d = (_coast[15] - _coast[13]).normalized, o = new Vector2(d.y, -d.x);
                SkatePark("the beach skate park", "skatepark skate park bowl loop half pipe ramps beach skateboard bmx scooter", _coast[14] + o * (5.5f + PadEdge + 12f), Ang(-o), 6, 4, BeachPark,
                    door: new Vector2(-12, 13.2f), benches: new[] { new Vector3(-19.4f, -6, 90), new Vector3(19.4f, -6, 270), new Vector3(-6, -13.4f, 0), new Vector3(6, -13.4f, 0) });
            }
        }

        /// <summary>One park: where its middle is, which way its own +z points on the map, how many six-meter floor tiles
        /// along and across, what stands on them; door: where people arrive (the place on the map); benches: x, z and
        /// the turn of each (they face the middle).</summary>
        void SkatePark(string name, string alias, Vector2 c, float ang, int along, int across, (string id, float x, float z, float turn)[] things, Vector2 door, Vector3[] benches)
        {
            float hx = along * 3f, hz = across * 3f;
            var pad = new Pad { name = name, c = c, ang = ang, hw = hx + PadEdge, hd = hz + PadEdge, z = Street }; pads.Add(pad);
            // nothing else stands there (afloat: set down by height, not by the ground: bridges, landings, the park's own things)
            buildings.RemoveAll(b => pad.Out(b.Centre) < b.Reach + 3f);
            props.RemoveAll(p => !p.afloat && pad.Out(p.P) < 0.5f);
            strips.Add(new Strip { a = pad.At(0, -pad.hd), b = pad.At(0, pad.hd), w = pad.hw * 2, cover = Cover.Flag });
            void Thing(string kind, float lx, float lz, float turn, float up) { var p = pad.At(lx, lz); props.Add(new Prop { id = "p" + props.Count, kind = kind, x = p.x, y = p.y, rot = pad.Rot(turn), up = pad.z + up, afloat = true }); }
            for (int i = 0; i < along; i++) for (int j = 0; j < across; j++) Thing("park_floor", -hx + 3 + i * 6, -hz + 3 + j * 6, 0, 0);
            foreach (var t in things) Thing(t.id, t.x, t.z, t.turn, FloorTop);
            foreach (var b in benches) Thing("city_bench_prom", b.x, b.y, b.z, 0);
            // a lamp at each corner (a lamp's own x runs along the way it stands by: here, along the park)
            foreach (int i in new[] { -1, 1 }) foreach (int j in new[] { -1, 1 }) Thing("city_lamp_prom", i * (hx + 0.9f), j * (hz + 0.9f), 90, 0);
            places.Add(new Place { name = name, alias = alias, at = pad.At(door.x, door.y), late = true });
        }
    }
}
