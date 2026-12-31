// What years have done to the town's houses, over the sheets of TownHouse.shader (ForwardLit only): plaster fallen off its bricks, rain down the wall
// from the ends of the sills, damp and moss at the foot, moss on the roofs, paint worn off edges, stones that stand out of their mortar and throw their
// own small shadow. Everything here belongs to a place on the wall and never moves; each thing fades into the wall's color before it is finer than a dot.
#ifndef TG_TOWN_WALLS
#define TG_TOWN_WALLS
// what a corner's paint says in its alpha (Mason.V): 255 nothing. 0..63 the outside of an old wall, 64..127 of a newer coat (how much rain runs there:
// 63 right under a sill); 128..191 an edge that hands and weather reach (how worn); 192..254 a door that opens (how high up it: 0 to 2.4 m)
#define TW_OLD 1
#define TW_NEW 2
#define TW_EDGE 3
#define TW_DOOR 4
int twKind(half a) { half k = a * 255.0; return k > 254.5 ? 0 : k > 191.5 ? TW_DOOR : k > 127.5 ? TW_EDGE : k > 63.5 ? TW_NEW : TW_OLD; }
half twMuch(half a) { half k = a * 255.0; return k > 191.5 ? (k - 192.0) / 62.0 : k > 127.5 ? (k - 128.0) / 63.0 : (k > 63.5 ? k - 64.0 : k) / 63.0; }

struct Wall
{
    int skin, sheet, kind; half much, across;      // (much: of the kind's own; across: 0..1 from one end of the sill to the other, or of a door 0.5 at its handle, a meter each way)
    float3 ws, v, tu, tv; half3 n0; float2 uv, u1, u2; float px, high;      // px: meters a dot; high: above the house's foot
};
half4 twA(float2 uv, int s, float2 g1, float2 g2) { return SAMPLE_TEXTURE2D_ARRAY_GRAD(_SkinA, sampler_SkinA, uv, s, g1, g2); }
half4 twB(float2 uv, int s, float2 g1, float2 g2) { return SAMPLE_TEXTURE2D_ARRAY_GRAD(_SkinB, sampler_SkinB, uv, s, g1, g2); }
half twSee(float px, float size) { return 1 - smoothstep(size * 0.22, size * 0.75, px); }      // 1: a thing this big (m) is many dots wide; 0: about one

// how deep the hollows of a sheet lie (m); the blue of B says how far down in them one is
half twDepth(int skin) { return skin == 0 ? 0.010 : skin == 4 ? 0.022 : skin == 15 ? 0.016 : skin == 3 ? 0.010 : skin == 5 ? 0.024 : skin == 6 || skin == 7 ? 0.012 : skin == 9 ? 0.007 : skin == 14 ? 0.030 : 0; }

// the pattern moved by how one looks into it (relief one can look along), only close by
float2 twLook(Wall w, float2 uv)
{
    half deep = twDepth(w.skin) * twSee(w.px, 0.016); UNITY_BRANCH if (deep < 0.0005) return uv;
    float3 e = float3(dot(w.v, w.tu), dot(w.v, w.tv), max(0.22, dot(w.v, w.n0))); float2 st = -e.xy / e.z * deep * 0.5;      // (a sheet is two meters)
    float2 at = uv, was = uv; float h = 1, wasH = 1, d = 0, wasD = 0; UNITY_LOOP for (int i = 0; i < 6; i++) { h = twB(at, w.sheet, w.u1 * 0.5, w.u2 * 0.5).b; if (h >= 1 - d) break; was = at; wasH = h; wasD = d; d += 1.0 / 6; at = uv + st * d; }
    float a = max(0, h - (1 - d)), b = max(0, (1 - wasD) - wasH); return lerp(at, was, a / max(1e-3, a + b));
}
// the small shadow the relief throws on itself: 1 lit, 0 dark
half twShade(Wall w, float2 uv, half h0, half3 sun)
{
    half deep = twDepth(w.skin) * twSee(w.px, 0.020); half up = dot(sun, w.n0); UNITY_BRANCH if (deep < 0.0005 || up < 0.02) return 1;
    float2 st = float2(dot(sun, w.tu), dot(sun, w.tv)) / max(0.18, up) * deep * 0.5; half dark = 0; UNITY_LOOP for (int i = 1; i <= 5; i++) { half k = i / 5.0; dark = max(dark, (twB(uv + st * k * (1 - h0 * 0.5), w.sheet, w.u1 * 0.5, w.u2 * 0.5).b - h0 - k * 0.75) * (1.2 - 0.4 * k)); }
    return 1 - saturate(dark * 2.4) * saturate(deep * 160);
}

