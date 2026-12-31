// The land's matter close by (World/LandSkin.cs hands over the pictures; Art/overhaul/land/matter.py makes them): sixteen kinds of ground (and a road's asphalt and a field's tilled soil), each with
// its own colors, height and relief. What lies at a spot is a mix of kinds (WildLand.hlsl: LandMix), each with the color it has there; the three
// there is most of are drawn, and the one that stands highest at a point wins it: grass comes up between stones, sand fills what is low. Every picture
// is, on average, exactly the color it is given, so from far off, where nothing of it can be seen any more, the land is what the colors alone say.
#ifndef TG_LAND_MATTER
#define TG_LAND_MATTER
TEXTURE2D_ARRAY(_TgLandA); TEXTURE2D_ARRAY(_TgLandB); SAMPLER(sampler_TgLandA); half4 _TgLand;      // x: how far the pictures have come up (0: the colors alone)
// how wide each one's square lies on the ground, and how deep it goes, in meters (matter.py says the same)
static const float LandWide[18] = { 1.8, 1.5, 1.7, 1.5, 2.6, 2.8, 1.9, 2.6, 4.2, 3.6, 5.0, 3.2, 2.2, 3.6, 2.4, 3.4, 2.4, 2.3 };
static const float LandDeep[18] = { 0.055, 0.060, 0.050, 0.040, 0.045, 0.035, 0.070, 0.030, 0.10, 0.20, 0.42, 0.17, 0.045, 0.040, 0.050, 0.080, 0.012, 0.075 };
static const float LandRound[18] = { 0.30, 0.45, 0.70, 0.40, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 0.45, 1, 0, 1 };      // (how much of that is to be seen aslant: thin blades and needles would fray)

static int landEarth = 5;      // (what is drawn for trodden earth just here: 17 where it is a tilled bed)
struct Matter { half3 tint; half high; half2 lean; half open, mark; };      // (tint 1: just the color it is given; lean: which way it slopes, over its square's own two sides)
Matter landBare() { Matter r; r.tint = 1; r.high = 0.5; r.lean = 0; r.open = 1; r.mark = 0; return r; }
Matter landRead(half4 a, half4 b) { Matter r; r.tint = a.rgb * 4; r.high = a.a; r.lean = b.rg * 2 - 1.00392; r.open = b.b; r.mark = b.a; return r; }

// Its square never shows: two places of it take turns over the land, in patches with uneven borders, and where they meet the higher one wins.
void landTurns(int k, float2 p, out float2 at0, out float2 at1, out half f)
{
    float n = tn2(p * 0.31 + k * 7.7) * 0.7 + tn2(p * 0.83 + k * 3.1) * 0.3; float l = n * 9.0, i = floor(l); f = l - i;
    at0 = frac(float2(0.7549, 0.5698) * (i + k)); at1 = frac(float2(0.7549, 0.5698) * (i + 1 + k)); if (k == 10) { at0.y = 0; at1.y = 0; }      // (the beds of a cliff go on level)
}
Matter landTake(int k, float2 p, float2 gx, float2 gy)
{
    float s = 1.0 / LandWide[k]; float2 u = p * s, a0, a1; half f; landTurns(k, p, a0, a1, f); gx *= s; gy *= s; half t = smoothstep(0.38, 0.62, f);
    Matter r, q; r = landBare(); q = r;
    UNITY_BRANCH if (t < 0.999) r = landRead(SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, u + a0, k, gx, gy), SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, u + a0, k, gx, gy));
    UNITY_BRANCH if (t > 0.001) q = landRead(SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, u + a1, k, gx, gy), SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, u + a1, k, gx, gy));
    t = smoothstep(0.3, 0.7, t + (t > 0.001 && t < 0.999 ? (q.high - r.high) * 0.9 : 0));
    r.tint = lerp(r.tint, q.tint, t); r.high = lerp(r.high, q.high, t); r.lean = lerp(r.lean, q.lean, t) * _TgLand.x; r.open = lerp(r.open, q.open, t); r.mark = lerp(r.mark, q.mark, t); r.tint = lerp(1, r.tint, _TgLand.x); r.open = lerp(1, r.open, _TgLand.x); return r;
}
// (the same looked at once, for what is broken anyway)
Matter landGlance(int k, float2 p, float2 gx, float2 gy) { float s = 1.0 / LandWide[k]; Matter r = landRead(SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, p * s, k, gx * s, gy * s), SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, p * s, k, gx * s, gy * s)); r.tint = lerp(1, r.tint, _TgLand.x); r.lean *= _TgLand.x; r.open = lerp(1, r.open, _TgLand.x); return r; }
// Seen aslant, what stands up hides what lies behind it: how far the spot one sees is from the spot on the level (in meters over the ground)
float2 landAslant(int k, float2 p, float3 toEyes, float2 gx, float2 gy, half much)
{
    float s = 1.0 / LandWide[k]; float2 a0, a1; half f; landTurns(k, p, a0, a1, f); float2 u = p * s + (f > 0.5 ? a1 : a0); gx *= s; gy *= s;
    float2 way = -toEyes.xz / max(toEyes.y, 0.22) * (LandDeep[k] * much); const int Steps = 7; float h = 1, was = 1, high = 1, highWas = 1;
    [unroll] for (int i = 1; i <= Steps; i++) { was = h; highWas = high; h = 1 - (float)i / Steps; high = SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, u + way * s * (1 - h), k, gx, gy).a; if (high >= h) break; }
    float over = high - h, under = was - highWas; float t = saturate(under / max(over + under, 1e-4)); return way * (1 - lerp(was, h, t));
}

