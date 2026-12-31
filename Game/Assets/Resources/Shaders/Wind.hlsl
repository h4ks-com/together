// Together: the wind that goes over the land, one for everything it moves: trees, grass, smoke, and whatever on a model is hung up
// or grows (Painted.shader, by the corners' alpha: Art/catalogue_gen/wind.py). Gusts are a picture that slides over the country with the
// wind (World/Winds.cs): what bends leans as one comes, holds, and lets go slowly, and a moment later it is the next field's turn.
#ifndef TG_WIND
#define TG_WIND
float _TgBlow;                      // how much harder it blows than on a fair day (0: a fair day; World/Weather.cs)
TEXTURE2D(_TgGust); SAMPLER(sampler_TgGust); float4 _TgGustAt;      // the gusts, and how far their two pictures have come
static const float3 TgWindWay = float3(0.86, 0, 0.5);

// how hard it gusts at a spot now, 0 to 1 (Winds.At is the same sum)
float tgGust(float2 xz)
{
    float a = SAMPLE_TEXTURE2D_LOD(_TgGust, sampler_TgGust, xz / 512.0 - _TgGustAt.xy, 0).x, b = SAMPLE_TEXTURE2D_LOD(_TgGust, sampler_TgGust, xz / 149.0 - _TgGustAt.zw, 0).y;
    return saturate(a * 0.78 + b * 0.30 - 0.04);
}

// how what is thin flutters
float3 tgFlutter(float3 ws, float leaf, float gust)
{
    float t = _Time.y; return leaf * (0.30 + 0.90 * gust) * (1 + 0.7 * _TgBlow) * float3(sin(t * 3.7 + ws.y * 2.3 + ws.x * 1.7), 0.7 * sin(t * 4.3 + ws.x * 2.1 + ws.z), cos(t * 3.1 + ws.z * 1.9));
}

// one soft thing (cloth, a stalk): high: how far its end may go, in meters; leaf: how far it flutters; seed: its own time
float3 tgWind(float3 ws, float high, float leaf, float seed)
{
    float t = _Time.y, gust = tgGust(ws.xz), own = seed * 6.28;
    float lean = 0.12 + 0.70 * gust + (0.08 + 0.17 * gust) * sin(t * 1.15 + own);
    float3 o = TgWindWay * (lean * high) + float3(-0.5, 0, 0.86) * ((0.05 + 0.10 * gust) * sin(t * 0.83 + own * 1.7) * high);
    return o * (1 + _TgBlow) + tgFlutter(ws, leaf, gust);
}

// a whole tree. foot: where it stands; up: how far up it a point is (0 to 1); sway: how far its top goes in a gust, in meters; leaf: how far
// its leaves flutter. The trunk leans, the limbs ride on it each in its own time, the leaves on them. Nothing of it is quick.
float3 tgTree(float3 ws, float3 foot, float up, float leaf, float sway, out float gust)
{
    float t = _Time.y; float2 off = ws.xz - foot.xz; float seed = frac(foot.x * 0.13 + foot.z * 0.17), own = seed * 6.28, all = tgGust(foot.xz); gust = tgGust(ws.xz);
    float k = up * up * sway, lean = 0.12 + 0.68 * all + (0.07 + 0.15 * all) * sin(t * (0.95 + 0.3 * seed) + own);
    float3 o = TgWindWay * (lean * k) + float3(-0.5, 0, 0.86) * ((0.05 + 0.10 * all) * sin(t * 0.71 + own * 1.7) * k); o.y -= 0.18 * lean * lean * k;
    float limb = sway * 0.42 * up * saturate(length(off) * 0.35) * (0.15 + 0.85 * gust), at = dot(off, float2(0.9, 0.7)) + ws.y * 0.55 + own;
    o += limb * float3(0.50 * sin(t * 1.6 + at), 0.65 * sin(t * 1.9 + at * 1.3), 0.50 * cos(t * 1.4 + at * 0.8));
    return o * (1 + 0.8 * _TgBlow) + (leaf > 0 ? tgFlutter(ws, leaf, gust) : 0);
}
#endif
