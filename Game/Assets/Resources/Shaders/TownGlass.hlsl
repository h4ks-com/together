// What the town's window panes mirror: the sky of the moment, the houses across the way, the ground.
#ifndef TG_TOWN_GLASS
#define TG_TOWN_GLASS
#include "TownLight.hlsl"
half4 _TgTownSky;                               // the colour straight up
half3 townMirror(float3 ws, half3 n, float3 v)
{
    float3 r = reflect(-v, n); float flat2 = max(1e-3, length(r.xz)), e = r.y / flat2, az = atan2(r.x, r.z) * 5.0;
    half3 sky = lerp(_TgTownFar.rgb, _TgTownSky.rgb, pow(saturate(r.y), 0.55)); sky += 0.10 * smoothstep(0.45, 0.75, tn2(float2(az * 0.7, e * 5.0))) * sky;      // (a little cloud)
    UNITY_BRANCH if (_TgLook2.y > 0.5) sky = townRealSky(normalize(float3(r.x, max(r.y, 0.03), r.z)), 0.03);      // (the look's live sky: its real clouds, sun and colour)
    float roof = 0.34 + 0.15 * th2(float2(floor(az * 2.2), 3.0)) + 0.10 * (1 - abs(frac(az * 2.2) * 2 - 1));      // the gables opposite
    half3 day = SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb; float k = th2(float2(floor(az * 2.2), 9.0)); half3 house = lerp(half3(0.16, 0.075, 0.05), half3(0.30, 0.24, 0.17), k) * day;
    float2 w = frac(float2(az * 6.6, e * 9.0)); half win = step(0.3, w.x) * step(w.x, 0.7) * step(0.25, w.y) * step(w.y, 0.8); house = lerp(house, sky * 0.45, win * 0.7) + win * step(1 - _TgTownLit, th2(floor(float2(az * 6.6, e * 9.0)))) * _TgTownGlow.rgb * 0.6;
    half3 low = half3(0.10, 0.10, 0.09) * day; float soft = 0.02;
    return lerp(low, lerp(house, sky, smoothstep(roof - soft, roof + soft, e)), smoothstep(-0.03, 0.03, e));
}
half townFresnel(half3 n, float3 v) { half k = 1 - saturate(dot(n, v)); k *= k; return 0.07 + 0.75 * k * k; }
#endif