#ifdef TG_WILD_LAND
// the kinds there is most of: which, and how much (what is left of the others taken off, so that none comes or goes at once)
void landMost(LandMix x, out int3 k, out half3 w)
{
    half4 best = -1; int4 at = 0;
    [unroll] for (int i = 0; i < 16; i++) { half v = x.m[i].a; if (v > best.x) { best = half4(v, best.xyz); at = int4(i, at.xyz); } else if (v > best.y) { best = half4(best.x, v, best.yz); at = int4(at.x, i, at.yz); } else if (v > best.z) { best = half4(best.xy, v, best.z); at = int4(at.xy, i, at.z); } else if (v > best.w) best.w = v; }
    k = at.xyz; w = max(best.xyz - max(best.w, 0), 0); w /= max(w.x + w.y + w.z, 1e-4);
}

// What one sees of the ground at a spot: its color there (as light), which way it faces, how open it lies.
struct LandSeen { half3 col; half3 n; half open, high; half3 flat_; };
LandSeen landSeen(LandMix x, float3 ws, float2 fold, half3 n, float away, float3 toEyes)
{
    LandSeen o; half4 all = 0; [unroll] for (int i = 0; i < 16; i++) all += x.m[i]; o.flat_ = srgb(all.rgb / max(all.a, 1e-4)); o.col = o.flat_; o.n = n; o.open = 1; o.high = 0.5;
    UNITY_BRANCH if (_TgLand.x < 0.002 || away > 420) return o;
    int3 k; half3 w; landMost(x, k, w); float3 dx = ddx(ws), dy = ddy(ws); float2 p = ws.xz;
    // (from here on it lies there in the round, as far as the eye can tell)
    half round_ = 1 - smoothstep(9, 17, away); int kx = k.x == 5 ? landEarth : k.x; UNITY_BRANCH if (round_ > 0.01 && k.x != 10 && n.y > 0.6) p += landAslant(kx, p, toEyes, dx.xz, dy.xz, _TgLand.x * LandRound[kx] * round_ * w.x * smoothstep(0.6, 0.8, n.y));
    half3 h, open, c[3] = { half3(0, 0, 0), half3(0, 0, 0), half3(0, 0, 0) }, lean[3] = { half3(0, 0, 0), half3(0, 0, 0), half3(0, 0, 0) }; half2 side = n.xz * n.xz; side *= side; half fromX = smoothstep(0.35, 0.65, side.x / max(side.x + side.y, 1e-4));
    // (a cliff: its beds dip a little this way and that; it is looked at from two sides, whichever it faces, the second of them in a fourth round)
    float dip = fold.x, dipX = ddx(dip), dipY = ddy(dip); int cliff = k.x == 10 ? 0 : k.y == 10 ? 1 : k.z == 10 ? 2 : -1; half3 tint[3] = { half3(1, 1, 1), half3(1, 1, 1), half3(1, 1, 1) }; half2 more[3] = { half2(0.5, 1), half2(0.5, 1), half2(0.5, 1) };      // (more: how high, how open)
    [loop] for (int j = 0; j < 4; j++)
    {
        int e = j < 3 ? j : cliff; if (e < 0) continue; int q = k[e]; half share = 1; float2 at = p, gx = dx.xz, gy = dy.xz; bool other = false;
        if (q == 10) { other = (j == 3) != (fromX > 0.5); share = other ? fromX : 1 - fromX; at = float2(other ? ws.z : ws.x, dip); gx = float2(other ? dx.z : dx.x, dipX); gy = float2(other ? dy.z : dy.x, dipY); }
        UNITY_BRANCH if (w[e] > 0.004 && share > 0.01)
        {
            Matter m = landBare(); half bed = q == 10 ? fold.y : 1; UNITY_BRANCH if (bed > 0.01) m = landTake(q == 5 ? landEarth : q, at, gx, gy);
            // (where a cliff shows no beds it is broken rock)
            UNITY_BRANCH if (bed < 0.99) { Matter b = landGlance(9, float2(at.x, ws.y), float2(gx.x, dx.y), float2(gy.x, dy.y)); half t = smoothstep(0.3, 0.7, bed + (m.high - b.high) * 0.5 * step(0.01, bed)); m.tint = lerp(b.tint, m.tint, t); m.high = lerp(b.high, m.high, t); m.lean = lerp(b.lean, m.lean, t); m.open = lerp(b.open, m.open, t); }
            half3 l = q == 10 ? (other ? half3(0, m.lean.y, m.lean.x) : half3(m.lean.x, m.lean.y, 0)) : half3(m.lean.x, 0, m.lean.y);
            tint[e] += (m.tint - 1) * share; more[e] += (half2(m.high, m.open) - half2(0.5, 1)) * share; lean[e] += l * share;
        }
    }
    [unroll] for (int j2 = 0; j2 < 3; j2++) { half4 own = x.m[k[j2]]; c[j2] = srgb(own.rgb / max(own.a, 1e-4)) * tint[j2]; }
    h = half3(more[0].x, more[1].x, more[2].x); open = half3(more[0].y, more[1].y, more[2].y);
    // the highest wins, softly where it is far
    half soft = lerp(0.14, 1.1, smoothstep(5, 75, away)); half3 b3 = w * 1.35 + (h - 0.5) * 0.75 * saturate(w * 5); half top = max(b3.x, max(b3.y, b3.z)) - soft; b3 = max(b3 - top, 0) * saturate(w * 40); b3 = lerp(b3 / max(b3.x + b3.y + b3.z, 1e-4), w, smoothstep(120, 300, away));
    half3 there3 = 1 - half3(smoothstep(LandWide[k.x] * 9, LandWide[k.x] * 48, away), smoothstep(LandWide[k.y] * 9, LandWide[k.y] * 48, away), smoothstep(LandWide[k.z] * 9, LandWide[k.z] * 48, away));      // (each only while its square is wide enough to be told apart: before one could see it come again and again, it is the quiet color it is on average)
    half there = dot(there3, b3); o.col = lerp(o.flat_, c[0] * b3.x + c[1] * b3.y + c[2] * b3.z, there); half3 lo = lean[0] * b3.x + lean[1] * b3.y + lean[2] * b3.z; o.open = lerp(1, dot(open, b3), there); o.high = dot(h, b3); o.n = normalize(n + lo * there); return o;
}


