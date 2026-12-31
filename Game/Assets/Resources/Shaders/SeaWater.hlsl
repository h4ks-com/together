// The water round Undertow (World/SeaTown.cs): as clear as deep water gets, dark below, light from above, its color going by where one looks and
// how deep one is. The sheet over the view (Underwater.shader) and everything that is drawn after it use the same.
#ifndef TG_SEA_WATER
#define TG_SEA_WATER
half4 _TgSeaRamp[8];            // its color, straight down to straight up
float4 _TgSea;                  // x: how much this water is that water; y: clear up to here (m); z: how fast it closes after that (m); w: how much of it at most
float4 _TgSeaLevel;             // x: the brink's height; y: how many meters down it gets darker by a factor e; z, w: how much day, how much night
half3 seaColor(float3 dir, float y)
{
    static const float at[8] = { -1.0, -0.42, -0.2, 0.0, 0.18, 0.36, 0.6, 1.0 };
    half3 c = _TgSeaRamp[0].rgb; [unroll] for (int i = 1; i < 8; i++) c = lerp(c, _TgSeaRamp[i].rgb, smoothstep(at[i - 1], at[i], dir.y));
    return c * clamp(exp((y - _TgSeaLevel.x) / _TgSeaLevel.y), 0.30, 1.9);
}
float seaHash(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
float seaNoise(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(seaHash(i), seaHash(i + float2(1, 0)), f.x), lerp(seaHash(i + float2(0, 1)), seaHash(i + 1), f.x), f.y); }
// shafts of light: where the waves let the sun through, followed down along its way; by day only, and fading with the depth
half3 seaShafts(float3 eye, float3 dir, float d, float clock)
{
    if (_TgSeaLevel.z < 0.02) return 0; const float2 lean = float2(0.42, 0.30); float most = min(d, 95), sum = 0;
    [unroll] for (int i = 0; i < 7; i++) { float t = most * (i + 0.5) / 7; float3 p = eye + dir * t; float2 q = (p.xz + lean * p.y) * 0.074; float n = seaNoise(q + clock * 0.030) * 0.68 + seaNoise(q * 2.6 - clock * 0.05) * 0.32; sum += smoothstep(0.58, 0.84, n) * exp(p.y / 46) * exp(-t / 60); }
    return half3(0.20, 0.62, 0.66) * (sum / 7 * most * 0.062 * _TgSeaLevel.z);
}
half seaThick(float d) { return (1 - exp(-max(0, d - _TgSea.y) / _TgSea.z)) * _TgSea.w; }
#endif
