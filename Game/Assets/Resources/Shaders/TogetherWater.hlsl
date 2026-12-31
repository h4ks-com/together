// Water's shared parts: the waves, the rings where something went in, the net of light on the bottom, and the lace of foam. Nothing in here is
// ever finer than the picture can hold: each wave, and each thread of the lace, is told how wide a dot of the picture is where it lies and is
// gone before it is as narrow as that.
#ifndef TG_WATER
#define TG_WATER
float4 _TgRip[12];      // x, z, when it began, how strong
float _TgWaterTime;
static float tgwLow = 0;  // (1: the eyes are just over the water, as somebody's who swims: every ripple passes close before them, so the short ones are gentler there)
float4 _TgWaterPace;     // xy: how fast one's own eyes go over the water (x, z, m a second; nought on foot), z: 0 to 1, how much of a ride that is; it comes and goes over two seconds; w: the same speed, on foot and swimming too (World/Water.cs)

float tgwHash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.y); }
float2 tgwHash2(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
float tgwNoise(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(tgwHash(i), tgwHash(i + float2(1, 0)), f.x), lerp(tgwHash(i + float2(0, 1)), tgwHash(i + 1), f.x), f.y); }

// ---- the waves one sees (what floats rides the swell alone: TgSwell below, the same sum as Water.Swell in C#)
struct TgWave
{
    float2 all, broad;      // how the water slopes, all of it; and only what is long (for what must lie on it in wide patches)
    float high, lost;       // how high, about -0.5 to 1; how much of the roughness was too fine for the picture here (it widens the light instead)
};
// n waves, the longest `longest` meters, each a good quarter shorter than the one before and slower than real ones: crests drawn together, wide flat
// troughs, every one bending the next, so that no row of them is ever straight. gx, gy: ddx and ddy of the place; steep: how steep
TgWave TgWaves(float2 p, float t, float longest, int n, float steep, float2 gx, float2 gy)
{
    TgWave o; o.all = 0; o.broad = 0; o.high = 0; o.lost = 0; float k = 6.2831853 / longest, w = 1.05 * pow(k, 0.42), high = 1, sum = 0;
    // (bent as a whole first, over a few wave lengths: a handful of long waves alone would lie like a woven cloth when one looks down on them from high up)
    float2 q = p, u = p / longest; q += longest * (1.15 * (float2(tgwNoise(u * 0.31 + 3.7), tgwNoise(u * 0.31 + 51.3)) - 0.5) + 0.55 * (float2(tgwNoise(u * 0.83 + 23.9 + t * 0.010), tgwNoise(u * 0.83 + 77.7 - t * 0.012)) - 0.5)); steep *= 0.55 + 0.9 * tgwNoise(u * 0.23 + 11.1);
    [loop] for (int i = 0; i < n; i++)
    {
        float turn = 0.527 + (frac(i * 0.6180340 + 0.31) - 0.5) * 2.7; float2 d; sincos(turn, d.y, d.x);
        float x = dot(d, q) * k - t * w + i * 2.3, dots = (abs(dot(d, gx)) + abs(dot(d, gy))) * k, there = 1 - smoothstep(0.65, 1.9, dots);
        // (from a ship or a boat the short waves run by under the rail, light, dark, light: those that would do so oftener than about once a second lie down, and widen the light instead; what runs along with her stays)
        there *= 1 - 0.85 * smoothstep(0.45, 1.0, k * 0.15915 * max(abs(dot(d, _TgWaterPace.xy)), 0.45 * length(_TgWaterPace.xy))); there *= 1 - 0.93 * tgwLow * smoothstep(0.5, 1.7, k);
        float e = exp(sin(x) - 1), g = e * cos(x); float2 s = d * (g * steep * there);
        o.all += s; o.broad += s * (smoothstep(16, 6, k) * smoothstep(0.42, 0.16, dots)); o.high += (e - 0.466) * there * high; o.lost += (1 - there) * steep * steep * 0.12; sum += high;
        q += d * (g * 0.42 / k); k *= 1.31; w *= 1.12; high *= 0.80;
    }
    o.high *= 3.2 / max(sum, 1e-3); return o;
}

// rings spreading from where things went in; w: the crest, for a bright line
float3 TgRings(float2 p)
{
    float3 o = 0;
    for (int i = 0; i < 12; i++)
    {
        float4 r = _TgRip[i];
        float age = _TgWaterTime - r.z;
        if (r.w <= 0 || age > 4) continue;
        float2 d = p - r.xy; float l = max(length(d), 1e-3);
        float front = age * 1.7;
        float x = l - front;
        float w = r.w * exp(-x * x * 5.0) * exp(-age * 1.15) / (1 + l * 0.35);
        float c = cos(x * 11.0);
        o.xy += d / l * c * w; o.z += saturate(c) * w;
    }
    return o;
}
// the swell of open water: height, for a wave this big
float TgSwell(float2 p, float t, float amp)
{
    return amp * (sin(dot(p, float2(0.083, 0.041)) + t * 0.7) * 0.5 + sin(dot(p, float2(-0.056, 0.104)) + t * 0.9) * 0.3 + sin(dot(p, float2(0.19, -0.12)) + t * 1.3) * 0.2);
}