// The big shapes of bare rock, as a painter puts them down: broken faces seventy and two hundred and sixty meters wide, each with its own light and shade, seen from
// as far as they can be; and the beds as an accent on them, near by and only here and there.
struct LandBig { half3 tint; half3 lean, face; half open; };
LandBig landBig(float3 ws, float2 fold, half3 n, float away)
{
    LandBig o; o.tint = 1; o.lean = 0; o.face = 0; o.open = 1; half3 much3 = _TgLand.x * half3(smoothstep(6, 40, away) * (1 - smoothstep(200, 650, away)) * fold.y, smoothstep(12, 70, away) * (1 - smoothstep(1800, 4200, away)), smoothstep(60, 320, away) * (1 - smoothstep(7000, 13000, away)));
    UNITY_BRANCH if (much3.x + much3.y + much3.z < 0.01) return o; float3 dx = ddx(ws), dy = ddy(ws); float fx = ddx(fold.x), fy = ddy(fold.x); half2 side = n.xz * n.xz; side *= side; half t = smoothstep(0.3, 0.7, side.x / max(side.x + side.y, 1e-4));
    // (six looks at most: at three sizes, from two sides)
    [loop] for (int i = 0; i < 6; i++)
    {
        int size = i >> 1; bool other = (i & 1) == 1; half much = (size == 0 ? much3.x : size == 1 ? much3.y : much3.z) * (other ? t : 1 - t);
        UNITY_BRANCH if (much > 0.01)
        {
            float a = other ? ws.z + 13.7 : ws.x, ax = other ? dx.z : dx.x, ay = other ? dy.z : dy.x;
            UNITY_BRANCH if (size == 0)
            {
                const float s = 1 / 52.0; float2 u = float2(a, fold.x) * s, gx = float2(ax, fx) * s, gy = float2(ay, fy) * s; half4 c = SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, u, 10, gx, gy), b = SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, u, 10, gx, gy);
                half2 l = b.rg * 2 - 1.00392; o.lean += (other ? half3(0, l.y, l.x) : half3(l.x, l.y, 0)) * (much * 0.5); o.tint *= lerp(1, c.rgb * 4, much * 0.42); o.open *= lerp(1, b.b, much * 0.6);
            }
            else
            {
                // (the picture of broken rock, its cracks blurred away: planes that lean this way and that)
                float s = size == 1 ? 1 / 74.0 : 1 / 263.0; float2x2 turn = size == 1 ? float2x2(0.94, 0.34, -0.34, 0.94) : float2x2(0.85, -0.53, 0.53, 0.85); float2 u = mul(turn, float2(a, ws.y)) * s, gx = mul(turn, float2(ax, dx.y)) * s, gy = mul(turn, float2(ay, dy.y)) * s; float wide = max(length(gx), length(gy)), k = max(1, 0.012 / max(wide, 1e-6));
                half2 l = mul(SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, u, 9, gx * k, gy * k).rg * 2 - 1.00392, turn); o.face += (other ? half3(0, l.y, l.x) : half3(l.x, l.y, 0)) * (much * (size == 1 ? 1.5 : 1.9));
            }
        }
    }
    half tone = tn2(float2(dot(ws.xz, float2(0.8, 0.6)) + ws.y * 0.35, ws.y * 1.15 - dot(ws.xz, float2(0.2, -0.3))) * 0.0105) * 0.6 + tn2(float2(dot(ws.xz, float2(0.6, -0.8)), ws.y) * 0.031 + 7.7) * 0.4; o.tint *= lerp(half3(1, 1, 1), lerp(half3(0.76, 0.77, 0.88), half3(1.12, 1.07, 1.00), smoothstep(0.30, 0.70, tone)), max(much3.y, much3.z));
    return o;
}
#endif

