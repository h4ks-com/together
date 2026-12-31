// Together: one blade of grass, from the number of its place on the land to all there is to know of it: where it stands, how tall, which way
// it looks, how it leans, in what colors. The same place has the same blade every time. GrassGrow.compute asks this for all the land round
// the eye and keeps what can be seen; where a graphics card can't do that, Grass.shader asks it itself (_GR_PLAIN).
// The lots lie over each other, each half as close as the one before and reaching two and a half times as far (World/Grass.cs: Lots). Every blade has
// its whole height wherever one sees it from, and stands where it stands. Toward its lot's end, each at a distance of its own, it only grows thinner than a
// dot of the picture and is gone, while the coarser lots, which stood there all along, are broader for it. The two coarsest are tufts from far off.
// Include Wind.hlsl (and before it whatever has TEXTURE2D) first.
#ifndef TG_GRASS_BLADE
#define TG_GRASS_BLADE
Texture2D<float> _GrHighN, _GrHighW, _GrHighF; Texture2D _GrMoreF; Texture2D _GrRootN, _GrTipN, _GrMoreN, _GrWaysN, _GrMoreW, _GrWaysW, _GrTread; SamplerState sampler_GrRootN;
#ifndef TG_GRASS_FAR
Texture2D _GrRootW, _GrTipW, _GrBloomW, _GrRootF, _GrTipF, _GrBloomF; float4 _GrAtW, _GrAtF, _GrStand;
#endif
float4 _GrAtN;              // the near picture's middle (x, z), how far it is good for (m), is it there
Texture2D _GrLawn; float4 _GrLawnAt, _GrHome;      // where the lawns at home lie open (World/GrassLawn.cs); its middle (x, z), how far it is good for, how much of it is let be seen; and the home street's land (x, z from, x, z to)
float4 _GrTreadAt;          // the picture of what is trodden down: its middle, half as wide as it is, is it there
float4 _GrEye;              // whose surroundings these are (x, y, z), and how much of the fine lots stands (w)
float4 _GrFeet;             // where my own character stands (for a card that keeps no picture of what is trodden), w: 1 if that is asked for
float _GrTime;
float4 _GrLots[7];          // (the sixth: only on short lawns, right by the eye; the seventh: tufts to the end of sight) how far one blade is from the next (m), how far the lot goes (m), how many of its blades may be stalks, its own number
#define GR_NEAR_CELL 0.5
#define GR_NEAR_SIZE 224
#define GR_WIDE_CELL 2.0
#define GR_WIDE_SIZE 320
#define GR_FAR_CELL 4.0
#define GR_FAR_SIZE 320
#define GR_TREAD_SIZE 384

struct GrBlade
{
    float3 foot; float high, wide, canopy;      // where it stands; how long, how wide it is; how tall the grass is there (m)
    float face, luck; float2 lean;              // which way it looks (turns); how far its end leans over and which way (radians)
    half3 low, tip, mean; half2 n;              // its color at the root, at the tip; the meadow's as a whole there; how the land slopes
    half here;                                  // how much of its width it has (it comes and goes by that alone)
    half stalk, glow, gust;                     // is it a stalk with a head of seeds; does its tip glow (ember grass); the gust it stands in
};
struct GrPacked { float3 foot; uint a, b, c, d, e, f, g; };

// ---- chance
uint3 gr_mix(uint3 v) { v = v * 1664525u + 1013904223u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; return v; }
float3 gr_rnd(int2 c, uint seed) { return (float3)(gr_mix(uint3((uint)(c.x + 1000000), (uint)(c.y + 1000000), seed)) >> 8) * (1.0 / 16777216.0); }

#ifndef TG_TOWN_LIGHT
float th2(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.y); }      // (TownLight.hlsl's own)
float tn2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(th2(i), th2(i + float2(1, 0)), f.x), lerp(th2(i + float2(0, 1)), th2(i + float2(1, 1)), f.x), f.y); }
#endif

#include "GrassStroke.hlsl"

