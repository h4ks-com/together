// What the town's window panes mirror: the sky of the moment, the houses across the way, the ground.
#ifndef TG_TOWN_GLASS
#define TG_TOWN_GLASS
#include "TownLight.hlsl"
#ifdef TOWN_PLAIN_SKY      // (for pictures drawn on the processor, where the whole sky once a dot takes minutes)
half3 townPlainSky(half3 r) { return lerp(_TgTownFar.rgb, half3(0.16, 0.30, 0.62), pow(saturate(r.y), 0.55)); }
#define townRealSky(r, rough) townPlainSky(r)
#endif
half4 _TgTownSky;                               // the colour straight up
// the color of a home's light: mostly the warm one, here and there a cooler or a pink one (HomeLights.Hue, the same sum)
half3 homeHue(float id) { half h = frac(id * 0.7548777); return h < 0.80 ? half3(1, 1, 1) : h < 0.91 ? half3(0.86, 1.02, 1.65) : half3(1, 0.74, 1.45); }
// which way a pane looks when it mirrors (never under the horizon: what lies there is the street)
half3 townGlassWay(half3 n, float3 v) { half3 r = reflect(-v, n); return normalize(half3(r.x, max(r.y, 0.03), r.z)); }
// what is seen in a pane, sky: what the live sky shows that way (asked for once by whoever draws, it is the dearest thing in the picture)
half3 townMirror(float3 ws, half3 n, float3 v, half3 sky)
{
    float3 r = reflect(-v, n); float flat2 = max(1e-3, length(r.xz)), e = r.y / flat2, az = atan2(r.x, r.z) * 5.0;
    float roof = 0.34 + 0.15 * th2(float2(floor(az * 2.2), 3.0)) + 0.10 * (1 - abs(frac(az * 2.2) * 2 - 1));      // the gables opposite
    half3 day = SampleSH(half3(0, 1, 0)) + _TgAmbient.rgb; float k = th2(float2(floor(az * 2.2), 9.0)); half3 house = lerp(half3(0.16, 0.075, 0.05), half3(0.30, 0.24, 0.17), k) * day;
    float2 w = frac(float2(az * 6.6, e * 9.0)); float2 fw = clamp(fwidth(float2(az * 6.6, e * 9.0)), 0.03, 1.0); half2 wn = smoothstep(float2(0.30, 0.25) - fw, float2(0.30, 0.25) + fw, w) * smoothstep(float2(0.70, 0.80) + fw, float2(0.70, 0.80) - fw, w); half win = lerp(wn.x * wn.y, 0.22, smoothstep(0.25, 0.6, max(fw.x, fw.y)));      // (their edges never harder than a dot, and one tone where they would be finer)
     house = lerp(house, sky * 0.45, win * 0.7) + win * smoothstep(0, 0.03, min(0.82, _TgTownLit * 2.5) * 1.03 - 1 + th2(floor(float2(az * 6.6, e * 9.0)))) * _TgTownGlow.rgb * 0.6;
    half3 low = half3(0.10, 0.10, 0.09) * day; float soft = clamp(fwidth(e) * 1.5, 0.02, 0.2);
    return lerp(low, lerp(house, sky, smoothstep(roof - soft, roof + soft, e)), smoothstep(-0.03, 0.03, e));
}
half3 townSkySeen(half3 way, half rough)
{
    half3 sky = lerp(_TgTownFar.rgb, _TgTownSky.rgb, pow(saturate(way.y), 0.55)); UNITY_BRANCH if (_TgLook2.y > 0.5) sky = townRealSky(way, rough); return sky;      // (the look's live sky: its real clouds, sun and color)
}
// old glass: drawn by hand and blown, so it leans a little here and there, in long waves; flat again where that would be finer than a dot
half3 townOldGlass(float3 ws, half3 n, float px)
{
    float2 f = float2(dot(ws.xz, float2(-n.z, n.x)), ws.y) + ws.xz * 0.13; half near = 1 - smoothstep(0.02, 0.07, px);
    half a = tn2(f * float2(2.3, 1.7)) - 0.5, b = tn2(f.yx * float2(2.1, 2.9) + 5.0) - 0.5, c = tn2(float2(f.x * 3.1 + a * 1.4, f.y * 13.0 + b * 3.0)) - 0.5; return normalize(n + half3(-n.z, 0, n.x) * (a * (0.005 + 0.027 * near) + c * 0.008 * near) + half3(0, 1, 0) * (b * (0.005 + 0.027 * near) + c * 0.018 * near));
}
// the slanting strokes of light a painter lays over a pane: they lie on the wall's own measure and never move
half townSheen(float3 ws, half3 n, float px)
{
    float x = dot(ws.xz, float2(-n.z, n.x)), d = x * 0.82 + ws.y * 0.57 + 0.05 * tn2(float2(x, ws.y) * 3.0); float t = frac(d * 0.63), s = clamp(px * 1.2, 0.012, 0.2);
    half a = smoothstep(0.24 - s, 0.24 + s, t) * smoothstep(0.52 + s, 0.52 - s, t), b = smoothstep(0.60 - s, 0.60 + s, t) * smoothstep(0.67 + s, 0.67 - s, t); return lerp(a + 0.7 * b, 0.33, smoothstep(0.05, 0.16, px));
}
half townFresnel(half3 n, float3 v) { half k = 1 - saturate(dot(n, v)); k *= k; return 0.07 + 0.75 * k * k; }
#endif