// Each of the high summits its own mountain, though their heights are much alike: gullies and ribs that run down from its top, few and broad on one and many and
// sharp on another, its own stone, its own line of snow. (x, z, how far it reaches, from what height the snow stays)
#ifdef TG_WILD_LAND
static const float4 LandPeaks[9] = { float4(3912, -112, 900, 700), float4(4080, -776, 520, 470), float4(4272, -1312, 520, 9999), float4(4152, -2032, 520, 9999), float4(4016, 400, 440, 430), float4(3456, 144, 400, 470), float4(3528, -472, 380, 440), float4(4392, -312, 420, 9999), float4(5224, -5040, 800, 9999) };
static const half4 LandPeakStone[9] = { half4(1.02, 1.00, 0.98, 2.2), half4(0.50, 0.58, 0.78, 1.5), half4(1.16, 0.92, 0.74, 3.6), half4(0.96, 0.92, 0.92, 2.6), half4(0.66, 0.74, 0.76, 2.8), half4(1.08, 1.06, 1.02, 1.7), half4(0.60, 0.60, 0.74, 3.8), half4(1.05, 0.92, 0.84, 2.7), half4(1, 1, 1, 3.4) };      // (its stone's tone; how many ribs)
struct LandPeak { half3 tint, lean; half cap; };
half landRibs(float a, float r, float n, float k) { float2 d; sincos(a + r * 0.0007 * (frac(k * 0.37) - 0.5), d.y, d.x); return (1 - abs(2 * tn2(d * n + k * 7.3 + r * float2(0.0052, -0.0031)) - 1)) * 0.80 + (1 - abs(2 * tn2(d * n * 2.7 + k * 3.1 + r * float2(-0.0125, 0.0150)) - 1)) * 0.20; }
LandPeak landPeak(float3 ws, half3 n, float away)
{
    LandPeak o; o.tint = 1; o.lean = 0; o.cap = 0; float2 best = 0; int at = 0;
    [unroll] for (int i = 0; i < 9; i++) { float2 q = (ws.xz - LandPeaks[i].xy) / LandPeaks[i].z; float w = 1 - dot(q, q); if (w > best.x) { best = float2(w, best.x); at = i; } else best.y = max(best.y, w); }
    half much = smoothstep(0, 0.35, best.x) * smoothstep(0, 0.22, best.x - best.y) * (1 - smoothstep(8000, 14000, away)); UNITY_BRANCH if (much < 0.01) return o;
    float2 q = ws.xz - LandPeaks[at].xy; float r = max(length(q), 1), a = atan2(q.y, q.x), n_ = LandPeakStone[at].w; q /= r; half h0 = landRibs(a - 0.03, r, n_, at), h1 = landRibs(a + 0.03, r, n_, at), h = (h0 + h1) * 0.5;
    o.lean = half3(q.y, 0, -q.x) * (clamp((h1 - h0) / 0.06 * 0.30, -1.0, 1.0) * much * smoothstep(20, 280, r)); o.tint = lerp(half3(1, 1, 1), LandPeakStone[at].rgb * lerp(0.88, 1.08, smoothstep(0.25, 0.80, h)), much);
    o.cap = smoothstep(-45, 60, ws.y - LandPeaks[at].w + (0.55 - h) * 230 + (tn2(ws.xz * 0.021) - 0.5) * 70) * much; return o;      // (the snow reaches further down in the gullies)
}
#endif