// ---- to a few whole numbers and back (colors by their roots, so that dark ones keep their steps)
uint gr_8(float4 v) { uint4 u = (uint4)(saturate(v) * 255.0 + 0.5); return u.x | u.y << 8 | u.z << 16 | u.w << 24; }
float4 gr_un8(uint v) { return float4(v & 255, v >> 8 & 255, v >> 16 & 255, v >> 24) / 255.0; }
uint gr_h2(float a, float b) { return f32tof16(a) | f32tof16(b) << 16; }
GrPacked grClose(GrBlade b)
{
    GrPacked p; p.foot = b.foot; p.a = gr_h2(b.high, b.wide); p.b = gr_h2(b.lean.x, b.lean.y); p.c = gr_h2(b.canopy, b.gust); p.d = gr_8(float4(sqrt(saturate(b.low)), b.stalk)); p.e = gr_8(float4(sqrt(saturate(b.tip)), b.glow)); p.f = gr_8(float4(sqrt(saturate(b.mean)), b.luck)); p.g = gr_8(float4(b.n * 0.5 + 0.5, b.face, b.here)); return p;
}
GrBlade grOpen(GrPacked p)
{
    GrBlade b; b.foot = p.foot; b.high = f16tof32(p.a); b.wide = f16tof32(p.a >> 16); b.lean = float2(f16tof32(p.b), f16tof32(p.b >> 16)); b.canopy = f16tof32(p.c); b.gust = f16tof32(p.c >> 16);
    float4 q = gr_un8(p.d); b.low = q.rgb * q.rgb; b.stalk = q.a; q = gr_un8(p.e); b.tip = q.rgb * q.rgb; b.glow = q.a; q = gr_un8(p.f); b.mean = q.rgb * q.rgb; b.luck = q.a; q = gr_un8(p.g); b.n = q.xy * 2 - 1; b.face = q.z; b.here = q.w; return b;
}

// ---- the land's pictures
// (a height between four spots, by hand: some graphics cards can't do that for whole numbers of this size themselves)
float gr_high4(Texture2D<float> t, float2 xz, float cell, int size)
{
    float2 p = xz / cell; int2 i = (int2)floor(p); float2 f = p - i; int2 a = ((i % size) + size) % size, b = (a + 1) % size;
    return lerp(lerp(t.Load(int3(a.x, a.y, 0)), t.Load(int3(b.x, a.y, 0)), f.x), lerp(t.Load(int3(a.x, b.y, 0)), t.Load(int3(b.x, b.y, 0)), f.x), f.y);
}
bool gr_isNear(float2 xz) { float2 q = abs(xz - _GrAtN.xy); return _GrAtN.w > 0 && max(q.x, q.y) < _GrAtN.z; }
bool gr_isWide(float2 xz) { float2 q = abs(xz - _GrAtW.xy); return _GrAtW.w > 0 && max(q.x, q.y) < _GrAtW.z; }
float grHigh(float2 xz) { return gr_isNear(xz) ? gr_high4(_GrHighN, xz, GR_NEAR_CELL, GR_NEAR_SIZE) : gr_isWide(xz) ? gr_high4(_GrHighW, xz, GR_WIDE_CELL, GR_WIDE_SIZE) : gr_high4(_GrHighF, xz, GR_FAR_CELL, GR_FAR_SIZE); }

float grEnd(float reach, float luck) { return reach * (0.36 + 0.62 * luck); }

// what is trodden down there: which way it is pushed, and how much (its length, 0 to 1)
float2 grTread(float2 xz)
{
    float2 q = abs(xz - _GrTreadAt.xy); float in_ = _GrTreadAt.w > 0.5 ? saturate((_GrTreadAt.z - max(q.x, q.y)) / 5) : 0; if (in_ <= 0) return 0;
    return _GrTread.SampleLevel(sampler_GrRootN, xz / (_GrTreadAt.z * 2), 0).xy * in_;
}