// cells that drift about: how far it is to the border between two of them (0 on it)
float tgwCells(float2 p, float t)
{
    float2 c = floor(p), f = p - c; float a = 9, b = 9;
    [loop] for (int k = 0; k < 9; k++)
    {
        float2 g = float2((uint)k % 3, (uint)k / 3) - 1, h = tgwHash2(c + g), r = g + 0.5 + 0.40 * sin(t + 6.2831853 * h) - f; float d = dot(r, r); b = min(b, max(a, d)); a = min(a, d);
    }
    return sqrt(b) - sqrt(a);
}
// the net of light the waves throw on the bottom: two nets that slide over each other, bright where both are; fuzzy (0 to 1): how far under it lies
// (dot_: how wide a dot of the picture is there, in meters; asked for outside of any branch)
float TgCaustic(float2 p, float t, float fuzzy, float dot_)
{
    float2 w = float2(tgwNoise(p * 0.9 + t * 0.21), tgwNoise(p * 0.9 + 17.3 - t * 0.19)) - 0.5; p += w * 0.62 + 0.22 * (float2(tgwNoise(p * 2.6 - t * 0.3), tgwNoise(p * 2.6 + 31.0 + t * 0.27)) - 0.5);
    float a = tgwCells(p * 1.15 + float2(0.05, 0.03) * t, t * 0.42), b = tgwCells(p.yx * 1.55 + 9.1 - float2(0.04, 0.06) * t, t * 0.38 + 2);
    float k = lerp(5.6, 2.6, fuzzy), net = exp(-a * k) * 0.62 + exp(-b * k) * 0.38, both = exp(-(a + b) * k * 0.55); net = net * net * 0.75 + both * both * 0.65;
    return lerp(saturate(net), 0.22, smoothstep(0.10, 0.42, dot_));
}
float tgwDot(float2 p) { float2 w = fwidth(p); return max(w.x, w.y); }

// foam, as it lies on water: much (0 to 1) says how thick it is; thick it is whole, and as it thins round holes open in it, big and small, until only threads are
// left between them, and then crumbs, and then nothing
float2 tgwHoles(float2 p, float t)      // x: how far out of the nearest hole (each has a size of its own); y: how far it is to the border between two
{
    float2 c = floor(p), f = p - c; float a = 9, b = 9, m = 9;
    [loop] for (int k = 0; k < 9; k++)
    {
        float2 g = float2((uint)k % 3, (uint)k / 3) - 1, h = tgwHash2(c + g), r = g + 0.5 + 0.36 * sin(t + 6.2831853 * h) - f; float d = length(r) / (0.62 + 0.62 * frac(h.x * 7.3 + h.y * 3.1)); b = min(b, max(a, d)); a = min(a, d);
    }
    return float2(a, b - a);
}
// x: how much of it lies there; y: how thick it is, for its light and shade (0: a skin of bubbles, 1: a white heap)
float2 TgLace(float2 p, float t, float much, float wide, float dot_)
{
    float2 q = p / wide; float dots = dot_ / wide; q += 0.80 * (float2(tgwNoise(q * 0.7 + 3.1), tgwNoise(q * 0.7 + 41.7)) - 0.5) + 0.26 * (float2(tgwNoise(q * 2.3 + 13.1), tgwNoise(q * 2.3 + 71.7)) - 0.5);
    float2 a = tgwHoles(q, t), b = tgwHoles(q * 2.9 + 5.3, t * 1.2 + 1); float torn = tgwNoise(q * 0.9 + 8) - 0.5;
    float l = saturate(0.74 * saturate(a.x * 1.05) + 0.28 * (1 - saturate(a.y * 1.5)) - 0.20 * (1 - saturate(b.x * 1.25)) + 0.10 * (1 - saturate(b.y * 2)) + torn * 0.24);
    float edge = 1.0 - much * 1.0, soft = 0.15 + 0.6 * saturate(dots * 1.6); float f = smoothstep(edge - soft * 0.3, edge + soft, l) * smoothstep(0, 0.12, much) * lerp(0.55, 1, saturate(much * 1.6));
    float thick = saturate((l - edge) * 1.7 + 0.12);
    // (close by it is bubbles, big ones and small ones, open here and there)
    UNITY_BRANCH if (dot_ < 0.016) { float near = 1 - smoothstep(0.005, 0.016, dot_); float2 c = tgwHoles(p * 13 + q * 2, t * 0.6 + 4); float skin = saturate(c.x * 1.25); thick *= lerp(1, 0.78 + 0.24 * skin, near); f *= lerp(1, 0.84 + 0.16 * smoothstep(0.15, 0.6, skin + thick), near); }
    float gone = smoothstep(0.16, 0.5, dots); return float2(lerp(f, much * much * 0.80, gone), lerp(thick, 0.55, gone));
}
#endif