// A rock, a tor, a column that stands on the land (Flora.shader): the same broken gray stone on it from three sides, in its own color; damp and dark at
// the foot, so that it sits in the ground; moss settling on what is level of gray stone (not on red, not on snow or ice). up: how far up it, 0 to 1.
// Gives its color with the small shapes' light and shade already in it, soft, so that nothing of it turns over in steps.
half3 tgStone(half3 base, float3 ws, half3 n, half up)
{
    float away = distance(ws, _WorldSpaceCameraPos); half there = _TgLand.x * (1 - smoothstep(35, 130, away)); half gray = 1 - smoothstep(0.10, 0.30, (max(base.r, max(base.g, base.b)) - min(base.r, min(base.g, base.b))) / max(max(base.r, max(base.g, base.b)), 0.02)), pale = smoothstep(0.70, 0.82, base.g); base *= lerp(lerp(0.80, half3(0.60, 0.61, 0.62), gray), 1, pale);      // (deeper than it is painted: beside grass and bark it stood there like chalk)
    half damp = 1 - smoothstep(0.02, 0.20, up + (tn2(ws.xz * 1.3 + ws.y) - 0.5) * 0.10); half high = 0.5; half3 lean = 0;
    UNITY_BRANCH if (there > 0.01)
    {
        half3 w = n * n; w *= w; w /= w.x + w.y + w.z; float3 dx = ddx(ws), dy = ddy(ws); half3 tint = 0; half open = 0, sum = 0; high = 0; const float s = 1 / 2.7;
        [loop] for (int i = 0; i < 3; i++)
        {
            half t = i == 0 ? w.x : i == 1 ? w.y : w.z; UNITY_BRANCH if (t > 0.06)
            {
                float2 u = (i == 0 ? ws.zy : i == 1 ? ws.xz : ws.xy + 1.31) * s, gx = (i == 0 ? dx.zy : i == 1 ? dx.xz : dx.xy) * s, gy = (i == 0 ? dy.zy : i == 1 ? dy.xz : dy.xy) * s;
                Matter m = landRead(SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandA, sampler_TgLandA, u, 9, gx, gy), SAMPLE_TEXTURE2D_ARRAY_GRAD(_TgLandB, sampler_TgLandA, u, 9, gx, gy));
                tint += m.tint * t; open += m.open * t; high += m.high * t; lean += (i == 0 ? half3(0, m.lean.y, m.lean.x) : i == 1 ? half3(m.lean.x, 0, m.lean.y) : half3(m.lean.x, m.lean.y, 0)) * t; sum += t;
            }
        }
        sum = max(sum, 0.01); tint /= sum; lean /= sum; high /= sum; open /= sum; lean -= n * dot(lean, n); half r = clamp(dot(lean, _MainLightPosition.xyz) * 0.75 + lean.y * 0.35, -0.55, 0.45);
        half much = there * lerp(1, 0.45, pale); base *= lerp(1, tint, much * 0.9) * (1 + r * much * half3(1.0, 0.94, 0.78)) * lerp(1, lerp(half3(0.42, 0.38, 0.50), half3(1, 1, 1), open), much);
    }
    half moss = smoothstep(0.62, 0.92, n.y + lean.y * 0.25 + (tn2(ws.xz * 0.8 + 3.3) - 0.5) * 0.5 + (high - 0.5) * 0.3) * gray * (1 - pale) * 0.75; moss = max(moss, damp * gray * (1 - pale) * smoothstep(0.35, 0.7, tn2(ws.xz * 0.9 + 7.7)) * 0.55);
    base = lerp(base, srgb(half3(0.420, 0.530, 0.265)) * (0.70 + 0.6 * high), moss); return base * lerp(half3(1, 1, 1), half3(0.62, 0.60, 0.64), damp * (1 - pale * 0.7));
}
#endif