// the blade of a place, or none. cell: its place in its lot
bool grGrow(int2 cell, int lot, out GrBlade b)
{
    b = (GrBlade)0; float4 L = _GrLots[lot]; uint seed = (uint)L.w; float3 h = gr_rnd(cell, seed), k = gr_rnd(cell, seed + 57u), g = gr_rnd(cell, seed + 113u);
    float2 xz = (cell + 0.5 + (h.xy - 0.5) * 1.5) * L.x; float away = length(float3(xz - _GrEye.xz, _GrStand.z)), end = grEnd(L.y, h.z);      // (_GrStand.z: how high the eye is over the ground)
    if (away > end) return false;
    // ---- the tuft it belongs to: they are drawn together, look outward from its middle and share its height, color and way
    float2 c = xz / 0.46; int2 ci = (int2)floor(c - 0.5); float best = 9; float2 to = 0; int2 mine = ci;
    for (int q = 0; q < 4; q++) { int2 o = ci + int2(q & 1, q >> 1); float2 m = o + 0.15 + 0.7 * gr_rnd(o, 7001u).xy - c; float l = dot(m, m); if (l < best) { best = l; to = m; mine = o; } }
    float3 t = gr_rnd(mine, 7013u), t2 = gr_rnd(mine, 7027u); to *= 0.46;
    // ---- the ground
    float near = gr_isNear(xz) ? (1 - smoothstep(36, 46, away)) * _GrAtN.w : 0; bool wide = gr_isWide(xz), farp = lot > 5 || lot == 4 && away > 190 + 40 * k.z; if (farp) { float2 q = abs(xz - _GrAtF.xy); if (_GrAtF.w <= 0 || max(q.x, q.y) > _GrAtF.z) return false; near = 0; } else if (!wide) { if (near <= 0) return false; near = 1; }      // (the near picture gives way to the wide one by how far off a blade is, never at the picture's own edge)
    half4 root, tip, more, ways; float y; ways = 0; if (near > 0) ways = _GrWaysN.SampleLevel(sampler_GrRootN, (xz / GR_NEAR_CELL + 0.5) / GR_NEAR_SIZE, 0) * near; if (near < 1) ways += _GrWaysW.SampleLevel(sampler_GrRootN, (xz / GR_WIDE_CELL + 0.5) / GR_WIDE_SIZE, 0) * (1 - near);
    if (farp) ways = half4(0, 0.3, 0, 0);
    float clumps = saturate(ways.y * 4); xz += to * (0.04 * clumps + 0.48 * ways.y * (0.5 + 0.5 * k.x)) * saturate(1.3 - away / 60); float2 un = (xz / GR_NEAR_CELL + 0.5) / GR_NEAR_SIZE, uw = (xz / GR_WIDE_CELL + 0.5) / GR_WIDE_SIZE, uf = (xz / GR_FAR_CELL + 0.5) / GR_FAR_SIZE;
    // (at home: only where the lawn was found open, up to a finger's breadth from whatever lies there)
    float mown = 1, inside = 1; if (all(xz > _GrHome.xy) && all(xz < _GrHome.zw)) { float2 q = abs(xz - _GrLawnAt.xy); mown = smoothstep(0.55 + 0.25 * h.z, 1, _GrLawn.SampleLevel(sampler_GrRootN, (xz / 0.25 + 0.5) / 512, 0).r); inside = (1 - smoothstep(_GrLawnAt.z - 14, _GrLawnAt.z - 2, max(q.x, q.y))) * _GrLawnAt.w; if (mown * inside <= 0.01) return false; }
    if (farp) root = _GrRootF.SampleLevel(sampler_GrRootN, uf, 0); else if (near >= 1) root = _GrRootN.SampleLevel(sampler_GrRootN, un, 0); else { root = _GrRootW.SampleLevel(sampler_GrRootN, uw, 0); if (near > 0) root = lerp(root, _GrRootN.SampleLevel(sampler_GrRootN, un, 0), near); }
    float by = lerp(0.14, 0.60, saturate(ways.y * 2.5 - 1.5)), rank = frac(g.x * (1 - by) + t2.z * by), room = root.a - rank; if (room <= 0) return false;      // (thin grass goes by tufts, too)
    if (farp) { tip = _GrTipF.SampleLevel(sampler_GrRootN, uf, 0); more = _GrMoreF.SampleLevel(sampler_GrRootN, uf, 0); }
    else if (near >= 1) { tip = _GrTipN.SampleLevel(sampler_GrRootN, un, 0); more = _GrMoreN.SampleLevel(sampler_GrRootN, un, 0); }
    else
    {
        tip = _GrTipW.SampleLevel(sampler_GrRootN, uw, 0); more = _GrMoreW.SampleLevel(sampler_GrRootN, uw, 0);
        if (near > 0) { tip = lerp(tip, _GrTipN.SampleLevel(sampler_GrRootN, un, 0), near); more = lerp(more, _GrMoreN.SampleLevel(sampler_GrRootN, un, 0), near); }
    }
    // ---- how much of its width it has: it thins out toward its lot's end, in its place and at its whole height; the farthest tufts come in where the others have grown few
    float here = (1 - smoothstep(end * 0.70, end, away)) * _GrStand.x * mown * inside; if (lot > 5) here *= smoothstep(100 + 60 * k.x, 170 + 80 * k.x, away); if (here <= 0.02) return false;
    float tall = tip.a * 1.5; if (lot == 5) { here *= 1 - smoothstep(0.115, 0.15, tall); if (here <= 0.02) return false; }      // (only where it is short)
    float upright = 1 - saturate(tall * 6.5 - 0.5), tuft = ways.y, stiff = more.z; b.luck = k.y; half thickly = smoothstep(0.10, 0.60, root.a); b.canopy = max(tall * lerp(0.42, 1, thickly), 0.05);      // (where it stands thin the light gets down to its feet)
    b.here = here; b.stalk = g.y < ways.x * L.z ? 1 : 0; float own = lerp(0.60 + 0.52 * k.y, 0.72 + 0.42 * k.y, stiff) * lerp(1, 0.66 + 0.68 * t.x, 0.10 + 0.25 * clumps + 0.65 * tuft) * (0.55 + 0.45 * saturate(room * 5));
    if (b.stalk > 0.5) own = 1.22 + 0.42 * k.y; b.high = tall * own * (0.5 + 0.5 * mown); if (b.high < 0.012) return false;
    bool clover = lot < 2 && b.stalk < 0.5 && g.z < ways.z * 0.62, heads = false, petal = lot < 3 && b.stalk < 0.5 && !clover && frac(k.x * 13.7 + h.z * 5.1) < ways.w * (lot > 1 ? 0.10 : 0.035); if (petal) { b.stalk = 0.43; b.high = max(tall * (0.92 + 0.30 * k.y), 0.06); } if (clover) { b.stalk = 0.35; b.high = min(tall, 0.17) * (heads ? 1.15 : 0.62 + 0.42 * k.y); if (b.high < 0.012) return false; }      // (a leaf, or a head of flowers, on a thin stem)
    if (lot == 4 || lot > 5) b.stalk = lot > 5 ? 0.16 : 0.08;      // (how wide a tuft it is from far off: six times that, in meters)
    y = farp ? gr_high4(_GrHighF, xz, GR_FAR_CELL, GR_FAR_SIZE) : near > 0 ? gr_high4(_GrHighN, xz, GR_NEAR_CELL, GR_NEAR_SIZE) : 0; if (near < 1 && !farp) y = lerp(gr_high4(_GrHighW, xz, GR_WIDE_CELL, GR_WIDE_SIZE), y, near); b.foot = float3(xz.x, y, xz.y);
    b.wide = (0.0074 + 0.0056 * k.z) * (0.78 + 0.22 * saturate(tall / 0.30)) * (b.stalk > 0.5 ? 0.55 : 1) * (1 + 0.8 * smoothstep(L.y * 0.12, L.y * 0.36, away)) * lerp(1, 0.72, stiff) * lerp(0.66, 1, saturate(tall * 8 - 0.4));
    // ---- the way it looks and leans: out from its tuft's middle, over to its own side, with the wind; down where somebody treads
    // (as hair is combed: the way it lies turns slowly over the meadow, and blades that stand together lie together)
    float comb = (tn2(xz * 0.17 + 40) * 0.62 + tn2(xz * 0.61 + 9) * 0.38 - 0.5) * 5.2 + 0.527, own_ = k.x * 6.2832; float2 way = float2(cos(own_), sin(own_)), all = float2(cos(comb), sin(comb)), from = -to / max(length(to), 0.05);
    float2 lies = way * (0.10 + 0.34 * k.z) + all * (0.34 + 0.22 * k.y) + from * (0.12 * clumps + 0.46 * tuft); b.face = frac(atan2(lies.y, lies.x + 1e-5) / 6.2832 + 1);
    float gust = tgGust(xz); b.gust = gust; float roll = _TgGust.SampleLevel(sampler_TgGust, xz / 74.5 - _TgGustAt.zw * 2, 0).y, phase = t.z * 6.28 + k.y * 1.1, soft = lerp(1, 0.52, stiff);
    float2 lean = lies * lerp(1.05, 0.62, stiff) + TgWindWay.xz * soft * ((0.10 + gust * (0.62 + 0.55 * roll)) * (1 + 0.7 * _TgBlow) + (0.035 + 0.085 * gust) * sin(_GrTime * 1.25 + phase)) + float2(-0.5, 0.86) * soft * ((0.03 + 0.06 * gust) * sin(_GrTime * 0.87 + phase * 1.7));
    if (b.stalk > 0.5) lean = way * 0.16 + all * 0.10 + TgWindWay.xz * soft * (0.10 + gust * 0.62 + (0.05 + 0.10 * gust) * sin(_GrTime * 1.05 + phase));
    float far_ = length(lean); lean *= 1.75 * (1 - exp(-far_ / 1.75)) / max(far_, 1e-3);
    float2 tread = grTread(xz); if (_GrFeet.w > 0.5) { float2 off = xz - _GrFeet.xz; float l = length(off); tread += off / max(l, 0.05) * (saturate(1 - l / 0.75) * step(abs(_GrFeet.y - b.foot.y), 1.0)); }
    lean *= lerp(1, 0.42, upright); if (clover || petal) lean *= 0.55;
    float down = saturate(length(tread)); lean = lerp(lean, tread / max(down, 1e-3) * (1.42 + 0.14 * k.y), down * (0.90 + 0.10 * k.x)); b.lean = lean;
    // ---- its colors: its tuft a little another green than the next, its own a little of that; further off all alike; a far one may stand for the flowers there
    float alone = saturate(1.15 - away / 70), shift = (t2.x - 0.5) * 0.75 + (k.y - 0.5) * 0.75; b.n = more.xy * 2 - 1.0039216; b.low = root.rgb * lerp(half3(0.55, 0.66, 0.70), half3(0.20, 0.34, 0.42), smoothstep(0.04, 0.16, tip.a) * thickly);
    b.tip = tip.rgb * (1 + alone * (shift * half3(0.62, 0.26, -0.10) + (k.x - 0.5) * half3(0.22, 0.26, 0.24))); if (b.stalk > 0.5) b.tip = lerp(tip.rgb, half3(0.46, 0.38, 0.23), 0.55) * (1 + 0.25 * (k.z - 0.5)); b.glow = more.w;
    if (clover) { b.wide = heads ? 0.0085 : 0.0105 + 0.004 * k.z; b.tip = heads ? half3(0.52, 0.38, 0.43) : tip.rgb * half3(0.62, 0.92, 0.86) * (0.85 + 0.3 * k.y); }
    half4 bloom = 0; if (farp) bloom = _GrBloomF.SampleLevel(sampler_GrRootN, uf, 0); else if ((away > 30 || petal) && wide) bloom = _GrBloomW.SampleLevel(sampler_GrRootN, uw, 0);
    if (petal) { b.wide = 0.0070 + 0.003 * k.z; b.tip = bloom.rgb * (0.62 + 0.16 * k.y); } else if (lot > 1) b.tip = lerp(b.tip, bloom.rgb, 0.85 * smoothstep(0.0, 0.14, bloom.a * 0.5 * smoothstep(34, 66, away) - g.z));
    float down_ = saturate((_GrEye.y - b.foot.y) / max(distance(_GrEye.xyz, b.foot), 0.1)); half3 m = lerp(tip.rgb, root.rgb * half3(0.40, 0.58, 0.66), 0.16 + 0.16 * down_); half3 stroke = away > 13 ? grStrokes(xz, distance(_GrEye.xyz, b.foot), down_) : 1; b.mean = lerp(m, bloom.rgb, bloom.a * 0.34 * smoothstep(34, 66, away) * grDrift(stroke)) * stroke;      // (grMean's own sum, and grGround's)
    return true;
}
#endif