// years: base (the wall's color with its sheet on it), q (its lean), ao, gloss go in and come out changed. wear: the sheet's alpha
void twYears(Wall w, half3 paint, half wear, half4 a, inout half3 base, inout half2 q, inout half ao, inout half gloss)
{
    bool wall = w.kind == TW_OLD || w.kind == TW_NEW, roof = w.skin >= 5 && w.skin <= 7 || w.skin == 14, stony = w.skin < 5 || w.skin == 15; float2 f = abs(w.n0.y) > 0.6 ? w.ws.xz : float2(dot(w.ws.xz, float2(-w.n0.z, w.n0.x)), w.ws.y);
    // one slow drift over the whole wall, meters wide, so that no sheet shows where it begins again: read off the plaster's own alpha, large
    float2 slow = f * 0.055 + 0.37, s2 = f.yx * 0.17 + 0.11, f1 = ddx(f), f2 = ddy(f); half drift = 0.5, drift2 = 0.5; UNITY_BRANCH if (stony || roof || w.skin == 18 || w.skin == 19) { drift = twA(slow, 1, f1 * 0.055, f2 * 0.055).a; drift2 = twA(s2, 1, f1.yx * 0.17, f2.yx * 0.17).a; }
    if (stony || roof)
    {
        half much = w.kind == TW_NEW ? 0.5 : 1; half s = (smoothstep(0.30, 0.42, drift) + smoothstep(0.52, 0.60, drift) + smoothstep(0.70, 0.80, drift)) * 0.333 - 0.5;      // (in three steps with soft edges: washes laid one over another)
        base *= 1 + much * (0.20 * s + 0.16 * (drift2 - 0.5)); base *= lerp(1, s > 0 ? half3(1.06, 1.0, 0.88) : half3(0.92, 0.98, 1.10), abs(s) * much);
    }
    else if (w.skin == 18 || w.skin == 19)
    {
        half s = (smoothstep(0.30, 0.44, drift) + smoothstep(0.50, 0.62, drift) + smoothstep(0.68, 0.80, drift)) * 0.333 - 0.5; base *= (1 + 0.12 * s + 0.10 * (drift2 - 0.5)) * lerp(1, s > 0 ? half3(1.04, 1.0, 0.92) : half3(0.94, 0.98, 1.07), abs(s));
        // a coat floated on by hand is never quite even either: the same sweeps as in old plaster, half as deep
        UNITY_BRANCH if (w.skin == 19) { half4 pa = twA(w.uv * 0.41, 1, w.u1 * 0.41, w.u2 * 0.41), pb = twB(w.uv * 0.41, 1, w.u1 * 0.41, w.u2 * 0.41); half3 pt = pa.rgb * 2; pt *= pt; base *= lerp(1, pt / 0.87, 0.75); q += (pb.rg * 2 - 1) * 0.65; }
    }
    // bare boards out in the weather: silver where the rain runs, dark under the eaves of each, no two of one tone
    UNITY_BRANCH if (wall && w.skin == 9)
    {
        half run = smoothstep(0.42, 0.78, tn2(float2(f.x * 3.1, f.y * 0.22))) * 0.6 + smoothstep(0.45, 0.8, tn2(float2(f.x * 11.0, f.y * 0.30 + 4.0))) * 0.4 * twSee(w.px, 0.09); half l = dot(base, half3(0.3, 0.6, 0.1)); base = lerp(base, half3(1.20, 1.14, 1.04) * (l * 1.25 + 0.022), run * 0.50) * lerp(1, 0.55 + 0.9 * a.g, 0.6);
    }

    // ---- plaster off its bricks
    float order = drift * 0.52 + wear * 0.34 + drift2 * 0.14 + 0.10 * saturate(1 - w.high * 1.4) + 0.05 * w.much; float2 g = float2(ddx(order), ddy(order));      // (asked before any branch: what is asked of the dots beside must be asked of all)
    UNITY_BRANCH if (w.skin == 1 && w.kind == TW_OLD)
    {
        half near = twSee(w.px, 0.14); const float gone = 0.735; float fw = max(abs(g.x) + abs(g.y), 1e-4), d = order - gone;
        half off = saturate(d / max(fw * 1.2, 0.006) + 0.5) * near;
        UNITY_BRANCH if (near > 0.01 && d > -0.09)
        {
            // which way the edge falls, on the pattern
            float det = w.u1.x * w.u2.y - w.u2.x * w.u1.y; float2 gr = abs(det) > 1e-12 ? float2(g.x * w.u2.y - g.y * w.u1.y, g.y * w.u1.x - g.x * w.u2.x) / det : 0; gr /= max(0.35, length(gr));
            half4 ba = twA(w.uv * 0.5, 0, w.u1 * 0.5, w.u2 * 0.5), bb = twB(w.uv * 0.5, 0, w.u1 * 0.5, w.u2 * 0.5); half3 bt = ba.rgb * 2; bt *= bt; half3 brick = lerp(half3(0.40, 0.155, 0.085) * bt, half3(0.50, 0.44, 0.35) * bt, ba.a);
            half lipE = saturate(1 - abs(d - 0.004) / 0.016), under = saturate(1 - d / 0.055) * saturate(d / 0.004), crack = saturate(1 - abs(d + 0.030 + 0.014 * wear) / max(fw, 0.0016)) * 0.45 * near;
            base = lerp(base, half3(0.66, 0.60, 0.50) * (0.8 + 0.4 * wear), smoothstep(0.002, 0.012, d) * (1 - smoothstep(0.012, 0.030, d)) * near * 0 + lipE * 0.55 * near);      // the broken thickness of the coat, pale
            half in_ = smoothstep(0.004, 0.014, d) * off; base = lerp(base, brick * (0.92 + 0.2 * drift2), in_); q = lerp(q, bb.rg * 2 - 1, in_); gloss = lerp(gloss, bb.a, in_); ao *= lerp(1, lerp(0.5, 1, bb.b), in_);
            q -= gr * lipE * 0.62 * near; ao *= 1 - 0.50 * under * near * saturate(0.55 + gr.y * 0.6); base *= 1 - crack * 0.55;
        }
    }

    // ---- rain: from the ends of a sill and off its drip, gray and green-brown, thinning as it runs down
    UNITY_BRANCH if (wall && w.much > 0.004)
    {
        half ends = exp(-pow((w.across - 0.085) / 0.055, 2)) + exp(-pow((w.across - 0.915) / 0.055, 2)), in2 = smoothstep(0.0, 0.10, w.across) * smoothstep(1.0, 0.90, w.across);
        half run = smoothstep(0.40, 0.80, tn2(float2(f.x * 19.0, f.y * 0.55 + 3.0))) * 0.75 + smoothstep(0.45, 0.8, tn2(float2(f.x * 46.0, f.y * 0.9))) * 0.35 * twSee(w.px, 0.022); half r = saturate((ends * (0.55 + 0.6 * run) + run * 0.42 * in2) * w.much * (0.45 + w.much * 0.75));
        r *= (w.kind == TW_NEW ? 0.60 : 1) * twSee(w.px, 0.16); base *= lerp(1, half3(0.60, 0.62, 0.56), r);
    }
    // ---- the foot of the wall: damp drawn up in a wandering line, green where it is wettest
    UNITY_BRANCH if ((wall || stony && w.kind == 0) && w.high < 1.3 && w.n0.y < 0.7)
    {
        half k = (w.kind == TW_OLD ? 1 : w.kind == TW_NEW ? 0.80 : 0.6) * step(-0.6, w.high), up = w.high - 0.80 * drift2 - 0.16; half damp = smoothstep(0.30, -0.12, up) * k; base *= lerp(1, half3(0.70, 0.70, 0.66), damp);
        half edge = saturate(1 - abs(up - 0.27) / 0.05) * k * twSee(w.px, 0.10); base *= 1 + 0.10 * edge;      // (the pale line of salt where it dries)
        half green = smoothstep(0.52, 0.62, wear * 0.5 + drift * 0.5 + 0.34 * saturate(1 - w.high / 0.34) - 0.12) * k * saturate(1 - w.high / 0.5) * (w.kind == TW_NEW ? 0 : 1); base = lerp(base, half3(0.13, 0.19, 0.045) * (0.6 + 0.8 * wear), green * 0.62); gloss *= 1 - green;
    }
    // ---- moss in drifts on the roofs, most on the slope that sees no sun
    UNITY_BRANCH if (roof && w.kind == TW_OLD)
    {
        half near = twSee(w.px, 0.9), shady = saturate(0.5 + 0.5 * w.n0.z); half m = smoothstep(0.70, 0.78, wear * 0.55 + drift * 0.42 + drift2 * 0.16 + 0.06 * shady - (w.skin == 14 ? 0.05 : 0)); half pale = saturate(a.g * 2 - 0.55); half3 moss = lerp(half3(0.060, 0.090, 0.026), half3(0.150, 0.170, 0.052), saturate(pale + 0.35 * drift2)); half soft = lerp(0.35, 0.85, near);
        base = lerp(base, moss * (0.75 + 0.5 * a.g * 2), m * soft * (w.skin == 14 ? 0.42 : 0.8)); gloss *= 1 - m * 0.8;
    }
    // ---- edges: the paint is off them, stone is rubbed pale, iron shines
    UNITY_BRANCH if (w.kind >= TW_EDGE)
    {
        half k = w.much * twSee(w.px, 0.05);
        if (w.kind == TW_DOOR)
        {
            // a door: rubbed round its handle by every hand that opened it, scuffed at its foot by every shoe
            float2 at = float2((w.across - 0.5) * 2, w.much * 2.4); float2 hand = (at - float2(0, 1.00)) / float2(0.085, 0.21); half foot = saturate(1 - at.y / 0.30); k = saturate(0.92 * exp(-dot(hand, hand)) + 0.80 * foot * foot + 0.06) * twSee(w.px, 0.08); base *= 1 - 0.20 * exp(-dot(hand, hand) * 0.35) * twSee(w.px, 0.3);
        }
        if (w.skin == 8) { half bare = smoothstep(1.02 - 0.75 * k, 1.09 - 0.75 * k, wear + 0.10); half3 wood = half3(0.36, 0.235, 0.135) * (0.55 + 0.9 * a.g); half rim = smoothstep(0.90 - 0.75 * k, 1.02 - 0.75 * k, wear + 0.10) * (1 - bare); base = lerp(base * (1 + rim * 0.22 * k), wood, bare * 0.9); gloss *= 1 - 0.8 * bare; ao *= 1 - rim * 0.15 * k; }
        else if (w.skin == 11) { half bare = smoothstep(1.05 - 0.7 * k, 1.12 - 0.7 * k, wear + 0.10); base = lerp(base, max(base * 1.9, half3(0.16, 0.135, 0.11)), bare * 0.8); }
        else if (w.skin < 5 || w.skin == 9 || w.skin == 15) { half worn = k * (0.35 + 0.65 * smoothstep(0.35, 0.7, wear)); base *= 1 + 0.26 * worn; }
    }
}
#endif
